using System;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A place on a road: which two cities it joins and how far along it from <see cref="a"/> (0–1).</summary>
    [Serializable]
    public struct RoadSpot
    {
        public string a, b;
        public float along;
    }

    /// <summary>
    /// How often the road surprises the caravan and what a storm costs. Lives in Resources: <see cref="GameState"/>
    /// loads it. Distances are shares of the whole trip (0–1).
    /// </summary>
    [CreateAssetMenu(menuName = "Kervan/Road Odds", fileName = "RoadOdds")]
    public sealed class RoadOddsData : ScriptableObject
    {
        [Header("Goblin ambush")]
        [Range(0f, 1f)] public float ambushChance = 0.7f;
        [Range(0f, 1f)] public float ambushFrom = 0.3f, ambushTo = 0.75f;

        [Header("Storm (trips over more than one road)")]
        [Range(0f, 1f)] public float stormChance = 0.5f;
        [Range(0f, 1f)] public float stormFrom = 0.1f, stormTo = 0.4f;
        [Tooltip("Driving through: the chance of losing a wagon, the caravan's speed, and how many times the road counts against the Blood Moon.")]
        [Range(0f, 1f)] public float stormWagonLoss = 0.5f;
        [Range(0.1f, 1f)] public float stormSpeed = 0.5f;
        [Min(1f)] public float stormDelay = 2f;

        [Header("Travellers who wait on another road after every trip")]
        public RoadEvent[] roaming = { RoadEvent.Wounded, RoadEvent.Trader };
        [Range(0f, 1f)] public float roamFrom = 0.2f, roamTo = 0.8f;

        /// <summary>Two people on one road stand at least this share of it apart.</summary>
        public const float Elbow = 0.2f;

        public static float Between(System.Random luck, float from, float to) => from + (to - from) * (float)luck.NextDouble();

        /// <summary>
        /// A new spot on any road but the one <paramref name="last"/> was on, not on top of the <paramref name="taken"/>
        /// ones. O(tries × taken); after 50 crowded tries it keeps the last one drawn.
        /// </summary>
        public RoadSpot Roam(System.Random luck, RoadData.Road[] roads, RoadSpot last, RoadSpot[] taken)
        {
            RoadSpot spot = last;
            for (int tries = 0; tries < 50; tries++)
            {
                RoadData.Road r = roads[luck.Next(roads.Length)];
                if (SameRoad(r.a, r.b, last))
                    continue;
                spot = new RoadSpot { a = r.a, b = r.b, along = Between(luck, roamFrom, roamTo) };
                if (!Crowded(spot, taken))
                    break;
            }
            return spot;
        }

        private static bool Crowded(RoadSpot spot, RoadSpot[] taken)
        {
            foreach (RoadSpot t in taken)
                if (SameRoad(spot.a, spot.b, t) && Mathf.Abs((t.a == spot.a ? t.along : 1f - t.along) - spot.along) < Elbow)
                    return true;
            return false;
        }

        private static bool SameRoad(string a, string b, RoadSpot s) => (s.a == a && s.b == b) || (s.a == b && s.b == a);
    }
}
