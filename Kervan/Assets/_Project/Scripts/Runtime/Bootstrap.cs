using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Runtime
{
    /// <summary>Lives in the Boot scene: GameState already exists by now, so hand over to the inn.</summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        private void Start() => SceneManager.LoadScene(SceneNames.Inn);
    }
}
