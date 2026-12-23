using System.Collections;
using System.Collections.Generic;
using Game.Collections;
using Game.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>
    /// Plays a <see cref="Battle"/> on the fighters placed in the scene: click an enemy to attack or a neighbouring
    /// ally to swap places, buttons for the special move and the Time Rune, floating health bars, and the result
    /// screen. Fighters slide to their rank's spot; the fallen leave the line so it closes up. The fight opens with
    /// the formation phase: pick an ally, split-and-join behind it (Q), reverse the caravan (R) or swap two allies; every edit is a command
    /// that Ctrl+Z / Ctrl+Y undo and redo, and the formation is kept for the next fight. The HUD text is rebuilt only
    /// when something changed, so idle frames allocate nothing. Floating damage numbers come from an <see cref="ObjectPool{T}"/>.
    /// </summary>
    public sealed class BattleView : MonoBehaviour
    {
        public EncounterData encounter;

        /// <summary>One animator per encounter unit, party first then enemies. Set by the scene builder.</summary>
        public Animator[] fighters;

        public Battle Battle { get; private set; }
        public bool Busy { get; private set; }

        private Text status;
        private Button special, rune, result, leave;
        private GameObject arrangeButtons;
        private int selected = -1;
        private readonly FormationEditHistory edits = new FormationEditHistory();
        private Button undoEdit, redoEdit;
        private string lootNote;
        private Text specialText, runeText, resultText, resultNote;
        private Image specialIcon;
        private GameObject resultPanel;
        private readonly List<Transform> bars = new List<Transform>();
        private readonly List<RectTransform> fills = new List<RectTransform>();
        private readonly List<Text> hpTexts = new List<Text>();
        private float[] barHeights;
        private int[] shownHp;
        private Vector3[] spots, goals;
        private const float SlideSpeed = 3f;
        private Camera cam;
        private SceneNav nav;
        private bool dirty = true;

        // Floating "-6" numbers: reused through the pool instead of created and destroyed per hit.
        private const float PopupLife = 1f;
        private ObjectPool<Text> popupPool;
        private RectTransform hudRoot;
        private Canvas hudCanvas;
        private readonly Text[] popups = new Text[12];
        private readonly Vector3[] popupAt = new Vector3[12];
        private readonly float[] popupAge = new float[12];

        // Time Rune: the screen edges glow blue-purple and fade.
        private const float GlowTime = 0.6f, GlowPeak = 0.7f;
        private Image vignette;
        private float glowAge = GlowTime;

        /// <summary>How strong the Time Rune glow is now (0 = gone).</summary>
        public float RuneGlow => vignette != null ? vignette.color.a : 0f;

        // Turn marker: a ring under whoever acts and an arrow over its name; gold for the party, red for the enemy.
        private static readonly Color PartyMark = new Color(1f, 0.85f, 0.3f), EnemyMark = new Color(1f, 0.35f, 0.25f);
        private Image ring;
        private Text arrow;

        /// <summary>The fighter the turn marker stands with, or -1.</summary>
        public int Marked { get; private set; } = -1;

        /// <summary>The room being fought when in a cave, with rooms still after it.</summary>
        public bool MoreRooms => InCave && GameState.Instance.CaveRoom + 1 < GameState.Instance.Cave.rooms.Length;
        public bool InCave => GameState.Instance.Cave != null;

        private void Start()
        {
            if (InCave)
            {
                encounter = GameState.Instance.Cave.rooms[GameState.Instance.CaveRoom];
                SwapEnemies();
                CaveLook();
            }
            Reinforce(GameState.Instance.Hired);
            Battle = encounter.ToBattle(GameState.Instance.Hired);
            // Deeper in the cave the party carries its wounds; the fallen get back up with 1 HP.
            int[] carried = InCave ? GameState.Instance.CaveHp : null;
            for (int i = 0; carried != null && i < carried.Length; i++)
                if (Battle.Fighters[i].Side == Side.Party)
                    Battle.Fighters[i].Hp = Mathf.Max(1, carried[i]);
            cam = Camera.main;
            nav = GameState.Instance.GetComponent<SceneNav>();
            shownHp = new int[fighters.Length];
            barHeights = new float[fighters.Length];
            // The scene builder places each side front first, so roster order gives every rank its spot.
            spots = new Vector3[fighters.Length];
            goals = new Vector3[fighters.Length];
            for (int i = 0; i < fighters.Length; i++)
            {
                spots[i] = goals[i] = fighters[i].transform.position;
                shownHp[i] = Battle.Fighters[i].Hp;
                Bounds b = new Bounds(fighters[i].transform.position, Vector3.zero);
                foreach (Renderer r in fighters[i].GetComponentsInChildren<Renderer>())
                    b.Encapsulate(r.bounds);
                barHeights[i] = b.max.y + 0.35f;
                MakeBar(i);
            }
            // The caravan keeps the formation it last fought in.
            if (Battle.LoadPartyOrder(GameState.Instance.Formation))
            {
                Place();
                for (int i = 0; i < fighters.Length; i++)
                    fighters[i].transform.position = goals[i];
            }
            MakeHud();
            MakeMarker();
            popupPool = new ObjectPool<Text>(MakePopup, popups.Length);
        }

        /// <summary>A cave room brings its own enemies: their models take the spots of the scene's.</summary>
        private void SwapEnemies()
        {
            for (int k = 0; k < encounter.Enemies.Length; k++)
            {
                int i = fighters.Length - encounter.Enemies.Length + k;
                Transform old = fighters[i].transform;
                fighters[i] = Stand(encounter.Enemies[k], old.position, old.rotation, old.parent);
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
        }

        private static Animator Stand(UnitData unit, Vector3 at, Quaternion facing, Transform parent)
        {
            GameObject go = Instantiate(unit.prefab, at, facing, parent);
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.45f;
            return go.GetComponent<Animator>();
        }

        /// <summary>
        /// Hired soldiers and the enemies they draw line up behind the scene's Leader Knight and wave, and the camera
        /// steps back until both ends of the line fit. Party members the scene has but the run does not are taken away.
        /// </summary>
        private void Reinforce(UnitData[] hired)
        {
            UnitData[] ours = encounter.PartyWith(hired), theirs = encounter.EnemiesAgainst(hired.Length);
            int own = encounter.party.Length, e = encounter.Enemies.Length, p = fighters.Length - e;
            Vector3 step = fighters[p + 1].transform.position - fighters[p].transform.position;
            var all = new Animator[ours.Length + theirs.Length];
            for (int i = 0; i < ours.Length; i++)
                all[i] = i < own ? fighters[i] : StandBehind(ours[i], fighters[0].transform, -step, i);
            for (int i = 0; i < theirs.Length; i++)
                all[ours.Length + i] = i < e ? fighters[p + i] : StandBehind(theirs[i], fighters[p].transform, step, i);
            for (int i = own; i < p; i++)
            {
                fighters[i].gameObject.SetActive(false);
                Destroy(fighters[i].gameObject);
            }
            fighters = all;

            Transform c = Camera.main.transform;
            var middle = new Vector3(0f, 1f, 0f);
            float end = Mathf.Abs(all[all.Length - 1].transform.position.x) + 0.9f; // never fewer enemies than ours
            float seen = (c.position - middle).magnitude * Mathf.Tan(Camera.main.fieldOfView * 0.5f * Mathf.Deg2Rad) * Camera.main.aspect;
            c.position = middle + (c.position - middle) * Mathf.Max(1f, end / seen);
        }

        /// <summary>Place <paramref name="i"/> in a line that starts at <paramref name="first"/>, one <paramref name="step"/> apart.</summary>
        private static Animator StandBehind(UnitData unit, Transform first, Vector3 step, int i) =>
            Stand(unit, first.position + step * i, first.rotation, first.parent);

        /// <summary>Cold stone and dark: the clearing dimmed into a cave, the trees lost in the fog.</summary>
        private static void CaveLook()
        {
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.26f, 0.36f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.18f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.08f, 0.1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.06f, 0.09f);
            RenderSettings.fogDensity = 0.07f;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                l.intensity *= 0.45f;
                l.color = new Color(0.65f, 0.75f, 1f);
            }
            Camera c = Camera.main;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = RenderSettings.fogColor;
            GameObject ground = GameObject.Find("Ground");
            if (ground != null)
                ground.GetComponent<Renderer>().material.color = new Color(0.33f, 0.34f, 0.36f);
        }

        private Text MakePopup()
        {
            Text t = UIKit.Label(hudRoot, 46, TextAnchor.MiddleCenter, Color.white, UIKit.Theme.bold);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200f, 60f);
            t.gameObject.AddComponent<Outline>().effectColor = Color.black;
            return t;
        }

        private void Popup(int target, int damage)
        {
            for (int i = 0; i < popups.Length; i++)
            {
                if (popups[i] != null)
                    continue;
                Text t = popupPool.Get();
                t.text = "-" + damage;
                t.gameObject.SetActive(true);
                popups[i] = t;
                popupAt[i] = new Vector3(fighters[target].transform.position.x, barHeights[target] + 0.5f, fighters[target].transform.position.z);
                popupAge[i] = 0f;
                return;
            }
        }

        /// <summary>Damage numbers made so far; stays small because they are reused. For tests.</summary>
        public int PopupsCreated => popupPool.Created;

        private void Update()
        {
            if (glowAge < GlowTime)
            {
                glowAge += Time.unscaledDeltaTime;
                SetGlow(GlowPeak * (1f - Mathf.Clamp01(glowAge / GlowTime)));
            }
            if (dirty)
            {
                dirty = false;
                RefreshHud();
            }
            if (nav.Screens.Count > 0)
                return; // a menu screen is open: keys and clicks are not for the battle
            if (Battle.Arranging)
            {
                Keyboard keys = Keyboard.current;
                if (keys != null && keys.qKey.wasPressedThisFrame) RotateLine();
                if (keys != null && keys.rKey.wasPressedThisFrame) ReverseLine();
                if (keys != null && keys.ctrlKey.isPressed && keys.zKey.wasPressedThisFrame) UndoEdit();
                if (keys != null && keys.ctrlKey.isPressed && keys.yKey.wasPressedThisFrame) RedoEdit();
                int picked = Clicked();
                if (picked >= 0 && Battle.Fighters[picked].Side == Side.Party)
                    Pick(picked);
                return;
            }
            Keyboard k = Keyboard.current;
            if (k != null && k.zKey.wasPressedThisFrame && !k.ctrlKey.isPressed) Undo();
            if (Busy || !Battle.IsPlayerTurn || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;
            int target = Clicked();
            if (target < 0)
                return;
            bool ally = Battle.Fighters[target].Side == Battle.Current.Side;
            if (!Act(ally ? Move.Swap : Move.Attack, target))
            {
                // Keep the right target in sight: the refused click replaces the hint line that named it.
                int reach = Battle.TargetOf(Battle.CurrentIndex);
                status.text = ally ? "Sadece yanındaki dostla yer değiştirebilir."
                    : Battle.Current.Name + " oraya ulaşamıyor." + (reach >= 0 ? "  Hedef: " + Battle.Fighters[reach].Name + "." : "");
            }
        }

        /// <summary>The fighter clicked this frame, or -1.</summary>
        private int Clicked()
        {
            if (Busy || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return -1;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return -1;
            if (!Physics.Raycast(cam.ScreenPointToRay(Mouse.current.position.ReadValue()), out RaycastHit hit, 200f))
                return -1;
            return System.Array.IndexOf(fighters, hit.collider.GetComponent<Animator>());
        }

        /// <summary>Formation: the first click selects an ally, a click on another swaps the two.</summary>
        public void Pick(int ally)
        {
            if (selected < 0 || selected == ally)
                selected = selected == ally ? -1 : ally;
            else if (edits.Do(new SwapCommand(Battle, selected, ally)))
            {
                selected = -1;
                Place();
            }
            dirty = true;
        }

        /// <summary>Formation, Q: split behind the selected ally and bring the tail to the front.</summary>
        public bool RotateLine()
        {
            if (selected < 0 || !edits.Do(new RotateCommand(Battle, selected)))
                return false;
            Place();
            dirty = true;
            return true;
        }

        /// <summary>Formation, R.</summary>
        public bool ReverseLine()
        {
            if (!edits.Do(new ReverseCommand(Battle)))
                return false;
            Place();
            dirty = true;
            return true;
        }

        /// <summary>Formation: Auto-Arrange, toughest in front (linked-list merge sort); undoable like any edit.</summary>
        public bool AutoArrange()
        {
            if (!edits.Do(new AutoArrangeCommand(Battle)))
                return false;
            selected = -1;
            Place();
            dirty = true;
            return true;
        }

        /// <summary>A won fight's loot goes into the bag; greedy Auto-Load leaves behind what no longer fits.</summary>
        private void TakeLoot()
        {
            GuildMarketBoard bag = GameState.Instance.Bag;
            string got = "";
            foreach (LootData l in encounter.loot)
            {
                bag.Add(l.ToLoot());
                got += (got.Length > 0 ? ", " : "") + l.displayName;
            }
            Loot[] left = bag.AutoLoad();
            string dropped = "";
            foreach (Loot l in left)
                dropped += (dropped.Length > 0 ? ", " : "") + l.Name;
            lootNote = got.Length == 0 ? "" : "Ganimet: " + got + (left.Length > 0 ? "\nYüke sığmadı, bırakıldı: " + dropped : "");
        }

        /// <summary>Formation, Ctrl+Z: takes back the last edit.</summary>
        public bool UndoEdit()
        {
            if (!Battle.Arranging || !edits.Undo())
                return false;
            Place();
            dirty = true;
            return true;
        }

        /// <summary>Formation, Ctrl+Y: puts back the last undone edit.</summary>
        public bool RedoEdit()
        {
            if (!Battle.Arranging || !edits.Redo())
                return false;
            Place();
            dirty = true;
            return true;
        }

        /// <summary>Ends the formation phase; the enemies' opening turns follow.</summary>
        public void BeginBattle()
        {
            if (!Battle.Arranging)
                return;
            selected = -1;
            edits.Clear();
            GameState state = GameState.Instance;
            if (state.Formation == null || state.Formation.Length != Battle.PartyCount)
                state.Formation = new int[Battle.PartyCount];
            Battle.CopyPartyOrder(state.Formation);
            StartCoroutine(PlayEvents(Battle.RunEnemies()));
        }

        private void LateUpdate()
        {
            float step = SlideSpeed * Time.deltaTime;
            for (int i = 0; i < fighters.Length; i++)
                fighters[i].transform.position = Vector3.MoveTowards(fighters[i].transform.position, goals[i], step);
            Quaternion face = cam.transform.rotation;
            for (int i = 0; i < bars.Count; i++)
                bars[i].SetPositionAndRotation(fighters[i].transform.position + Vector3.up * (barHeights[i] - fighters[i].transform.position.y), face);
            if (Marked >= 0)
            {
                float beat = Mathf.Abs(Mathf.Sin(Time.time * 4f));
                ring.transform.position = fighters[Marked].transform.position + Vector3.up * 0.03f;
                ring.transform.localScale = Vector3.one * (0.01f + 0.001f * beat);
                ((RectTransform)arrow.transform).anchoredPosition = new Vector2(0f, 10f * beat);
            }
            for (int i = 0; i < popups.Length; i++)
            {
                Text t = popups[i];
                if (t == null)
                    continue;
                popupAge[i] += Time.deltaTime;
                if (popupAge[i] >= PopupLife)
                {
                    t.gameObject.SetActive(false);
                    popupPool.Release(t);
                    popups[i] = null;
                    continue;
                }
                Vector3 screen = cam.WorldToScreenPoint(popupAt[i] + Vector3.up * popupAge[i] * 0.8f);
                Camera uiCam = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : hudCanvas.worldCamera;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRoot, screen, uiCam, out Vector2 local);
                ((RectTransform)t.transform).anchoredPosition = local;
                t.color = new Color(1f, 0.35f, 0.25f, 1f - popupAge[i] / PopupLife);
            }
        }

        /// <summary>Plays a player move if it is allowed now. Public so tests can drive the battle.</summary>
        public bool Act(Move move, int target = -1)
        {
            if (Busy || !Battle.CanUse(move, target))
                return false;
            StartCoroutine(PlayEvents(Battle.Play(move, target)));
            dirty = true;
            return true;
        }

        /// <summary>Uses the Time Rune and snaps every fighter back to the restored state. A won battle stands.</summary>
        public bool Undo()
        {
            if (Busy || Battle.Outcome == Outcome.Won || !Battle.Undo())
                return false;
            for (int i = 0; i < fighters.Length; i++)
            {
                shownHp[i] = Battle.Fighters[i].Hp;
                fighters[i].gameObject.SetActive(shownHp[i] > 0);
                if (shownHp[i] > 0)
                    fighters[i].Rebind();
            }
            Place();
            for (int i = 0; i < fighters.Length; i++)
                fighters[i].transform.position = goals[i];
            status.text = ""; // it named the fighter whose turn was taken back
            glowAge = 0f;
            SetGlow(GlowPeak);
            dirty = true;
            return true;
        }

        /// <summary>Leaves the battle: back to the map with the reward; a defeat means the Leader Knight fell and the run is lost.</summary>
        public void Finish()
        {
            GameState state = GameState.Instance;
            if (Battle.Outcome == Outcome.Won)
            {
                state.Gold += Battle.Reward;
                if (InCave && !MoreRooms)
                    state.CaveCleared = true;
                state.Cave = null;
                SceneManager.LoadScene(SceneNames.WorldMap);
            }
            else
            {
                state.TripTo = null; // the trip is lost with the fight
                state.Cave = null;
                hudCanvas.gameObject.SetActive(false);
                enabled = false;
                state.CheckLost(leaderAlive: false);
            }
        }

        /// <summary>Cave, room won: on to the next room.</summary>
        public void NextRoom()
        {
            if (Battle.Outcome != Outcome.Won || !MoreRooms)
                return;
            GameState state = GameState.Instance;
            state.Gold += Battle.Reward;
            state.CaveHp = new int[Battle.Fighters.Length];
            for (int i = 0; i < state.CaveHp.Length; i++)
                state.CaveHp[i] = Battle.Fighters[i].Hp;
            state.CaveRoom++;
            SceneManager.LoadScene(SceneNames.Battle);
        }

        /// <summary>Sends every standing fighter to the spot of its rank, counting only those still shown alive.</summary>
        private void Place()
        {
            for (int i = 0; i < fighters.Length; i++)
            {
                if (shownHp[i] <= 0)
                    continue;
                Side side = Battle.Fighters[i].Side;
                int rank = 0, pos = Battle.LinePosition(i);
                for (int j = 0; j < fighters.Length; j++)
                    if (shownHp[j] > 0 && Battle.Fighters[j].Side == side && Battle.LinePosition(j) < pos)
                        rank++;
                for (int j = 0; j < fighters.Length; j++)
                    if (Battle.Fighters[j].Side == side && rank-- == 0)
                    {
                        goals[i] = spots[j];
                        break;
                    }
            }
        }

        private IEnumerator PlayEvents(List<TurnEvent> events)
        {
            Busy = true;
            dirty = true;
            foreach (TurnEvent e in events)
            {
                Mark(e.Actor);
                Fighter actor = Battle.Fighters[e.Actor];
                if (e.Move == Move.Defend)
                {
                    status.text = actor.Name + (Battle.TargetOf(e.Actor) < 0 ? " kimseye ulaşamıyor, savunmada bekliyor." : " savunmaya geçti.");
                    yield return new WaitForSeconds(0.6f);
                    continue;
                }
                if (e.Move == Move.Swap)
                {
                    status.text = actor.Name + " ile " + Battle.Fighters[e.Target].Name + " yer değiştirdi.";
                    Place();
                    yield return new WaitForSeconds(0.8f);
                    continue;
                }

                fighters[e.Actor].SetTrigger(e.Move == Move.Spell ? "Cast" : "Attack");
                status.text = e.Move == Move.Spell
                    ? actor.Name + " büyü yaptı: her düşmana " + e.Hits[0].Damage + " hasar."
                    : actor.Name + " → " + Battle.Fighters[e.Hits[0].Target].Name + ": " + e.Hits[0].Damage + " hasar.";
                yield return new WaitForSeconds(0.45f);
                foreach (Hit h in e.Hits)
                {
                    shownHp[h.Target] = Mathf.Max(0, shownHp[h.Target] - h.Damage);
                    Popup(h.Target, h.Damage);
                    fighters[h.Target].SetTrigger(h.Killed ? "Die" : "Hit");
                }
                dirty = true;
                yield return new WaitForSeconds(0.7f);
                if (Battle.Outcome != Outcome.None)
                    continue;
                bool fell = false;
                foreach (Hit h in e.Hits)
                    fell |= h.Killed;
                if (!fell)
                    continue;
                yield return new WaitForSeconds(0.8f); // let them fall, then the line closes up
                foreach (Hit h in e.Hits)
                    if (h.Killed)
                        fighters[h.Target].gameObject.SetActive(false);
                Place();
                yield return new WaitForSeconds(0.6f);
            }
            if (Battle.Outcome == Outcome.Won && lootNote == null)
                TakeLoot();
            if (Battle.Outcome != Outcome.None)
                yield return new WaitForSeconds(1.5f); // let the last fall finish before the result shows
            Busy = false;
            dirty = true;
        }

        private void RefreshHud()
        {
            Outcome outcome = Battle.Outcome;
            bool idle = !Busy && outcome == Outcome.None;
            if (!Busy)
                Mark(idle && !Battle.Arranging ? Battle.CurrentIndex : -1);

            for (int i = 0; i < fills.Count; i++)
            {
                Fighter f = Battle.Fighters[i];
                fills[i].anchorMax = new Vector2((float)shownHp[i] / f.MaxHp, 1f);
                hpTexts[i].text = f.Name + "\n" + shownHp[i] + "/" + f.MaxHp;
                hpTexts[i].color = i == selected ? PartyMark : i == Marked ? ring.color : Color.white;
                bars[i].gameObject.SetActive(shownHp[i] > 0);
            }

            bool arranging = Battle.Arranging;
            arrangeButtons.SetActive(arranging);
            undoEdit.interactable = edits.CanUndo;
            redoEdit.interactable = edits.CanRedo;
            if (arranging)
                status.text = selected < 0
                    ? "Diziliş — bir dosta tıkla (R: ters çevir · Ctrl+Z / Ctrl+Y: geri al / yinele)"
                    : "Seçili: " + Battle.Fighters[selected].Name + " — Q: arkasından böl, öne al · başka dosta tıkla: yer değiştir";

            bool mine = idle && !arranging && Battle.IsPlayerTurn;
            Move sp = mine ? Battle.Current.Special : Move.Attack;
            special.gameObject.SetActive(sp != Move.Attack);
            specialText.text = sp == Move.Defend ? "Savun" : "Büyü (tüm düşmanlar)";
            specialIcon.sprite = sp == Move.Defend ? UIKit.Theme.shield : UIKit.Theme.swords;
            // A lost battle can still be rewound; that is what the rune is for.
            rune.gameObject.SetActive(!arranging && outcome != Outcome.Won);
            rune.interactable = !Busy && Battle.CanUndo;
            runeText.text = "Zaman Rünü (Z)  x" + Battle.Runes;
            if (mine && !status.text.StartsWith("Sıra"))
            {
                int target = Battle.TargetOf(Battle.CurrentIndex);
                status.text = "Sıra: " + Battle.Current.Name + (target >= 0
                    ? " — hedef: " + Battle.Fighters[target].Name + " (tıkla) ya da yanındaki dostla yer değiştir"
                    : " — buradan kimseye ulaşamıyor; yanındaki dostla yer değiştir");
            }

            bool over = !Busy && outcome != Outcome.None;
            resultPanel.SetActive(over);
            status.transform.parent.gameObject.SetActive(!over);
            if (over)
            {
                bool more = outcome == Outcome.Won && MoreRooms;
                string won = !InCave ? "Zafer!" : more ? "Oda " + (GameState.Instance.CaveRoom + 1) + "/" + GameState.Instance.Cave.rooms.Length + " temizlendi!" : "Hazine!";
                bool victory = outcome == Outcome.Won;
                resultText.text = victory ? won + "  +" + Battle.Reward + " altın" : "Lider Şövalye düştü!";
                resultText.color = victory ? UIKit.Theme.good : UIKit.Theme.danger;
                resultNote.text = victory ? (more ? "Daha derine mi, dışarı mı?" : lootNote) : Battle.CanUndo ? "Zaman Rünü ile son hamleyi geri sarabilirsin." : "Kervan lidersiz kaldı.";
                result.GetComponentInChildren<Text>().text = more ? "Devam" : outcome == Outcome.Won ? "Haritaya Dön" : "Bitir";
                leave.gameObject.SetActive(more);
                ((RectTransform)result.transform).anchoredPosition = new Vector2(more ? 10f : -150f, 44f);
            }
        }

        /// <summary>Moves the turn marker to a fighter; -1 hides it.</summary>
        private void Mark(int fighter)
        {
            if (fighter == Marked)
                return;
            Marked = fighter;
            dirty = true; // the name takes the marker's colour
            ring.gameObject.SetActive(fighter >= 0);
            arrow.gameObject.SetActive(fighter >= 0);
            if (fighter < 0)
                return;
            ring.color = arrow.color = Battle.Fighters[fighter].Side == Side.Party ? PartyMark : EnemyMark;
            arrow.transform.SetParent(bars[fighter], false);
        }

        private void MakeMarker()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = Mathf.InverseLerp(0.7f, 0.78f, r) * Mathf.InverseLerp(1f, 0.92f, r);
                    float fill = r < 0.74f ? 0.25f : 0f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Max(band, fill) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();

            var go = new GameObject("TurnRing", typeof(RectTransform), typeof(Canvas), typeof(Image));
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(130f, 130f);
            rt.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring = go.GetComponent<Image>();
            ring.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            go.SetActive(false);

            arrow = UIKit.Label(bars[0], 56, TextAnchor.LowerCenter, Color.white, UIKit.Theme.bold);
            arrow.text = "▼";
            arrow.gameObject.AddComponent<Outline>();
            var art = (RectTransform)arrow.transform;
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 1f);
            art.pivot = new Vector2(0.5f, 0f);
            art.sizeDelta = new Vector2(80f, 66f);
            arrow.gameObject.SetActive(false);
        }

        private void SetGlow(float a)
        {
            Color c = vignette.color;
            c.a = a;
            vignette.color = c;
            vignette.enabled = a > 0f;
        }

        /// <summary>A full-screen image, clear in the middle and blue-purple towards the edges; drawn behind the buttons.</summary>
        private static Image MakeVignette(Transform root)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.4f, Mathf.Sqrt(dx * dx + dy * dy)));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(edge * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();

            var go = new GameObject("RuneVignette", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            img.color = new Color(0.45f, 0.3f, 1f, 0f);
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private void MakeHud()
        {
            hudCanvas = UIKit.MakeCanvas("BattleHUD", null, 1);
            Transform root = hudCanvas.transform;
            hudRoot = (RectTransform)root;
            UITheme look = UIKit.Theme;
            vignette = MakeVignette(root);

            status = UIKit.Label(UIKit.Framed(root, "Status", new Vector2(0.5f, 1f), new Vector2(-560f, -82f), new Vector2(1120f, 54f), look.bar).transform, 22, TextAnchor.MiddleCenter, look.cream, look.body);

            special = MakeButton(root, new Vector2(-370f, 32f), new Vector2(360f, 68f), "", () => Act(Battle.Current.Special), ButtonLook.Wood, look.shield);
            specialText = special.GetComponentInChildren<Text>();
            specialIcon = special.transform.Find("Icon").GetComponent<Image>();
            rune = MakeButton(root, new Vector2(10f, 32f), new Vector2(360f, 68f), "", () => Undo(), ButtonLook.Wood, look.rune);
            runeText = rune.GetComponentInChildren<Text>();

            arrangeButtons = new GameObject("Formation", typeof(RectTransform));
            var art = (RectTransform)arrangeButtons.transform;
            art.SetParent(root, false);
            art.anchorMin = Vector2.zero;
            art.anchorMax = Vector2.one;
            art.offsetMin = art.offsetMax = Vector2.zero;
            var size = new Vector2(330f, 62f);
            MakeButton(art, new Vector2(-515f, 104f), size, "Otomatik Diz", () => AutoArrange(), ButtonLook.Wood, look.helmet);
            undoEdit = MakeButton(art, new Vector2(-165f, 104f), size, "Geri Al (Ctrl+Z)", () => UndoEdit());
            redoEdit = MakeButton(art, new Vector2(185f, 104f), size, "Yinele (Ctrl+Y)", () => RedoEdit());
            MakeButton(art, new Vector2(-515f, 32f), size, "Böl ve Birleştir (Q)", () => RotateLine());
            MakeButton(art, new Vector2(-165f, 32f), size, "Ters Çevir (R)", () => ReverseLine());
            MakeButton(art, new Vector2(185f, 32f), size, "Savaşa Başla", BeginBattle, ButtonLook.Red, look.swords);

            resultPanel = UIKit.Framed(root, "Result", new Vector2(0.5f, 0.5f), new Vector2(-430f, 0f), new Vector2(860f, 350f), look.parchment, 1.2f).gameObject;
            resultText = UIKit.TextAt(resultPanel.transform, 40f, -44f, 780f, 64f, 52, TextAnchor.MiddleCenter, look.ink, look.heading);
            UIKit.Line(resultPanel.transform, 230f, -116f, 400f);
            resultNote = UIKit.TextAt(resultPanel.transform, 60f, -132f, 740f, 90f, 22, TextAnchor.UpperCenter, look.ink, look.body);
            result = MakeButton(resultPanel.transform, new Vector2(-150f, 44f), new Vector2(300f, 66f), "", () => { if (Battle.Outcome == Outcome.Won && MoreRooms) NextRoom(); else Finish(); }, ButtonLook.Green);
            leave = MakeButton(resultPanel.transform, new Vector2(-310f, 44f), new Vector2(300f, 66f), "Çık", Finish);
            leave.gameObject.SetActive(false);
            resultPanel.SetActive(false);
        }

        private static Button MakeButton(Transform parent, Vector2 pos, Vector2 size, string text, UnityEngine.Events.UnityAction onClick, ButtonLook look = ButtonLook.Wood, Sprite icon = null) =>
            UIKit.MakeButton(parent, "Button", new Vector2(0.5f, 0f), pos, size, text, onClick, look, icon, 23);

        private void MakeBar(int i)
        {
            var go = new GameObject("Bar_" + Battle.Fighters[i].Name, typeof(RectTransform), typeof(Canvas));
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(200f, 96f);
            rt.pivot = new Vector2(0.5f, 0.31f); // the bar stays put, the two lines grow upwards
            rt.localScale = Vector3.one * 0.006f;

            Image bg = UIKit.Panel(go.transform, "Back", new Vector2(0f, 0f), Vector2.zero, new Vector2(200f, 20f), new Color(0.1f, 0.07f, 0.05f, 0.95f));
            if (Battle.Fighters[i].Leader)
                UIKit.Icon(go.transform, UIKit.Theme.crown, -38f, -68f, 34f);
            bool party = Battle.Fighters[i].Side == Side.Party;
            Image fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.transform.SetParent(bg.transform, false);
            fill.color = Battle.Fighters[i].Leader ? new Color(0.95f, 0.75f, 0.2f) : party ? new Color(0.35f, 0.8f, 0.35f) : new Color(0.85f, 0.25f, 0.2f);
            var frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(3f, 3f);
            frt.offsetMax = new Vector2(-3f, -3f);

            Text label = UIKit.Label(go.transform, 30, TextAnchor.LowerCenter, Color.white, UIKit.Theme.bold);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            ((RectTransform)label.transform).offsetMin = new Vector2(0f, 20f);
            label.gameObject.AddComponent<Outline>();
            bars.Add(go.transform);
            fills.Add(frt);
            hpTexts.Add(label);
        }
    }
}
