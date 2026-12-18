using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Every town shares the City scene; this shows the look (ground, nature, haze) of the town the caravan is in.
    /// The looks are built by the editor's CitySceneBuilder, one child group per town.
    /// </summary>
    public sealed class CityLook : MonoBehaviour
    {
        public string[] cities;
        public GameObject[] looks;
        public Color[] haze;

        private void Awake()
        {
            string here = GameState.Instance != null ? GameState.Instance.CurrentCity : null;
            int pick = 0;
            for (int i = 0; i < cities.Length; i++)
                if (cities[i] == here)
                    pick = i;
            Show(pick);
        }

        /// <summary>Turns on look <paramref name="index"/> and its haze; the others go off.</summary>
        public void Show(int index)
        {
            for (int i = 0; i < looks.Length; i++)
                looks[i].SetActive(i == index);
            RenderSettings.fogColor = haze[index];
            if (Camera.main != null)
                Camera.main.backgroundColor = haze[index];
        }
    }
}
