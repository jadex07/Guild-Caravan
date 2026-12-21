using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// A wayside event at a fixed spot on one road, with a yes/no choice: a bridge keeper (pay the toll or go round),
    /// a wounded traveller (take them along or leave them) or a wandering trader (trade or pass).
    /// </summary>
    [CreateAssetMenu(menuName = "Kervan/Road Event", fileName = "RoadEvent")]
    public sealed class RoadEventData : ScriptableObject
    {
        public RoadEvent kind = RoadEvent.Bridge;
        public string displayName;

        [Tooltip("The road it waits on, and how far along it from roadA (0–1).")]
        public string roadA, roadB;
        [Range(0f, 1f)] public float along = 0.3f;

        [Tooltip("Bridge: the toll. Wounded: what they pay on arrival. Trader: the price.")]
        public int gold = 15;

        [Tooltip("Road added against the Blood Moon. Bridge: going round. Wounded: carrying them.")]
        public float delay = 20f;

        [Tooltip("Trader: what is for sale.")]
        public LootData loot;
    }
}
