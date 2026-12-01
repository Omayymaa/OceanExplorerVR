using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Engine telegraph / throttle lever. Drag vertically or use the mouse wheel; snaps to detents.</summary>
    public class ThrottleLever : Interactable
    {
        public Transform pivot;
        public Transform handle;
        public float maxAngle = 42f;
        public float dragSensitivity = 0.006f;
        public float detentSnap = 0.07f;

        public override bool AcceptsScroll => true;
        public override string HotkeyHint => DashButton.KeyName("w") + " / " + DashButton.KeyName("s") + "  ou  1-5";

        bool dragging;
        float dragValue;

        public override void OnPress(RaycastHit hit)
        {
            dragging = true;
            dragValue = Boat != null ? Boat.Throttle : 0f;
            BoatAudio.Instance?.PlayClick(transform.position);
        }

        public override void OnDrag(Vector2 mouseDelta, Ray ray)
        {
            if (!dragging || Boat == null) return;
            dragValue = Mathf.Clamp(dragValue + mouseDelta.y * dragSensitivity, -1f, 1f);
            Boat.SetThrottle(dragValue);
        }

        public override void OnRelease()
        {
            dragging = false;
            if (Boat == null) return;
            foreach (var v in BoatController.TelegraphValues)
            {
                if (Mathf.Abs(v - Boat.Throttle) < detentSnap)
                {
                    Boat.SetThrottle(v);
                    BoatAudio.Instance?.PlayClick(transform.position);
                    break;
                }
            }
        }

        public override void OnScroll(float delta)
        {
            if (Boat == null || Mathf.Abs(delta) < 0.01f) return;
            Boat.StepTelegraph(delta > 0f ? 1 : -1);
            BoatAudio.Instance?.PlayClick(transform.position);
        }

        void Update()
        {
            if (pivot == null || Boat == null) return;
            float target = Boat.Throttle * maxAngle;
            Quaternion rot = Quaternion.Euler(target, 0f, 0f);
            pivot.localRotation = Quaternion.Slerp(pivot.localRotation, rot, Time.deltaTime * 14f);
        }
    }
}
