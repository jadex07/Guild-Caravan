using Game.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>
    /// Map clicks send the caravan to a city. Halfway along every trip goblins ambush it: flee and lose part of the
    /// gold, or fight (the trip goes on after a won battle). Arriving hands over the carried quest.
    /// </summary>
    public sealed class WorldMapInput : MonoBehaviour
    {
        public Camera cam;
        public CaravanMover caravan;

        /// <summary>The fight a road ambush starts. Set by the scene builder.</summary>
        public EncounterData ambush;

        private City pending;
        private Vector3 tripStart;
        private float halfwaySqr;
        private bool ambushed;

        private GameObject prompt, choices;
        private Text promptText;
        private float noticeUntil;

        public bool AmbushShown => choices != null && choices.activeSelf && prompt.activeSelf;

        private void Start()
        {
            MakePrompt();
            GameState state = GameState.Instance;
            if (state.TripTo != null)
            {
                // Back from an ambush fight: carry on from where it struck.
                City dest = FindCity(state.TripTo);
                state.TripTo = null;
                caravan.Teleport(state.TripAt);
                if (dest != null && TravelTo(dest))
                    ambushed = true;
                return;
            }
            City here = FindCity(state.CurrentCity);
            if (here != null && caravan != null)
                caravan.Teleport(here.transform.position);
        }

        private void Update()
        {
            if (noticeUntil > 0f && Time.time > noticeUntil)
            {
                noticeUntil = 0f;
                prompt.SetActive(false);
            }

            if (pending != null && !ambushed && ambush != null
                && (caravan.transform.position - tripStart).sqrMagnitude >= halfwaySqr)
            {
                ambushed = true;
                caravan.Paused = true;
                int loss = FleeLoss();
                Show("Goblin pususu!  Güçleri " + EncounterData.Power(ambush.enemies) + ", kervanın " + EncounterData.Power(ambush.party)
                    + ".\nKaçarsan " + loss + " altın kaybedersin.", true);
            }

            if (pending != null && !caravan.IsMoving)
            {
                int reward = GameState.Instance.Arrive(pending.cityName);
                pending = null;
                if (reward > 0)
                    Notice("Görev teslim edildi:  +" + reward + " altın");
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || cam == null || caravan == null)
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.TryGetComponent(out City city))
                TravelTo(city);
        }

        /// <summary>Sends the caravan to <paramref name="city"/>; the arrival updates <see cref="GameState.CurrentCity"/>.</summary>
        public bool TravelTo(City city)
        {
            if (!caravan.Go(city.transform.position))
                return false;
            pending = city;
            ambushed = false;
            tripStart = caravan.transform.position;
            Vector3 d = city.transform.position - tripStart;
            d.y = 0f;
            halfwaySqr = d.sqrMagnitude * 0.25f;
            GameState.Instance.CurrentCity = "Yolda";
            return true;
        }

        public static City FindCity(string cityName)
        {
            foreach (City c in FindObjectsByType<City>(FindObjectsSortMode.None))
                if (c.cityName == cityName)
                    return c;
            return null;
        }

        private int FleeLoss() => Ambush.FleeLoss(EncounterData.Power(ambush.enemies), EncounterData.Power(ambush.party), GameState.Instance.Gold);

        /// <summary>Ambush choice: pay the loss and drive on.</summary>
        public void Flee()
        {
            if (!AmbushShown)
                return;
            int loss = FleeLoss();
            GameState.Instance.Gold -= loss;
            caravan.Paused = false;
            Notice("Kaçtın:  -" + loss + " altın");
        }

        /// <summary>Ambush choice: fight; a won battle brings the caravan back here to finish the trip.</summary>
        public void Fight()
        {
            if (!AmbushShown)
                return;
            GameState state = GameState.Instance;
            state.TripTo = pending.cityName;
            state.TripAt = caravan.transform.position;
            SceneManager.LoadScene(SceneNames.Battle);
        }

        private void Notice(string text)
        {
            Show(text, false);
            noticeUntil = Time.time + 2.5f;
        }

        private void Show(string text, bool ask)
        {
            promptText.text = text;
            choices.SetActive(ask);
            ((RectTransform)prompt.transform).sizeDelta = new Vector2(660f, ask ? 190f : 76f);
            prompt.SetActive(true);
        }

        private void MakePrompt()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("AmbushHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.GetComponent<Canvas>().sortingOrder = 1;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);

            Image panel = SceneNav.Panel(canvasGo.transform, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(-330f, -60f), new Vector2(660f, 190f));
            prompt = panel.gameObject;
            promptText = SceneNav.Label(panel.transform, font, 28, TextAnchor.UpperCenter);
            ((RectTransform)promptText.transform).offsetMax = new Vector2(0f, -22f);

            choices = new GameObject("Choices", typeof(RectTransform));
            var crt = (RectTransform)choices.transform;
            crt.SetParent(panel.transform, false);
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = crt.offsetMax = Vector2.zero;
            MakeButton(crt, font, -250f, "Kaç", Flee);
            MakeButton(crt, font, 10f, "Savaş", Fight).color = new Color(0.45f, 0.2f, 0.12f, 0.95f);
            prompt.SetActive(false);
        }

        private static Image MakeButton(Transform parent, Font font, float x, string text, UnityEngine.Events.UnityAction onClick)
        {
            Image bg = SceneNav.Panel(parent, text, new Vector2(0.5f, 0f), new Vector2(x, 20f), new Vector2(240f, 60f));
            bg.color = new Color(0.25f, 0.17f, 0.1f, 0.9f);
            bg.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            SceneNav.Label(bg.transform, font, 26, TextAnchor.MiddleCenter).text = text;
            return bg;
        }
    }
}
