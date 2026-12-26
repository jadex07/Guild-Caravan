using System;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// The trade of the land: what every town makes and sells, who waits there with a quest, what a wagon costs and the
    /// guild's Great Order, which wins the run. Lives in Resources because every town shares one scene.
    /// </summary>
    [CreateAssetMenu(menuName = "Kervan/Trade", fileName = "Trade")]
    public sealed class TradeData : ScriptableObject
    {
        [Serializable]
        public struct Client
        {
            public string title, destination;
            [Min(1)] public int reward;
            public bool vip;
            [Tooltip("Blood Moon: the most road to the delivery; 0 for none.")]
            [Min(0)] public int deadline;

            public Quest ToQuest() => new Quest(title, destination, reward, vip, deadline);
        }

        [Serializable]
        public struct Town
        {
            public string city;
            [Tooltip("Made here: sold here, and cheap.")]
            public LootData[] goods;
            [Tooltip("Who comes to the line, in turn, and how many wait when a run starts.")]
            public Client[] quests;
            [Range(0, 3)] public int waiting;
        }

        public Town[] towns = new Town[0];

        [Tooltip("What a good costs, and brings, where it is made; everywhere else it is worth its full price.")]
        [Range(0.1f, 1f)] public float makerPrice = 0.6f;
        [Min(1)] public int wagonPrice = 80;

        [Tooltip("The Great Order: bring one of each to the inn at once.")]
        public LootData[] order = new LootData[0];

        [NonSerialized] private string[] orderNames; // an asset outlives a Play in the editor: worked out anew after an edit
        private void OnEnable() => orderNames = null;
        private void OnValidate() => orderNames = null;
        public string[] OrderNames => orderNames ?? (orderNames = Array.ConvertAll(order, g => g.displayName));

        /// <summary>The town called <paramref name="city"/>, or -1. O(n).</summary>
        public int IndexOf(string city)
        {
            for (int i = 0; i < towns.Length; i++)
                if (towns[i].city == city)
                    return i;
            return -1;
        }

        /// <summary>What <paramref name="city"/> sells; nothing on the road.</summary>
        public LootData[] GoodsOf(string city)
        {
            int i = IndexOf(city);
            return i < 0 ? new LootData[0] : towns[i].goods;
        }

        /// <summary>Buying and selling cost the same in one town, so a mistake can be taken back; the profit lies between towns.</summary>
        public int PriceIn(string city, Loot good)
        {
            int i = IndexOf(city);
            return i >= 0 && Array.Exists(towns[i].goods, g => g.displayName == good.Name) ? Mathf.RoundToInt(good.Price * makerPrice) : good.Price;
        }

        /// <summary>The town that makes <paramref name="good"/>, or null.</summary>
        public string MakerOf(LootData good)
        {
            foreach (Town t in towns)
                if (Array.IndexOf(t.goods, good) >= 0)
                    return t.city;
            return null;
        }
    }
}
