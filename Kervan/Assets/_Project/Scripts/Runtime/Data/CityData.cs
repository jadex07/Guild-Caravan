using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A city on the world map. Road lengths come from the distances between cities.</summary>
    [CreateAssetMenu(menuName = "Kervan/City", fileName = "City")]
    public sealed class CityData : ScriptableObject
    {
        public string cityName;

        [Tooltip("Where it stands, in road units (x, z); the map draws it MapScale times further out.")]
        public Vector2 position;

        [Min(1)] public int houses = 3;
    }
}
