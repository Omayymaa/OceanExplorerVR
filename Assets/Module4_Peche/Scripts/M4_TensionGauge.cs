using UnityEngine;

namespace OceanExplorer.Module4
{
    // Petite jauge de tension au-dessus de la canne (world space) : vert -> jaune -> rouge.
    // Un seul quad ; tout le dessin est fait par le shader M4_Jauge.
    public class M4_TensionGauge : MonoBehaviour
    {
        public Renderer bar;                    // le quad de la jauge
        public Transform anchor;                // point sur la canne
        public Transform playerCamera;
        public float height = 0.20f;            // hauteur au-dessus de la canne (m)

        static readonly int Value = Shader.PropertyToID("_Valeur");
        static readonly int Pull = Shader.PropertyToID("_Tire");
        static readonly int Fade = Shader.PropertyToID("_Fondu");

        MaterialPropertyBlock block;
        float value, pull, fade;
        float valueTarget;
        bool pulling, visible;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (bar != null) bar.enabled = false;
        }

        public void Show(bool on) { visible = on; }

        public void Set(float tension, bool fishPulling)
        {
            valueTarget = tension;
            pulling = fishPulling;
        }

        void LateUpdate()
        {
            fade = Mathf.MoveTowards(fade, visible ? 1f : 0f, Time.deltaTime * 3f);
            if (bar == null) return;
            bar.enabled = fade > 0f;
            if (fade <= 0f) return;

            value = Mathf.Lerp(value, valueTarget, 1f - Mathf.Exp(-12f * Time.deltaTime));
            pull = Mathf.MoveTowards(pull, pulling ? 1f : 0f, Time.deltaTime * 5f);

            // Position au-dessus de la canne, face au joueur
            if (anchor != null) transform.position = anchor.position + Vector3.up * height;
            if (playerCamera != null)
                transform.rotation = Quaternion.LookRotation(transform.position - playerCamera.position);

            block.SetFloat(Value, value);
            block.SetFloat(Pull, pull);
            block.SetFloat(Fade, fade);
            bar.SetPropertyBlock(block);
        }
    }
}
