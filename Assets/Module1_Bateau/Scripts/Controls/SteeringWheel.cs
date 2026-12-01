using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Helm wheel: drag horizontally to steer. Exposes grip points for the driver's hands.</summary>
    public class SteeringWheel : Interactable
    {
        public Transform wheel;
        [Tooltip("Rotates with the wheel but is clamped, so the driver's hands do not cross.")]
        public Transform gripRoot;
        public Transform leftGrip;
        public Transform rightGrip;
        public float maxTurnDegrees = 270f;
        public float gripLimit = 95f;
        [Tooltip("The wheel spins around its local Y axis (the shaft).")]
        public float rotationSign = 1f;
        public float dragSensitivity = 0.0035f;

        public override string HotkeyHint => DashButton.KeyName("a") + " / " + DashButton.KeyName("d") + "  (" + DashButton.KeyName("x") + " = barre au centre)";

        bool dragging;

        public override void OnPress(RaycastHit hit) => dragging = true;

        public override void OnDrag(Vector2 mouseDelta, Ray ray)
        {
            if (!dragging || Boat == null) return;
            Boat.SetSteer(Boat.Steer + mouseDelta.x * dragSensitivity);
        }

        public override void OnRelease() => dragging = false;

        void Update()
        {
            if (Boat == null) return;
            float angle = Boat.Steer * maxTurnDegrees * rotationSign;
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, angle, 0f);
            if (gripRoot != null) gripRoot.localRotation = Quaternion.Euler(0f, Mathf.Clamp(angle, -gripLimit, gripLimit), 0f);
        }
    }
}
