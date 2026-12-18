using System.Collections;
using Game.Runtime;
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
            Canvas hud = Nav.GetComponentInChildren<Canvas>();
            hud.renderMode = RenderMode.ScreenSpaceCamera;
            hud.worldCamera = cam;
            hud.planeDistance = cam.nearClipPlane + 0.5f;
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
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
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
    }
}
