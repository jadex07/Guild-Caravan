using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Shows the whole map while the caravan waits in a city, and comes down to follow it on the road.</summary>
    public sealed class MapCamera : MonoBehaviour
    {
        public WorldMapInput input;
        public Transform target;
        public Vector3 followOffset = new Vector3(0f, 26f, -24f);
        public float ease = 2.5f;

        private Vector3 overviewPos;
        private Quaternion overviewRot;

        private void Awake()
        {
            overviewPos = transform.position;
            overviewRot = transform.rotation;
        }

        private void LateUpdate()
        {
            Vector3 pos = overviewPos;
            Quaternion rot = overviewRot;
            if (input.Travelling)
            {
                Vector3 look = target.position + Vector3.forward * 8f; // the caravan sits low on screen, clear of the prompts
                pos = look + followOffset;
                rot = Quaternion.LookRotation(look - pos);
            }
            float t = 1f - Mathf.Exp(-ease * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, pos, t), Quaternion.Slerp(transform.rotation, rot, t));
        }
    }
}
