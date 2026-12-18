using System.Collections;
using Game.Runtime;
using Game.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>Walks the whole Sprint 2 loop: Boot → Inn → map → travel → city → back to the map.</summary>
    public sealed class SceneFlowPlayTests
    {
        private static SceneNav Nav => Object.FindAnyObjectByType<SceneNav>();

        private static IEnumerator WaitForScene(string name)
        {
            float end = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != name && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.AreEqual(name, SceneManager.GetActiveScene().name);
            yield return null; // let Start() run
        }

        /// <summary>Renders the main camera with the HUD drawn into it, to Logs/Screens/play_*.png.</summary>
        private static IEnumerator Snap(string name)
        {
            yield return null;
            Camera cam = Camera.main;
            var overlays = new System.Collections.Generic.List<Canvas>();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                overlays.Add(c);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + (c.sortingOrder > 0 ? 0.4f : 0.5f);
            }
            yield return null;

            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            cam.targetTexture = null;
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "Logs", "Screens");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "play_" + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            Object.Destroy(rt);
            foreach (Canvas c in overlays)
                c.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        private static IEnumerator Press()
        {
            yield return null; // HUD Update picks the action for this scene
            Nav.Go();
        }

        [UnityTest]
        public IEnumerator FullLoop_KeepsCaravanWhereItStopped()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            Assert.IsNotNull(GameState.Instance);
            Assert.AreEqual(SceneNames.HomeCity, GameState.Instance.CurrentCity);
            yield return Snap("1_inn");

            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);

            var input = Object.FindAnyObjectByType<WorldMapInput>();
            City kumkale = WorldMapInput.FindCity("Kumkale");
            Assert.IsNotNull(kumkale);
            input.caravan.speed = 200f;
            Assert.IsTrue(input.TravelTo(kumkale));
            Assert.IsFalse(input.TravelTo(WorldMapInput.FindCity("Tuzla")), "clicks are ignored while travelling");

            float end = Time.realtimeSinceStartup + 10f;
            while (GameState.Instance.CurrentCity != "Kumkale" && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.AreEqual("Kumkale", GameState.Instance.CurrentCity);
            yield return Snap("2_map_kumkale");

            yield return Press();
            yield return WaitForScene(SceneNames.City);
            yield return Snap("3_city");

            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);

            yield return Snap("4_map_back");
            var caravan = Object.FindAnyObjectByType<CaravanMover>();
            Vector3 c = WorldMapInput.FindCity("Kumkale").transform.position;
            Assert.Less(Vector2.Distance(new Vector2(caravan.transform.position.x, caravan.transform.position.z), new Vector2(c.x, c.z)), 0.01f);
        }

        private static IEnumerator WaitIdle(BattleView view)
        {
            float end = Time.realtimeSinceStartup + 20f;
            while (view.Busy && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsFalse(view.Busy);
        }

        private static int[] Hps(Battle b)
        {
            var hp = new int[b.Fighters.Length];
            for (int i = 0; i < hp.Length; i++)
                hp[i] = b.Fighters[i].Hp;
            return hp;
        }

        [UnityTest]
        public IEnumerator TestBattle_RuneThenWin_PaysAndReturnsToMap()
        {
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            yield return Press();
            yield return WaitForScene(SceneNames.WorldMap);
            int gold = GameState.Instance.Gold;

            Nav.StartTestBattle();
            yield return WaitForScene(SceneNames.Battle);
            Time.timeScale = 4f;
            try
            {
                var view = Object.FindAnyObjectByType<BattleView>();
                yield return WaitIdle(view);
                Assert.IsTrue(view.Battle.IsPlayerTurn);
                yield return Snap("5_battle_start");

                int[] before = Hps(view.Battle);
                Assert.IsTrue(view.Act(Move.Attack, 3));
                yield return new WaitForSeconds(0.5f);
                yield return Snap("6_battle_attack");
                yield return WaitIdle(view);
                Assert.IsTrue(view.Undo());
                CollectionAssert.AreEqual(before, Hps(view.Battle));
                Assert.AreEqual(Battle.StartRunes - 1, view.Battle.Runes);

                for (int turn = 0; turn < 50 && view.Battle.Outcome == Outcome.None; turn++)
                {
                    Battle b = view.Battle;
                    if (b.CanUse(Move.Spell))
                    {
                        view.Act(Move.Spell);
                    }
                    else
                    {
                        int weakest = -1;
                        for (int i = 0; i < b.Fighters.Length; i++)
                            if (b.CanUse(Move.Attack, i) && (weakest < 0 || b.Fighters[i].Hp < b.Fighters[weakest].Hp))
                                weakest = i;
                        Assert.IsTrue(view.Act(Move.Attack, weakest));
                    }
                    if (turn == 2)
                    {
                        yield return new WaitForSeconds(1.2f);
                        yield return Snap("7_battle_mid");
                    }
                    yield return WaitIdle(view);
                }
                Assert.AreEqual(Outcome.Won, view.Battle.Outcome);
                yield return null;
                yield return Snap("8_battle_won");
                view.Finish();
            }
            finally
            {
                Time.timeScale = 1f;
            }
            yield return WaitForScene(SceneNames.WorldMap);
            Assert.AreEqual(gold + 30, GameState.Instance.Gold);
        }
    }
}
