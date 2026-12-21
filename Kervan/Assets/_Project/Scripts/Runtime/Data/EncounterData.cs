using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A fight: who stands on each side and what winning pays.</summary>
    [CreateAssetMenu(menuName = "Kervan/Encounter", fileName = "Encounter")]
    public sealed class EncounterData : ScriptableObject
    {
        public UnitData[] party;
        public EnemyWaveData wave;
        public int reward = 30;
        /// <summary>Dropped when the fight is won.</summary>
        public LootData[] loot;

        /// <summary>The wave's units.</summary>
        public UnitData[] Enemies => wave.enemies;

        /// <summary>Every unit in battle order: party first, then enemies.</summary>
        public UnitData Unit(int i) => i < party.Length ? party[i] : Enemies[i - party.Length];

        public int Count => party.Length + Enemies.Length;

        /// <summary>A side's strength for the flee rule: the sum of its units' power.</summary>
        public static int Power(UnitData[] side)
        {
            int sum = 0;
            foreach (UnitData u in side)
                sum += u.power;
            return sum;
        }

        /// <summary>Builds the fighters; repeated enemy types get A, B, … so the log can tell them apart.</summary>
        public Battle ToBattle()
        {
            var fighters = new Fighter[Count];
            UnitData[] enemies = Enemies;
            for (int i = 0; i < party.Length; i++)
                fighters[i] = party[i].ToFighter(Side.Party, "");
            for (int i = 0; i < enemies.Length; i++)
            {
                int same = 0, before = 0;
                for (int j = 0; j < enemies.Length; j++)
                {
                    if (enemies[j] != enemies[i]) continue;
                    same++;
                    if (j < i) before++;
                }
                fighters[party.Length + i] = enemies[i].ToFighter(Side.Enemy, same > 1 ? " " + (char)('A' + before) : "");
            }
            return new Battle(fighters, reward);
        }
    }
}
