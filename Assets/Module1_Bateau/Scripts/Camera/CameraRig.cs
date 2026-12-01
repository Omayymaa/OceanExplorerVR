using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OceanExplorer
{
    public enum CameraMode { Cabin, Helm, Chase, Orbit }

    /// <summary>
    /// Main camera controller. Default view is inside the wheelhouse behind the two agents
    /// (as required by the brief); Helm = driver's eyes, Chase / Orbit = exterior views.
    /// Hold the right mouse button to look around, mouse wheel to zoom.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance { get; private set; }
        public static readonly string[] ModeNames = { "Cabine", "Poste de pilotage", "Poursuite", "Orbite libre" };

        public Transform boat;
        public Transform cabinAnchor;
        public Transform helmAnchor;
        [Tooltip("Renderers hidden (shadows only) when looking through the driver's eyes.")]
        public Renderer[] hideInHelmView;
        [Tooltip("Agent whose head is hidden in the helm view (imported skinned characters).")]
        public HumanoidRig helmRig;

        public CameraMode mode = CameraMode.Cabin;
        public float lookSensitivity = 0.12f;
        public Vector2 cabinYawLimit = new Vector2(-150f, 150f);
        public Vector2 cabinPitchLimit = new Vector2(-50f, 40f);
        [Range(0f, 1f)] public float horizonStabilization = 0.3f;
        public float insideFov = 68f;

        [Header("Exterior")]
        public float chaseDistance = 17f;
        public float chaseHeight = 5.5f;
        public float orbitDistance = 28f;
        public float outsideFov = 55f;

        public bool IsInside => mode == CameraMode.Cabin || mode == CameraMode.Helm;
        public event Action<CameraMode> ModeChanged;

        Camera cam;
        float yaw, pitch;
        float chaseYaw;
        float orbitYaw = 200f, orbitPitch = 18f;
        float zoomFov;
        float shake;
        Vector3 velocity;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            zoomFov = insideFov;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (boat != null) chaseYaw = boat.eulerAngles.y;
            ApplyMode();
        }

        public void NextMode() => SetMode((CameraMode)(((int)mode + 1) % 4));

        public void SetMode(CameraMode m)
        {
            mode = m;
            yaw = 0f;
            pitch = 0f;
            zoomFov = IsInside ? insideFov : outsideFov;
            ApplyMode();
            ModeChanged?.Invoke(mode);
        }

        void ApplyMode()
        {
            if (helmRig != null) helmRig.SetHeadHidden(mode == CameraMode.Helm);
            if (hideInHelmView == null) return;
            foreach (var r in hideInHelmView)
            {
                if (r == null) continue;
                r.shadowCastingMode = mode == CameraMode.Helm
                    ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, Mathf.Clamp01(amount));

        static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        void LateUpdate()
        {
            if (boat == null) return;
            float dt = Time.unscaledDeltaTime;
            var mouse = Mouse.current;
            Vector2 delta = Vector2.zero;
            float scroll = 0f;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) delta = mouse.delta.ReadValue() * lookSensitivity;
                if (!PointerOverUI() && (CabinInteractor.Instance == null || !CabinInteractor.Instance.ConsumesScroll))
                    scroll = mouse.scroll.ReadValue().y;
            }
            if (Time.timeScale <= 0f) delta = Vector2.zero;

            switch (mode)
            {
                case CameraMode.Cabin:
                case CameraMode.Helm:
                    UpdateInside(delta, scroll);
                    break;
                case CameraMode.Chase:
                    UpdateChase(delta, scroll, dt);
                    break;
                case CameraMode.Orbit:
                    UpdateOrbit(delta, scroll);
                    break;
            }

            // Impact shake
            if (shake > 0.001f)
            {
                float t = Time.time * 25f;
                var s = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, Mathf.PerlinNoise(t, t) - 0.5f) * shake * 6f;
                transform.rotation *= Quaternion.Euler(s);
                shake = Mathf.MoveTowards(shake, 0f, dt * 1.4f);
            }
        }

        void UpdateInside(Vector2 delta, float scroll)
        {
            Transform anchor = mode == CameraMode.Helm && helmAnchor != null ? helmAnchor : cabinAnchor;
            if (anchor == null) anchor = boat;
            yaw = Mathf.Clamp(yaw + delta.x, cabinYawLimit.x, cabinYawLimit.y);
            pitch = Mathf.Clamp(pitch - delta.y, cabinPitchLimit.x, cabinPitchLimit.y);
            zoomFov = Mathf.Clamp(zoomFov - scroll * 0.02f, 30f, 85f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, zoomFov, Time.unscaledDeltaTime * 8f);
            cam.nearClipPlane = 0.03f;

            Quaternion anchorRot = anchor.rotation;
            Quaternion level = Quaternion.Euler(0f, anchorRot.eulerAngles.y, 0f) * Quaternion.Euler(anchor.localEulerAngles.x, 0f, 0f);
            Quaternion stabilized = Quaternion.Slerp(anchorRot, level, horizonStabilization);
            transform.SetPositionAndRotation(anchor.position, stabilized * Quaternion.Euler(pitch, yaw, 0f));
        }

        void UpdateChase(Vector2 delta, float scroll, float dt)
        {
            cam.nearClipPlane = 0.2f;
            chaseDistance = Mathf.Clamp(chaseDistance - scroll * 0.01f, 8f, 60f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, outsideFov, dt * 4f);
            float boatYaw = boat.eulerAngles.y;
            chaseYaw = Mathf.LerpAngle(chaseYaw, boatYaw, 1f - Mathf.Exp(-2.2f * dt));
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -20f, 50f);
            if (Mouse.current == null || !Mouse.current.rightButton.isPressed)
            {
                yaw = Mathf.Lerp(yaw, 0f, dt * 0.8f);
                pitch = Mathf.Lerp(pitch, 0f, dt * 0.8f);
            }
            Quaternion rot = Quaternion.Euler(12f + pitch, chaseYaw + yaw, 0f);
            Vector3 focus = boat.position + Vector3.up * 2f;
            Vector3 desired = focus - rot * Vector3.forward * chaseDistance + Vector3.up * (chaseHeight - 2f);
            float water = OceanSystem.HeightAt(desired) + 1.2f;
            if (desired.y < water) desired.y = water;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, 0.12f, Mathf.Infinity, dt);
            transform.rotation = Quaternion.LookRotation(focus - transform.position);
        }

        void UpdateOrbit(Vector2 delta, float scroll)
        {
            cam.nearClipPlane = 0.2f;
            orbitDistance = Mathf.Clamp(orbitDistance - scroll * 0.02f, 8f, 150f);
            orbitYaw += delta.x;
            orbitPitch = Mathf.Clamp(orbitPitch - delta.y, 3f, 80f);
            if (Mouse.current == null || !Mouse.current.rightButton.isPressed) orbitYaw += Time.unscaledDeltaTime * 4f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, outsideFov, Time.unscaledDeltaTime * 4f);
            Vector3 focus = boat.position + Vector3.up * 2f;
            Quaternion rot = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            Vector3 pos = focus - rot * Vector3.forward * orbitDistance;
            float water = OceanSystem.HeightAt(pos) + 1.2f;
            if (pos.y < water) pos.y = water;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos));
        }
    }
}
