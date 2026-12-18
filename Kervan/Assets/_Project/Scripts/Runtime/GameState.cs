using Game.Simulation;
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

        /// <summary>The inn's quest line and the quest the caravan carries.</summary>
        public readonly InnQueue Inn = new InnQueue();

        /// <summary>A trip cut short by an ambush fight: where it was heading and where the caravan stood. Null when none.</summary>
        public string TripTo;
        public Vector3 TripAt;

        /// <summary>The party's marching order from the last fight (roster indices, front first); null before the first.</summary>
        public int[] Formation;

        // Quests that come to the inn, in turn; each delivery brings the next one.
        private static readonly Quest[] Arrivals =
        {
            new Quest("Tüccar Kerem", "Kumkale", 40),
            new Quest("Elçi Leyla", "Tuzla", 60),
            new Quest("Şifacı Nur", "Yesilvadi", 45),
            new Quest("Demirci Ali", "Demirgecit", 50)
        };
        private int nextArrival;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Instance != null)
                return;
            var go = new GameObject("GameState");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameState>();
            for (int i = 0; i < 3; i++)
                Instance.NextArrival();
            go.AddComponent<SceneNav>();
        }

        private void NextArrival()
        {
            Inn.Arrive(Arrivals[nextArrival]);
            nextArrival = (nextArrival + 1) % Arrivals.Length;
        }

        /// <summary>The caravan reached <paramref name="city"/>: hand over the quest if it was going there. Returns the reward.</summary>
        public int Arrive(string city)
        {
            CurrentCity = city;
            int reward = Inn.Deliver(city);
            if (reward > 0)
            {
                Gold += reward;
                NextArrival();
            }
            return reward;
        }
    }
}
