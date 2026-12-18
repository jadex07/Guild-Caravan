using System;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The road network: which cities are joined. Lengths come from where the cities stand on the map.</summary>
    [CreateAssetMenu(menuName = "Kervan/Roads", fileName = "Roads")]
    public sealed class RoadData : ScriptableObject
    {
        [Serializable]
        public struct Road
        {
            public string a;
            public string b;
        }

        public Road[] roads;
    }
}
