using UnityEngine;

namespace Game.Runtime
{
    public sealed class CaravanMover : MonoBehaviour
    {
        public float speed = 6f;

        private Vector3 target;

        public bool IsMoving { get; private set; }

        /// <summary>Starts a trip; ignored while already on the road.</summary>
        public void Go(Vector3 destination)
        {
            if (IsMoving)
                return;

            target = new Vector3(destination.x, transform.position.y, destination.z);
            IsMoving = true;
        }

        private void Update()
        {
            if (!IsMoving)
                return;

            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            if ((transform.position - target).sqrMagnitude <= 1e-6f)
                IsMoving = false;
        }
    }
}
