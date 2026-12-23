using System.Collections;
using Game.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static Game.Tests.PlayMode.SceneFlowPlayTests;

namespace Game.Tests.PlayMode
{
    /// <summary>Every test starts and leaves a new run at the inn. Tests here deliver no quests: the leaderboard outlives a run.</summary>
    public abstract class NewRunFixture
    {
        protected static GameState State => GameState.Instance;

        [UnitySetUp]
        public IEnumerator StartRun()
        {
            State.Odds = FixedOdds();
            SceneManager.LoadScene(SceneNames.Boot);
            yield return WaitForScene(SceneNames.Inn);
            yield return NewRun();
        }

        [UnityTearDown]
        public IEnumerator NewRun()
        {
            Time.timeScale = 1f;
            Nav.Screens.Clear();
            State.NewRun();
            yield return null;
            yield return WaitForScene(SceneNames.Inn);
        }

        protected static IEnumerator Load(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return WaitForScene(scene);
        }
    }
}
