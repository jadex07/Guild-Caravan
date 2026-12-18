using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Run-wide state that survives scene loads. Created before the first scene loads, so playing any
    /// scene directly in the editor still has it.
    /// </summary>
    public sealed class GameState : MonoBehaviour
    {
        public static GameState Instance { get; private set; }

        public string CurrentCity = SceneNames.HomeCity;
        public int Gold = 100;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;
            var go = new GameObject("GameState");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameState>();
            go.AddComponent<SceneNav>();
        }
    }
}
