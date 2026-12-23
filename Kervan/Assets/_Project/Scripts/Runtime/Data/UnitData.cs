using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A unit type: how it looks and its battle numbers.</summary>
    [CreateAssetMenu(menuName = "Kervan/Unit", fileName = "Unit")]
    public sealed class UnitData : ScriptableObject
    {
        public string displayName;
        public GameObject prefab;
        public int hp = 20;
        public int power = 5;
        public int speed = 3;
        [Tooltip("Attack means no special move.")]
        public Move special = Move.Attack;
        [Tooltip("Melee hits only front to front; ranged hits the enemy opposite.")]
        public Reach reach = Reach.Melee;
        [Tooltip("The Leader Knight: the run is lost when it falls.")]
        public bool leader;
        [Tooltip("Gold a hired soldier is paid at the end of every trip."), Min(0)]
        public int wage;

        public Fighter ToFighter(Side side, string suffix) =>
            new Fighter(displayName + suffix, side, hp, power, speed, special, reach) { Leader = leader };
    }
}
