using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Viseur au centre de l'écran : Raycast depuis la caméra vers les appâts de la boîte
    public class M4_BaitBoxInteractor : MonoBehaviour
    {
        public float reach = 4f;        // distance max pour attraper un appât
        public TMP_Text crosshair;      // le "+" au centre de l'écran
        public TMP_Text hintText;       // le texte d'aide sous le viseur

        void Update()
        {
            M4_BaitPickup target = null;

            // Recherche de GameObjects par Raycast (les triggers sont détectés aussi)
            Ray ray = new Ray(transform.position, transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Collide))
                target = hit.collider.GetComponentInParent<M4_BaitPickup>();

            if (target != null)
            {
                target.SetHovered();
                if (crosshair != null) crosshair.color = new Color(1f, 0.84f, 0f);
                if (hintText != null)
                    hintText.text = "Clic : prendre " + target.DisplayName + "  (touche " + (target.baitIndex + 1) + ")";

                // Entrée souris : clic gauche = choisir cet appât
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) target.Pick();
            }
            else
            {
                if (crosshair != null) crosshair.color = Color.white;
                if (hintText != null) hintText.text = "";
            }
        }
    }
}