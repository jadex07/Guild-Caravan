using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A loot type: what it sells for at the guild market and how much load it takes.</summary>
    [CreateAssetMenu(menuName = "Kervan/Loot", fileName = "Loot")]
    public sealed class LootData : ScriptableObject
    {
        public string displayName;
        [Min(0)] public int price = 10;
        [Min(1)] public int weight = 1;

        public Loot ToLoot() => new Loot(displayName, price, weight);
    }
}
