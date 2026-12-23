using System;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The soldiers for hire, by city. Lives in Resources because every city shares one scene.</summary>
    [CreateAssetMenu(menuName = "Kervan/Recruits", fileName = "Recruits")]
    public sealed class RecruitData : ScriptableObject
    {
        [Serializable]
        public struct Offer
        {
            public string city;
            public UnitData unit;
            [Min(1)] public int price;
        }

        public Offer[] offers = new Offer[0];

        /// <summary>What <paramref name="city"/> offers. O(n).</summary>
        public Offer[] In(string city) => Array.FindAll(offers, o => o.city == city);

        /// <summary>Which cities sell each ranged soldier, e.g. "Okçu: Kumkale, Yesilvadi   ·   Büyücü: …". O(n²), built once.</summary>
        public string RangedSellers()
        {
            string all = "";
            for (int i = 0; i < offers.Length; i++)
            {
                UnitData unit = offers[i].unit;
                if (unit.reach == Reach.Melee || Array.FindIndex(offers, o => o.unit == unit) != i)
                    continue;
                all += (all.Length > 0 ? "   ·   " : "") + unit.displayName + ": "
                    + string.Join(", ", Array.ConvertAll(Array.FindAll(offers, o => o.unit == unit), o => o.city));
            }
            return all;
        }
    }
}
