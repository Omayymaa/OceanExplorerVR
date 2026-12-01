using UnityEngine;

namespace OceanExplorer
{
    /// <summary>  responsable de l'animation visuelle des composants du bateau. Hélices, moteurs hors-bord, radar et feux  </summary>
    public class BoatVisuals : MonoBehaviour
    {
        // Ces variables permettent de récupérer les éléments visuels du bateau
        public BoatController boat;
        public Transform[] outboards;
        public Transform[] propellers;
        public Transform radarAntenna;
        public Renderer[] navLightRenderers;
        public Color[] navLightColors;
        public Light[] navLights;
        public Light cabinLight;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock mpb;
        float propAngle;

        void Awake() => mpb = new MaterialPropertyBlock();

        // connexion avec BoatController
        void Start()
        {
            if (boat != null) boat.LightsChanged += SetLights;
            SetLights(boat != null && boat.LightsOn);
        }

        void SetLights(bool on)
        {
            mpb ??= new MaterialPropertyBlock();
            if (navLightRenderers != null)
            {
                for (int i = 0; i < navLightRenderers.Length; i++)
                {
                    var r = navLightRenderers[i];
                    if (r == null) continue;
                    Color c = navLightColors != null && i < navLightColors.Length ? navLightColors[i] : Color.white;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(EmissionId, on ? c * 6f : c * 0.02f);
                    r.SetPropertyBlock(mpb);
                }
            }
            if (navLights != null)
                foreach (var l in navLights)
                    if (l != null) l.enabled = on;
        }

        // animer les composants du bateau
        void Update()
        {
            if (boat == null) return;
            //Orienter les moteurs hors-bord
            if (outboards != null)
                foreach (var o in outboards)
                    if (o != null) o.localRotation = Quaternion.Euler(0f, -boat.RudderAngle, 0f);
            propAngle += boat.Rpm * Mathf.Sign(boat.Throttle) * 6f * Time.deltaTime * 0.5f;
            // Faire tourner les hélices
            if (propellers != null)
                foreach (var p in propellers)
                    if (p != null) p.localRotation = Quaternion.Euler(0f, 0f, propAngle);
            if (radarAntenna != null && boat.EngineOn) radarAntenna.Rotate(0f, 150f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
