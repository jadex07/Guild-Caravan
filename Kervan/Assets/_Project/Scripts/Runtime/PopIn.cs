using UnityEngine;

namespace Game.Runtime
{
    /// <summary>A screen grows into place when it opens, so the eye follows where it came from.</summary>
    public sealed class PopIn : MonoBehaviour
    {
        private const float Duration = 0.14f;
        private float age;

        private void OnEnable()
        {
            age = 0f;
            Scale();
        }

        private void Update()
        {
            if (age >= Duration)
                return;
            age += Time.unscaledDeltaTime;
            Scale();
        }

        private void Scale()
        {
            float left = 1f - Mathf.Clamp01(age / Duration);
            transform.localScale = Vector3.one * (1f - 0.05f * left * left);
        }
    }
}
