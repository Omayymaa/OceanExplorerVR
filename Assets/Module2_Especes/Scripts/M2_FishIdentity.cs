using UnityEngine;
using OceanExplorer.Common;

namespace OceanExplorer.Module2
{
    // Identité d'un poisson : espèce + stade + taille + poids.
    // Un juvénile, un poisson trop petit ou une espèce protégée n'est pas pêchable.
    // La taille visible dépend de la taille réelle : petit = à relâcher, grand = pêchable.
    public class M2_FishIdentity : MonoBehaviour
    {
        [Header("Espèce")]
        public M2_FishSpecies species;          // Fiche de l'espèce (ScriptableObject)

        [Header("Génération")]
        [Range(0f, 1f)] public float juvenileChance = 0.3f;   // Probabilité d'être juvénile

        [Header("Taille visible (1 = taille du modèle)")]
        [Tooltip("Taille visible des plus petits poissons.")]
        public float smallestScale = 0.3f;
        [Tooltip("Taille visible des plus gros poissons.")]
        public float biggestScale = 1f;
        [Tooltip("Taille visible d'un poisson qui a exactement la taille légale de pêche.")]
        public float legalSizeScale = 0.7f;

        [Header("Valeurs tirées au hasard (lecture seule)")]
        public FishStage stage;                 // Juvénile ou adulte
        public float tailleCm;                  // Taille réelle en cm
        public float poidsKg;                   // Poids réel en kg

        // Vrai si le poisson peut être pêché
        public bool IsCatchable
        {
            get
            {
                if (species == null) return true;               // Pas de fiche : comportement ancien
                if (species.protege) return false;              // Espèce protégée
                if (stage == FishStage.Juvenile) return false;  // Juvénile : on le laisse grandir
                return tailleCm >= species.tailleMinPecheCm;    // Taille minimale légale
            }
        }

        // Raison du refus (affichée sur la tablette)
        public string RefusalReason
        {
            get
            {
                if (species == null) return "";
                if (species.protege) return "Espèce protégée";
                if (stage == FishStage.Juvenile) return "Juvénile : à relâcher";
                if (tailleCm < species.tailleMinPecheCm) return "Sous la taille minimale";
                return "";
            }
        }

        // Taille visible (multiplicateur) selon la taille réelle et la taille minimale de pêche :
        //  - sous la taille légale : plus petit (legalScale * belowFactor * r)
        //  - taille légale ou plus : legalScale, puis de plus en plus grand (growth)
        // Sans taille légale (minPecheCm <= 0) : proportionnel à la taille moyenne.
        // Les valeurs par défaut sont utilisées aussi par M2_AnimalIdentity (crabes, tortues).
        public static float VisualFactor(float tailleCm, float minPecheCm, float fallbackCm, float minScale, float maxScale,
                                         float legalScale = 1f, float growth = 0.5f, float belowFactor = 0.8f)
        {
            if (minPecheCm <= 0f)
                return Mathf.Clamp(tailleCm / Mathf.Max(0.1f, fallbackCm), minScale, maxScale);

            float r = tailleCm / minPecheCm;                          // 1 = exactement la taille légale
            float f = r < 1f ? legalScale * belowFactor * r           // Sous la taille légale : petit
                             : legalScale + (r - 1f) * growth;        // Légal ou plus : normal à grand
            return Mathf.Clamp(f, minScale, maxScale);
        }

        void Awake()
        {
            if (species == null) return;

            // Tire le stade, la taille et le poids
            stage = Random.value < juvenileChance ? FishStage.Juvenile : FishStage.Adult;
            tailleCm = species.RandomTaille(stage);
            poidsKg = species.RandomPoids(stage);

            // Taille visible : un poisson trop petit paraît petit, un poisson pêchable paraît plus grand
            float reference = (species.tailleAdulteMinCm + species.tailleAdulteMaxCm) * 0.5f;
            float factor = VisualFactor(tailleCm, species.tailleMinPecheCm, reference,
                                        smallestScale, biggestScale, legalSizeScale, 0.3f, 0.85f);
            transform.localScale *= factor;

            // Garde le script commun SpeciesData cohérent (étiquette 3D, protégé)
            var data = GetComponent<SpeciesData>();
            if (data != null)
            {
                data.nom = species.nomCommun + (stage == FishStage.Juvenile ? " (juvénile)" : "");
                data.taille = tailleCm;
                data.protege = species.protege;
            }
        }
    }
}