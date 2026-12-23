using UnityEngine;

namespace Game.Runtime
{
    public sealed class CaravanMover : MonoBehaviour
    {
        public float speed = 6f;

        /// <summary>Slows the caravan down (a storm); 1 is full speed.</summary>
        [System.NonSerialized] public float pace = 1f;

        private Vector3 target;

        public bool IsMoving { get; private set; }

        /// <summary>Holds the caravan on the road (an ambush) without ending the trip.</summary>
        public bool Paused;

        /// <summary>Starts a trip; ignored (returns false) while already on the road.</summary>
        public bool Go(Vector3 destination)
        {
            if (IsMoving)
                return false;

            target = new Vector3(destination.x, transform.position.y, destination.z);
            IsMoving = true;
            Vector3 dir = target - transform.position;
            if (dir.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(dir);
            return true;
        }

        /// <summary>Drives to <paramref name="destination"/> from where it stands, even in the middle of a road.</summary>
        public void Turn(Vector3 destination)
        {
            IsMoving = false;
            Go(destination);
        }

        /// <summary>Places the caravan without travelling (e.g. when the map scene loads).</summary>
        public void Teleport(Vector3 position)
        {
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            IsMoving = false;
        }

        private void Update()
        {
            if (!IsMoving || Paused)
                return;

            transform.position = Vector3.MoveTowards(transform.position, target, speed * pace * Time.deltaTime);
            if ((transform.position - target).sqrMagnitude <= 1e-6f)
                IsMoving = false;
        }
    }
}
