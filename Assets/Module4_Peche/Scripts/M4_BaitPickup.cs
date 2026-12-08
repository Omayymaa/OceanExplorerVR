using TMPro;
using UnityEngine;

namespace OceanExplorer.Module4
{
    // Appât posé dans la boîte : réagit au regard, se choisit d'un clic, affiche son numéro
    public class M4_BaitPickup : MonoBehaviour
    {
        public int baitIndex = 0;          // 0 = touche 1, 1 = touche 2, ...
        public TMP_Text label;             // étiquette 3D au-dessus de l'appât
        public float hoverScale = 1.25f;   // grossissement quand on le regarde

        Vector3 baseScale;
        bool hovered;
        Camera cam;

        public string DisplayName
        {
            get
            {
                var sel = M4_BaitSelector.Instance;
                if (sel != null && sel.baits != null && baitIndex < sel.baits.Length)
                    return sel.baits[baitIndex].displayName;
                return "Appât";
            }
        }

        void Start()
        {
            baseScale = transform.localScale;
            cam = Camera.main;
            if (label != null) label.text = (baitIndex + 1) + " · " + DisplayName;
        }

        // Appelé par le viseur quand le joueur regarde cet appât
        public void SetHovered() { hovered = true; }

        // Appelé par le viseur au clic : l'appât est choisi et fait un petit bond
        public void Pick()
        {
            if (M4_BaitSelector.Instance != null) M4_BaitSelector.Instance.SelectBait(baitIndex);
            M4_SoundManager.Play(M4_Sound.PickBait);
            transform.localScale = baseScale * 1.6f;
        }

        void LateUpdate()
        {
            bool selected = M4_BaitSelector.Instance != null && M4_BaitSelector.Instance.CurrentIndex == baitIndex;

            // Transformation : grossit si on le regarde, "respire" s'il est choisi
            float target = hovered ? hoverScale : 1f;
            if (selected) target *= 1f + Mathf.Sin(Time.time * 4f) * 0.06f;
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target, 10f * Time.deltaTime);

            // L'étiquette regarde toujours la caméra et devient jaune si l'appât est choisi
            if (label != null)
            {
                if (cam != null)
                    label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
                label.color = selected ? new Color(1f, 0.84f, 0f) : (hovered ? Color.white : new Color(1f, 1f, 1f, 0.75f));
            }

            hovered = false;   // remis à zéro, le viseur le réactive à chaque image
        }
    }
}