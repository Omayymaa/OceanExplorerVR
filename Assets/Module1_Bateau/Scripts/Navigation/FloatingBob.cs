using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Cheap kinematic floating (moored boats, traffic): follows wave height and slope.</summary>
    public class FloatingBob : MonoBehaviour
    {
        public float draft = 0.1f;
        public Vector2 footprint = new Vector2(2.4f, 7f);
        public float smoothing = 4f;
        public bool driveRotation = true;
        [Tooltip("Constant roll, e.g. a sailboat heeling under sail (degrees, positive = to starboard).")]
        public float heel;
        float yaw;

        void Start() => yaw = transform.eulerAngles.y;

        public void SetYaw(float y) => yaw = y;

        void LateUpdate()
        {
            var ocean = OceanSystem.Instance;
            if (ocean == null) return;
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 p = transform.position;
            Vector3 f = yawRot * Vector3.forward * footprint.y * 0.5f;
            Vector3 r = yawRot * Vector3.right * footprint.x * 0.5f;
            float hf = ocean.GetWaterHeight(p + f), hb = ocean.GetWaterHeight(p - f);
            float hr = ocean.GetWaterHeight(p + r), hl = ocean.GetWaterHeight(p - r);
            float h = (hf + hb + hr + hl) * 0.25f;
            float pitch = Mathf.Atan2(hb - hf, footprint.y) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(hr - hl, footprint.x) * Mathf.Rad2Deg;
            float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            p.y = Mathf.Lerp(p.y, h - draft, k);
            transform.position = p;
            if (driveRotation)
                transform.rotation = Quaternion.Slerp(transform.rotation, yawRot * Quaternion.Euler(pitch, 0f, -roll - heel), k);
        }
    }
}
