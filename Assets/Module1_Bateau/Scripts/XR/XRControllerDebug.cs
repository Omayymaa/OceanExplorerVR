using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Debug: logs the position, rotation and forward direction of this Transform (an XR controller) every 0.5 s.</summary>
    public class XRControllerDebug : MonoBehaviour
    {
        [Tooltip("Seconds between two log lines.")]
        public float interval = 0.5f;

        float timer;

        void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer < interval) return;
            timer = 0f;
            Debug.Log($"[XRControllerDebug] {name}  pos {transform.position:F3}  rot {transform.eulerAngles:F1}  fwd {transform.forward:F3}");
        }
    }
}
