using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    public sealed class WorldMapInput : MonoBehaviour
    {
        public Camera cam;
        public CaravanMover caravan;

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
                return;

            if (cam == null || caravan == null)
                return;

            Vector2 screenPos = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.TryGetComponent(out City city))
            {
                caravan.Go(city.transform.position);
            }
        }
    }
}
