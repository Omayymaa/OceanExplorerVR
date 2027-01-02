using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OceanExplorer
{
    /// <summary>Mouse picking of the 3D dashboard controls from the cabin camera.</summary>
    [RequireComponent(typeof(Camera))]
    public class CabinInteractor : MonoBehaviour
    {
        public static CabinInteractor Instance { get; private set; }

        public LayerMask interactableMask = ~0;
        public float maxDistance = 4.5f;

        public Interactable Hovered { get; private set; }
        public bool ConsumesScroll => Hovered != null && Hovered.AcceptsScroll;

        Camera cam;
        Interactable active;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void SetHovered(Interactable i)
        {
            if (Hovered == i) return;
            if (Hovered != null) Hovered.SetHover(false);
            Hovered = i;
            if (Hovered != null) Hovered.SetHover(true);
        }

        void Update()
        {
            var mouse = Mouse.current;
            bool inside = CameraRig.Instance == null || CameraRig.Instance.IsInside;
            if (mouse == null || !inside || Time.timeScale <= 0f)
            {
                if (active != null) { active.OnRelease(); active = null; }
                SetHovered(null);
                return;
            }

            Vector2 delta = mouse.delta.ReadValue();
            if (active != null)
            {
                Ray dragRay = cam.ScreenPointToRay(mouse.position.ReadValue());
                active.OnDrag(delta, dragRay);
                if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
                {
                    active.OnRelease();
                    active = null;
                }
                return;
            }

            if (mouse.rightButton.isPressed) return;

            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Interactable hit = null;
            RaycastHit info = default;
            if (!overUI)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out info, maxDistance, interactableMask, QueryTriggerInteraction.Collide))
                    hit = info.collider.GetComponentInParent<Interactable>();
                if (hit != null && !hit.enabled) hit = null;   // bouton inactif
            }
            SetHovered(hit);

            if (Hovered != null && mouse.leftButton.wasPressedThisFrame)
            {
                active = Hovered;
                active.OnPress(info);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Hovered != null && Hovered.AcceptsScroll && Mathf.Abs(scroll) > 0.01f) Hovered.OnScroll(scroll);
        }
    }
}
