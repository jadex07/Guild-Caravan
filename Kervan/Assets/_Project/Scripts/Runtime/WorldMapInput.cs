using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    public sealed class WorldMapInput : MonoBehaviour
    {
        public Camera cam;
        public CaravanMover caravan;

        private City pending;

        private void Start()
        {
            // Resume where the caravan last stopped.
            City here = FindCity(GameState.Instance.CurrentCity);
            if (here != null && caravan != null)
                caravan.Teleport(here.transform.position);
        }

        private void Update()
        {
            if (pending != null && !caravan.IsMoving)
            {
                GameState.Instance.CurrentCity = pending.cityName;
                pending = null;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || cam == null || caravan == null)
                return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.TryGetComponent(out City city))
                TravelTo(city);
        }

        /// <summary>Sends the caravan to <paramref name="city"/>; the arrival updates <see cref="GameState.CurrentCity"/>.</summary>
        public bool TravelTo(City city)
        {
            if (!caravan.Go(city.transform.position))
                return false;
            pending = city;
            GameState.Instance.CurrentCity = "Yolda";
            return true;
        }

        public static City FindCity(string cityName)
        {
            foreach (City c in FindObjectsByType<City>(FindObjectsSortMode.None))
                if (c.cityName == cityName)
                    return c;
            return null;
        }
    }
}
