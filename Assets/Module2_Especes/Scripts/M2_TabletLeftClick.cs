using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module2
{
    // Permet de cliquer sur la tablette avec la gâchette du contrôleur GAUCHE.
    // À placer sur Tablet_Canvas (à côté de M2_Tablet).
    public class M2_TabletLeftClick : MonoBehaviour
    {
        [Tooltip("Left Controller. Auto-détecté (parent de la tablette) si vide.")]
        public Transform leftHand;

        M2_Tablet tablet;           // La tablette (même objet)
        InputAction clickAction;    // Gâchette gauche

        void Awake()
        {
            clickAction = new InputAction("TabletLeftClick", InputActionType.Button);
            clickAction.AddBinding("<XRController>{LeftHand}/triggerPressed");
        }

        void OnEnable() { clickAction.Enable(); }
        void OnDisable() { clickAction.Disable(); }

        void Start()
        {
            tablet = GetComponent<M2_Tablet>();

            // Retrouve le Left Controller en remontant les parents de la tablette
            if (leftHand == null)
            {
                for (Transform t = transform.parent; t != null; t = t.parent)
                    if (t.name == "Left Controller") { leftHand = t; break; }
            }
        }

        void Update()
        {
            if (tablet == null || leftHand == null) return;
            if (!clickAction.WasPressedThisFrame()) return;

            // Rayon dans l'axe du contrôleur gauche : clic si on vise l'écran
            var ray = new Ray(leftHand.position, leftHand.forward);
            if (tablet.IsAimedAt(ray)) tablet.ClickAt(ray);
        }
    }
}