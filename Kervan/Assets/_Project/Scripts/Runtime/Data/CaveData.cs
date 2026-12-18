using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A cave off the road: rooms fought one after another, the last one guarding the treasure.</summary>
    [CreateAssetMenu(menuName = "Kervan/Cave", fileName = "Cave")]
    public sealed class CaveData : ScriptableObject
    {
        public string displayName;

        [Tooltip("Rooms in order, each with as many enemies as the battle scene has spots (3). The last room's loot is the treasure.")]
        public EncounterData[] rooms;

        [Tooltip("The road the entrance lies on, and how far along it from roadA (0–1).")]
        public string roadA, roadB;
        [Range(0f, 1f)] public float along = 0.75f;
    }
}
