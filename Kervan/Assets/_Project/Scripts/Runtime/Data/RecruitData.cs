using System;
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
    }
}
