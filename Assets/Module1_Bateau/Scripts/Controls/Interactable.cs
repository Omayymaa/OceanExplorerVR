using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Base class of every clickable dashboard control.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public string label = "Commande";
        [TextArea] public string hint = "";
        public Renderer[] highlightRenderers;
        [ColorUsage(false, true)] public Color highlightColor = new Color(0.15f, 0.55f, 1f) * 0.8f;

        public bool Hovered { get; private set; }
        public virtual bool AcceptsScroll => false;
        public virtual string HotkeyHint => "";

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock mpb;

        public virtual void SetHover(bool on)
        {
            Hovered = on;
            if (highlightRenderers == null) return;
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in highlightRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, on ? highlightColor : Color.black);
                r.SetPropertyBlock(mpb);
            }
        }

        public virtual void OnPress(RaycastHit hit) { }
        public virtual void OnDrag(Vector2 mouseDelta, Ray ray) { }
        public virtual void OnRelease() { }
        public virtual void OnScroll(float delta) { }

        protected static BoatController Boat => BoatController.Player;
    }
}
