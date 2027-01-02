using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Gère le modèle de vagues de Gerstner. Les mêmes vagues sont évaluées sur le GPU (Ocean.shader)
    /// et sur le CPU (GetWaterHeight) pour que les corps flottants reposent exactement sur la surface rendue.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-200)]
    public class OceanSystem : MonoBehaviour
    {
        [System.Serializable]
        public struct Wave
        {
            [Range(0f, 360f)] public float directionDeg;/// Direction de propagation de la vague(en degrés)
            [Range(0f, 0.5f)] public float steepness;/// Raideur / hauteur de la crête de la vague
            [Min(0.5f)] public float wavelength;///Longueur d'onde (distance entre deux vagues)

            // Instance unique (Singleton) pour accéder facilement à l'océan depuis d'autres scripts (ex: le bateau)
            public Wave(float dir, float steep, float length)
            {
                directionDeg = dir;
                steepness = steep;
                wavelength = length;
            }
        }

        public static OceanSystem Instance { get; private set; }

        [Header("Waves")]
        public Wave[] waves =
        {
            new Wave(35f, 0.075f, 52f),
            new Wave(62f, 0.065f, 29f),
        };

        [Tooltip("Global multiplier for the wave steepness (0 = flat calm, 1 = moderate, 2 = rough).")]
        [Range(0f, 2f)] public float seaState = 1f;
        public float seaLevel = 0f;
        [Tooltip("Sheltered area with smaller waves (harbour): x,y = centre (world XZ), z = radius, w = fade distance.")]
        public Vector4 calmZone = new Vector4(0f, -190f, 110f, 160f);

        [Header("Surface mesh")]
        public Transform surface;
        [Tooltip("Grid spacing at the centre of the ocean mesh, used to snap the mesh to the camera.")]
        public float snapSize = 1.6f;

        /// Identifiants de shaders pour communiquer rapidement avec la carte graphique (GPU)
        static readonly int WavesId = Shader.PropertyToID("_OceanWaves");
        static readonly int TimeId = Shader.PropertyToID("_OceanTime");
        static readonly int CalmId = Shader.PropertyToID("_OceanCalmZone");

        readonly Vector4[] waveData = new Vector4[2];
        float time;

        public float OceanTime => time;

        void OnEnable()
        {
            Instance = this;
            PushToShader(); /// Envoie les données au GPU à l'activation
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null; 
        }

        void OnValidate() => PushToShader();

        void Update()
        {
            time = Application.isPlaying ? Time.time : 0f;
            PushToShader();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || surface == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            float s = Mathf.Max(0.01f, snapSize);
            surface.position = new Vector3(Mathf.Round(p.x / s) * s, seaLevel, Mathf.Round(p.z / s) * s);
        }

        void PushToShader()
        {
            for (int i = 0; i < waveData.Length; i++)
            {
                if (waves != null && i < waves.Length)
                {
                    float rad = waves[i].directionDeg * Mathf.Deg2Rad;
                    waveData[i] = new Vector4(Mathf.Sin(rad), Mathf.Cos(rad), waves[i].steepness * seaState, Mathf.Max(0.5f, waves[i].wavelength));
                }
                else
                {
                    waveData[i] = new Vector4(1f, 0f, 0f, 10f);
                }
            }
            Shader.SetGlobalVectorArray(WavesId, waveData);
            Shader.SetGlobalFloat(TimeId, time);
            Shader.SetGlobalVector(CalmId, calmZone);
        }

        public float CalmFactor(float x, float z)
        {
            float dx = x - calmZone.x, dz = z - calmZone.y;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return Mathf.Lerp(0.22f, 1f, Mathf.Clamp01((d - calmZone.z) / Mathf.Max(1f, calmZone.w)));
        }

        /// <summary>Gerstner displacement of the surface point that rests at <paramref name="xz"/>.</summary>
        public Vector3 Displacement(float x, float z)
        {
            Vector3 d = Vector3.zero;
            float calm = CalmFactor(x, z);
            for (int i = 0; i < waveData.Length; i++)
            {
                Vector4 w = waveData[i];
                if (w.z <= 0f) continue;
                float k = 2f * Mathf.PI / w.w;
                float c = Mathf.Sqrt(9.81f / k);
                float len = Mathf.Sqrt(w.x * w.x + w.y * w.y);
                float dx = w.x / len, dz = w.y / len;
                float f = k * (dx * x + dz * z - c * time);
                float a = w.z * calm / k;
                float cos = Mathf.Cos(f);
                d.x += dx * a * cos;
                d.y += a * Mathf.Sin(f);
                d.z += dz * a * cos;
            }
            return d;
        }

        /// <summary>Cheaper water height (1 iteration instead of 3, error under 1 cm): for visual effects such as foam particles.</summary>
        public float GetWaterHeightFast(Vector3 worldPos)
        {
            Vector3 d = Displacement(worldPos.x, worldPos.z);
            return seaLevel + Displacement(worldPos.x - d.x, worldPos.z - d.z).y;
        }

        /// <summary>Height of the water surface above the given world position (x,z).</summary>
        public float GetWaterHeight(Vector3 worldPos)
        {
            // Gerstner waves move points horizontally, so find the grid point whose
            // displaced position lands on (x,z) with a few fixed-point iterations.
            float px = worldPos.x, pz = worldPos.z;
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = Displacement(px, pz);
                px = worldPos.x - d.x;
                pz = worldPos.z - d.z;
            }
            return seaLevel + Displacement(px, pz).y;
        }

        /// <summary>Approximate surface normal from finite differences.</summary>
        public Vector3 GetWaterNormal(Vector3 worldPos, float step = 0.8f)
        {
            float h = GetWaterHeight(worldPos);
            float hx = GetWaterHeight(worldPos + new Vector3(step, 0f, 0f));
            float hz = GetWaterHeight(worldPos + new Vector3(0f, 0f, step));
            return Vector3.Cross(new Vector3(0f, hz - h, step), new Vector3(step, hx - h, 0f)).normalized;
        }

        public static float HeightAt(Vector3 worldPos) => Instance != null ? Instance.GetWaterHeight(worldPos) : 0f;
    }
}
