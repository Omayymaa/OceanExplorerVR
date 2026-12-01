using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// responsable de la flottabilité du bateau
    /// Il permet au bateau de flotter sur l'eau, de suivre les vagues et de réagir à son immersion.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Buoyancy : MonoBehaviour
    {
        [Tooltip("Sample points in local space. Leave empty to generate a grid.")]
        public Vector3[] points;

        [Header("Auto grid")]
        public Vector2 gridSize = new Vector2(2.6f, 8.4f);
        public Vector2Int gridCount = new Vector2Int(3, 6);
        public float gridY = -0.45f;
        public Vector3 gridCenter = Vector3.zero;

        [Header("Hydrostatics")]
        [Tooltip("Immersion of the points at which the body is in equilibrium.")]
        public float restDepth = 0.45f;
        public float maxDepthFactor = 3.5f;
        [Tooltip("Vertical damping relative to the critical damping.")]
        public float heaveDamping = 0.55f;

        [Header("Drag")]
        public float airDrag = 0.02f;
        public float waterDrag = 0.15f;
        public float airAngularDrag = 0.05f;
        public float waterAngularDrag = 0.9f;

        public float SubmergedRatio { get; private set; }
        public bool InWater => SubmergedRatio > 0.01f;

        Rigidbody rb;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (points == null || points.Length == 0) BuildGrid();
        }
        // Création des points sous la coque
        public void BuildGrid()
        {
            int nx = Mathf.Max(1, gridCount.x), nz = Mathf.Max(1, gridCount.y);
            points = new Vector3[nx * nz];
            int i = 0;
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                float fx = nx == 1 ? 0f : (x / (float)(nx - 1) - 0.5f) * gridSize.x;
                float fz = nz == 1 ? 0f : (z / (float)(nz - 1) - 0.5f) * gridSize.y;
                points[i++] = gridCenter + new Vector3(fx, gridY, fz);
            }
        }
        // calculer et appliquer la flottabilité selon les points 
        void FixedUpdate()
        {
            var ocean = OceanSystem.Instance;
            if (ocean == null || points == null || points.Length == 0) return;

            int n = points.Length;
            float g = Physics.gravity.magnitude;
            float k = rb.mass * g / (n * Mathf.Max(0.01f, restDepth));
            // Critical damping of the heave mode, shared by all points
            float c = heaveDamping * 2f * rb.mass * Mathf.Sqrt(g / Mathf.Max(0.01f, restDepth)) / n;
            int submerged = 0;

            for (int i = 0; i < n; i++)
            {
                Vector3 wp = transform.TransformPoint(points[i]);
                float depth = ocean.GetWaterHeight(wp) - wp.y;
                if (depth <= 0f) continue;
                submerged++;
                float d = Mathf.Min(depth, restDepth * maxDepthFactor);
                Vector3 v = rb.GetPointVelocity(wp);
                float immersion = Mathf.Clamp01(depth / restDepth);
                float force = k * d - v.y * c * immersion;
                rb.AddForceAtPosition(new Vector3(0f, Mathf.Max(force, -k * d), 0f), wp, ForceMode.Force);
            }

            SubmergedRatio = submerged / (float)n;
            rb.linearDamping = Mathf.Lerp(airDrag, waterDrag, SubmergedRatio);
            rb.angularDamping = Mathf.Lerp(airAngularDrag, waterAngularDrag, SubmergedRatio);
        }
        // visualisation pour le développeur
        void OnDrawGizmosSelected()
        {
            if (points == null) return;
            Gizmos.color = Color.cyan;
            foreach (var p in points) Gizmos.DrawSphere(transform.TransformPoint(p), 0.08f);
        }
    }
}
