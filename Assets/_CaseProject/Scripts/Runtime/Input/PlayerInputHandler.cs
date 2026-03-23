using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CaseJam.Runtime
{
    public class PlayerInputHandler : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private Camera worldCamera;
        [SerializeField] private LayerMask passengerLayerMask = ~0;
        [SerializeField] private float raycastDistance = 250f;

        public event Action<RuntimePassenger> OnPassengerTapped;
        public event Action<RuntimePassenger> OnTeleporterPassengerTapped;

        public Func<RuntimePassenger, bool> IsPassengerSelectable { get; set; }
        public Func<bool> IsTeleporterArmed { get; set; }

#if ENABLE_INPUT_SYSTEM
        private InputAction pointerPressAction;
#endif

        private void OnEnable()
        {
#if ENABLE_INPUT_SYSTEM
            EnsureInputAction();
            pointerPressAction.performed += OnPointerPressed;
            pointerPressAction.Enable();
#endif
        }

        private void OnDisable()
        {
#if ENABLE_INPUT_SYSTEM
            if (pointerPressAction != null)
            {
                pointerPressAction.performed -= OnPointerPressed;
                pointerPressAction.Disable();
            }
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private void EnsureInputAction()
        {
            if (pointerPressAction != null)
            {
                return;
            }

            pointerPressAction = new InputAction("PointerPress", InputActionType.Button, "<Pointer>/press");
        }

        private void OnPointerPressed(InputAction.CallbackContext _)
        {
            if (!enabled)
            {
                return;
            }

            if (!TryGetPointerScreenPosition(out Vector2 screenPosition))
            {
                return;
            }

            bool teleporterArmed = IsTeleporterArmed != null && IsTeleporterArmed();
            RuntimePassenger passenger = TryGetTappedGridPassenger(screenPosition, !teleporterArmed);
            if (passenger == null)
            {
                return;
            }

            if (teleporterArmed)
            {
                OnTeleporterPassengerTapped?.Invoke(passenger);
                return;
            }

            OnPassengerTapped?.Invoke(passenger);
        }

        private bool TryGetPointerScreenPosition(out Vector2 screenPosition)
        {
            if (Pointer.current != null)
            {
                screenPosition = Pointer.current.position.ReadValue();
                return true;
            }

            if (Mouse.current != null)
            {
                screenPosition = Mouse.current.position.ReadValue();
                return true;
            }

            if (Touchscreen.current != null)
            {
                screenPosition = Touchscreen.current.primaryTouch.position.ReadValue();
                return true;
            }

            screenPosition = Vector2.zero;
            return false;
        }
#endif

        private RuntimePassenger TryGetTappedGridPassenger(Vector3 screenPosition, bool requireSelectable)
        {
            Camera rayCamera = GetRaycastCamera();
            Ray ray = rayCamera.ScreenPointToRay(screenPosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, raycastDistance, passengerLayerMask.value, QueryTriggerInteraction.Collide))
            {
                return null;
            }

            RuntimePassenger passenger = hit.collider.GetComponentInParent<RuntimePassenger>();
            if (passenger == null || passenger.State != PassengerRuntimeState.Grid)
            {
                return null;
            }

            if (requireSelectable && IsPassengerSelectable != null && !IsPassengerSelectable(passenger))
            {
                return null;
            }

            return passenger;
        }

        private Camera GetRaycastCamera()
        {
            return worldCamera;
        }
    }
}
