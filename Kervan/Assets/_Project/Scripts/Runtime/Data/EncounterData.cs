using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A fight: who stands on each side and what winning pays.</summary>
    [CreateAssetMenu(menuName = "Kervan/Encounter", fileName = "Encounter")]
    public sealed class EncounterData : ScriptableObject
    {
        /// <summary>Who always fights: the Leader Knight. Hired soldiers join behind him.</summary>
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

        /// <summary>Extra gold a win pays for every enemy beyond the wave.</summary>
        public const int RewardPerExtraEnemy = 10;

        /// <summary>The party with its hired soldiers at the back.</summary>
        public UnitData[] PartyWith(UnitData[] hired)
        {
            var all = new UnitData[party.Length + hired.Length];
            party.CopyTo(all, 0);
            hired.CopyTo(all, party.Length);
            return all;
        }

        /// <summary>
        /// The enemies a party with that many hired soldiers meets: the whole wave, however small the party; a party
        /// larger than the wave meets as many as it is itself, the wave's units over again in turn.
        /// </summary>
        public UnitData[] EnemiesAgainst(int hired)
        {
            UnitData[] pack = Enemies;
            var all = new UnitData[Mathf.Max(pack.Length, party.Length + hired)];
            for (int i = 0; i < all.Length; i++)
                all[i] = pack[i % pack.Length];
            return all;
        }

        /// <summary>A side's strength for the flee rule: the sum of its units' power.</summary>
        public static int Power(UnitData[] side)
        {
            int sum = 0;
            foreach (UnitData u in side)
                sum += u.power;
            return sum;
        }

        /// <summary>Builds the fighters, hired soldiers and the enemies they draw included.</summary>
        public Battle ToBattle(UnitData[] hired = null)
        {
            hired = hired ?? new UnitData[0];
            UnitData[] ours = PartyWith(hired), theirs = EnemiesAgainst(hired.Length);
            var fighters = new Fighter[ours.Length + theirs.Length];
            for (int i = 0; i < ours.Length; i++)
                fighters[i] = ours[i].ToFighter(Side.Party, Letter(ours, i));
            for (int i = 0; i < theirs.Length; i++)
                fighters[ours.Length + i] = theirs[i].ToFighter(Side.Enemy, Letter(theirs, i));
            return new Battle(fighters, reward + RewardPerExtraEnemy * (theirs.Length - Enemies.Length));
        }

        /// <summary>" A", " B", … for units of the same type on a side, so the log can tell them apart; empty for the only one.</summary>
        private static string Letter(UnitData[] side, int i)
        {
            int same = 0, before = 0;
            for (int j = 0; j < side.Length; j++)
            {
                if (side[j] != side[i]) continue;
                same++;
                if (j < i) before++;
            }
            return same > 1 ? " " + (char)('A' + before) : "";
        }
    }
}
