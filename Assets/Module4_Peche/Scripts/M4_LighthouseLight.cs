using UnityEngine;

namespace OceanExplorer.Module4
{
    // Lumière du phare qui clignote doucement. Aucune vraie Light : on change seulement
    // la couleur de la lampe et la taille de son halo (très léger pour le Quest).
    public class M4_LighthouseLight : MonoBehaviour
    {
        public Renderer lamp;                   // la lampe dans la lanterne
        public Transform halo;                  // halo lumineux (toujours face au joueur grâce à son shader)
        public float period = 4f;               // un éclat toutes les 4 secondes
        [Range(0.05f, 0.5f)] public float flashPart = 0.3f;   // durée de l'éclat (part de la période)
        public float haloSize = 9f;
        [ColorUsage(false, true)] public Color offColor = new Color(0.55f, 0.30f, 0.12f);
        [ColorUsage(false, true)] public Color onColor = new Color(2.2f, 1.7f, 1.0f);

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;

        void Awake() { block = new MaterialPropertyBlock(); }

        void Update()
        {
            float phase = Mathf.Repeat(Time.time / period, 1f) / flashPart;
            float k = phase < 1f ? Mathf.Sin(phase * Mathf.PI) : 0f;   // allumage et extinction en douceur

            if (lamp != null)
            {
                block.SetColor(BaseColor, Color.Lerp(offColor, onColor, k));
                lamp.SetPropertyBlock(block);
            }
            if (halo != null) halo.localScale = Vector3.one * (haloSize * Mathf.Lerp(0.15f, 1f, k));
        }
    }
}
