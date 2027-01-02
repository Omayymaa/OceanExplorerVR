using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Drives the procedural sky (Sky.shader), the analytic sky reflections of the ocean/glass
    /// and keeps the fog colour matched to the horizon so the sea blends into the sky.
    /// </summary>
    [ExecuteAlways]
    public class SkyController : MonoBehaviour
    {
        public Light sun;
        [ColorUsage(false, true)] public Color zenithColor = new Color(0.10f, 0.26f, 0.62f);
        [ColorUsage(false, true)] public Color horizonColor = new Color(0.62f, 0.74f, 0.86f);
        [ColorUsage(false, true)] public Color groundColor = new Color(0.20f, 0.27f, 0.33f);
        public float sunRadiance = 1.6f;

        [Header("Clouds")]
        [Range(0f, 1f)] public float cloudCoverage = 0.48f;
        [Range(0f, 2f)] public float cloudDensity = 1.0f;
        public float cloudScale = 0.55f;

        [Header("Fog")]
        public bool driveFog = true;
        [Range(0f, 1f)] public float fogHorizonMix = 0.92f;

        static readonly int SunDirId = Shader.PropertyToID("_OceanSunDir");
        static readonly int SunColorId = Shader.PropertyToID("_OceanSunColor");
        static readonly int ZenithId = Shader.PropertyToID("_SkyZenithColor");
        static readonly int HorizonId = Shader.PropertyToID("_SkyHorizonColor");
        static readonly int GroundId = Shader.PropertyToID("_SkyGroundColor");
        static readonly int CoverageId = Shader.PropertyToID("_CloudCoverage");
        static readonly int DensityId = Shader.PropertyToID("_CloudDensity");
        static readonly int ScaleId = Shader.PropertyToID("_CloudScale");

        void OnEnable() => Apply();
        void OnValidate() => Apply();
        void Update() => Apply();

        public void Apply()
        {
            Vector3 sunDir = sun != null ? -sun.transform.forward : new Vector3(0.3f, 0.6f, 0.7f).normalized;
            Color sunCol = sun != null ? sun.color.linear * sun.intensity * sunRadiance : Color.white * sunRadiance;
            Shader.SetGlobalVector(SunDirId, sunDir);
            Shader.SetGlobalVector(SunColorId, (Vector4)sunCol);
            Shader.SetGlobalVector(ZenithId, (Vector4)zenithColor.linear);
            Shader.SetGlobalVector(HorizonId, (Vector4)horizonColor.linear);
            Shader.SetGlobalVector(GroundId, (Vector4)groundColor.linear);
            Shader.SetGlobalFloat(CoverageId, cloudCoverage);
            Shader.SetGlobalFloat(DensityId, cloudDensity);
            Shader.SetGlobalFloat(ScaleId, cloudScale);
            if (driveFog)
                RenderSettings.fogColor = Color.Lerp(groundColor, horizonColor, fogHorizonMix);
        }
    }
}
