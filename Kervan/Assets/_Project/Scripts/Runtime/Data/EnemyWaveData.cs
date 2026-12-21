using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A wave of enemies that attacks together; an ambush or a cave room points at one.</summary>
    [CreateAssetMenu(menuName = "Kervan/Enemy Wave", fileName = "Wave")]
    public sealed class EnemyWaveData : ScriptableObject
    {
        [Tooltip("As many as the battle scene has enemy spots (3).")]
        public UnitData[] enemies;
    }
}
