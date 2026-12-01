using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Flashing navigation light (buoys, lighthouse) driven through the emission colour.</summary>
    public class BlinkingLight : MonoBehaviour
    {
        public Renderer target;
        public Light pointLight;
        [ColorUsage(false, true)] public Color color = new Color(4f, 0.3f, 0.2f);
        public float period = 3f;
        [Range(0f, 1f)] public float duty = 0.25f;
        public float phase;
        MaterialPropertyBlock mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Start()
        {
            mpb = new MaterialPropertyBlock();
            phase += Random.value * period;
        }

        void Update()
        {
            bool on = Mathf.Repeat(Time.time + phase, period) < period * duty;
            if (target != null)
            {
                mpb ??= new MaterialPropertyBlock();
                target.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, on ? color : color * 0.02f);
                target.SetPropertyBlock(mpb);
            }
            if (pointLight != null) pointLight.enabled = on;
        }
    }
}
