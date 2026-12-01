using UnityEngine;
using OceanExplorer.Common;

namespace OceanExplorer.Module2
{
    // Pilote automatiquement l'écran de la tablette (aucun clic) :
    //  - Mode Harpon                   -> Accueil (compteurs)
    //  - Mode Scanner + animal visé    -> Fiche (poisson, crabe, tortue...)
    //  - Mode Scanner sans cible       -> Radar (après un court délai)
    // À placer sur l'objet "Diver" (même endroit que M2_ToolSwitcher).
    public class M2_AutoScan : MonoBehaviour
    {
        [Header("Références")]
        public GameObject scanner;        // Objet "Scanner" sous Right Controller
        public Transform aimSource;       // Right Controller (origine du rayon)

        [Header("Réglages")]
        public float range = 20f;         // Portée du scan (mètres)
        public float radius = 0.15f;      // Épaisseur du rayon (plus facile de viser)
        public float returnDelay = 1.5f;  // Délai sans cible avant le retour au radar (secondes)

        SpeciesData lastTarget;           // Dernier animal affiché (évite de réafficher à chaque frame)
        float noTargetTime;               // Temps écoulé sans cible

        public bool HasTarget => lastTarget != null;   // Vrai si un animal est visé

        void Update()
        {
            var tablet = M2_Tablet.Instance;
            if (tablet == null || scanner == null || aimSource == null) return;

            // Mode Harpon : la tablette montre l'accueil
            if (!scanner.activeInHierarchy)
            {
                lastTarget = null;
                noTargetTime = 0f;
                tablet.SetScreen(M2_Tablet.TabletScreen.Home);
                return;
            }

            // Tire un rayon épais depuis le contrôleur droit
            var ray = new Ray(aimSource.position, aimSource.forward);
            var hits = Physics.SphereCastAll(ray, radius, range, ~0, QueryTriggerInteraction.Collide);

            // Cherche l'animal le plus proche touché par le rayon (poisson, crabe, tortue...)
            SpeciesData found = null;
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                var d = h.collider.GetComponentInParent<SpeciesData>();
                if (d != null && h.distance < best) { best = h.distance; found = d; }
            }

            if (found != null)
            {
                // Animal visé : fiche (réaffichée seulement si la cible change)
                if (found != lastTarget)
                {
                    var identity = found.GetComponentInParent<M2_FishIdentity>();
                    if (identity != null) tablet.ShowFish(identity);   // Poisson : fiche complète
                    else tablet.ShowAnimal(found);                      // Crabe, tortue : fiche simple
                }
                lastTarget = found;
                noTargetTime = 0f;
                return;
            }

            // Aucune cible : après un petit délai, retour au radar
            lastTarget = null;
            noTargetTime += Time.deltaTime;
            if (noTargetTime >= returnDelay) tablet.SetScreen(M2_Tablet.TabletScreen.Radar);
        }
    }
}