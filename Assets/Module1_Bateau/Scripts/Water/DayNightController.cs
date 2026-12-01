using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OceanExplorer
{
    /// <summary>
    /// Day / night toggle (key N or the JOUR/NUIT dashboard button). Blends sun to moon, sky colours,
    /// stars, ambient light and reflections, exposure, and switches on the night lights
    /// (house windows, harbour lamps, lighthouse beam, bow searchlight).
    /// </summary>
    public class DayNightController : MonoBehaviour
    {
        public static DayNightController Instance { get; private set; }

        public Light sun;
        public Light moon;
        public SkyController sky;
        public Volume postProcess;
        public Light searchlight;
        public Light cabinLight;
        public Light lighthouseBeam;
        [Tooltip("Materials whose renderers glow at night (house windows, street lamps).")]
        public Material[] nightGlowMaterials;
        [ColorUsage(false, true)] public Color windowGlow = new Color(2.2f, 1.5f, 0.7f);
        public float transitionSeconds = 3f;

        [Header("Night look")]
        public Color nightZenith = new Color(0.006f, 0.012f, 0.035f);
        public Color nightHorizon = new Color(0.03f, 0.05f, 0.09f);
        public Color nightGround = new Color(0.01f, 0.015f, 0.025f);
        public float nightAmbient = 0.09f;
        public float nightExposureBoost = 0.7f;

        public bool Night { get; private set; }
        public float Blend => blend;

        static readonly int NightId = Shader.PropertyToID("_NightAmount");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        float blend, target;
        float sunIntensity, beamIntensity, dayReflection, dayExposure;
        Color dayZenith, dayHorizon, dayGround;
        SphericalHarmonicsL2 dayProbe;
        ColorAdjustments colorAdjust;
        // Runtime copies of nightGlowMaterials, shared by their renderers (keeps GPU instancing, leaves the assets untouched)
        readonly List<Material> glowMaterials = new List<Material>();
        readonly List<(ReflectionProbe probe, float intensity)> probes = new List<(ReflectionProbe, float)>();

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(NightId, 0f);
            foreach (var m in glowMaterials) Destroy(m);
            glowMaterials.Clear();
        }

        void Start()
        {
            if (sun != null) sunIntensity = sun.intensity;
            if (lighthouseBeam != null) beamIntensity = lighthouseBeam.intensity;
            if (sky != null)
            {
                dayZenith = sky.zenithColor;
                dayHorizon = sky.horizonColor;
                dayGround = sky.groundColor;
            }
            dayProbe = RenderSettings.ambientProbe;
            dayReflection = RenderSettings.reflectionIntensity;
            if (postProcess != null && postProcess.profile.TryGet(out colorAdjust)) dayExposure = colorAdjust.postExposure.value;
            foreach (var p in FindObjectsByType<ReflectionProbe>()) probes.Add((p, p.intensity));
            if (nightGlowMaterials != null && nightGlowMaterials.Length > 0)
            {
                var copies = new Dictionary<Material, Material>();
                foreach (var m in nightGlowMaterials)
                {
                    if (m == null || copies.ContainsKey(m)) continue;
                    var copy = new Material(m);
                    copies.Add(m, copy);
                    glowMaterials.Add(copy);
                }
                foreach (var r in FindObjectsByType<MeshRenderer>())
                    if (r.sharedMaterial != null && copies.TryGetValue(r.sharedMaterial, out var copy)) r.sharedMaterial = copy;
            }
            if (moon != null) moon.enabled = false;
            if (searchlight != null) searchlight.enabled = false;
            Apply(0f);
        }

        public void Toggle()
        {
            Night = !Night;
            target = Night ? 1f : 0f;
            SimEvents.Notify(Night ? "Mode nuit" : "Mode jour", new Color(0.6f, 0.75f, 1f));
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.nKey.wasPressedThisFrame && Time.timeScale > 0f) Toggle();
            if (Mathf.Approximately(blend, target)) return;
            blend = Mathf.MoveTowards(blend, target, Time.unscaledDeltaTime / Mathf.Max(0.1f, transitionSeconds));
            Apply(Mathf.SmoothStep(0f, 1f, blend));
        }

        void Apply(float t)
        {
            Shader.SetGlobalFloat(NightId, t);

            // Sun sets, moon rises (the brightest one drives shadows, reflections and clouds)
            if (sun != null)
            {
                sun.intensity = sunIntensity * (1f - t);
                sun.enabled = t < 0.98f;
            }
            if (moon != null) moon.enabled = t > 0.02f;
            var main = t > 0.5f && moon != null ? moon : sun;
            RenderSettings.sun = main;
            if (sky != null)
            {
                sky.sun = main;
                sky.zenithColor = Color.Lerp(dayZenith, nightZenith, t);
                sky.horizonColor = Color.Lerp(dayHorizon, nightHorizon, t);
                sky.groundColor = Color.Lerp(dayGround, nightGround, t);
                sky.Apply();
            }

            // Ambient light and reflections
            var probe = dayProbe;
            probe *= Mathf.Lerp(1f, nightAmbient, t);
            probe.AddAmbientLight(new Color(0.01f, 0.015f, 0.035f) * t);
            RenderSettings.ambientProbe = probe;
            RenderSettings.reflectionIntensity = Mathf.Lerp(dayReflection, dayReflection * 0.12f, t);
            foreach (var (p, i) in probes)
                if (p != null) p.intensity = Mathf.Lerp(i, i * 0.12f, t);
            if (colorAdjust != null) colorAdjust.postExposure.value = dayExposure + nightExposureBoost * t;

            // Night lights
            bool lightsOn = t > 0.5f;
            if (searchlight != null) searchlight.enabled = lightsOn;
            if (cabinLight != null) cabinLight.enabled = lightsOn;
            if (lighthouseBeam != null)
            {
                // By day the beam is invisible but still lit everything in its 300 m cone: only on from dusk
                lighthouseBeam.enabled = t > 0.15f;
                lighthouseBeam.intensity = Mathf.Lerp(beamIntensity, beamIntensity * 6f, t);
            }
            var glow = windowGlow * Mathf.Clamp01((t - 0.3f) / 0.7f);
            foreach (var m in glowMaterials) m.SetColor(EmissionId, glow);
        }
    }
}
