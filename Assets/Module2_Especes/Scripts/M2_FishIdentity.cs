using UnityEngine;
using OceanExplorer.Common;

namespace OceanExplorer.Module2
{
    // Identité d'un poisson : espèce + stade + taille + poids.
    // Un juvénile, un poisson trop petit ou une espèce protégée n'est pas pêchable.
    public class M2_FishIdentity : MonoBehaviour
    {
        [Header("Espèce")]
        public M2_FishSpecies species;          // Fiche de l'espèce (ScriptableObject)

        [Header("Génération")]
        [Range(0f, 1f)] public float juvenileChance = 0.3f;   // Probabilité d'être juvénile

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

        void Awake()
        {
            if (species == null) return;

            // Tire le stade, la taille et le poids
            stage = Random.value < juvenileChance ? FishStage.Juvenile : FishStage.Adult;
            tailleCm = species.RandomTaille(stage);
            poidsKg = species.RandomPoids(stage);

            // Adapte la taille visuelle : un juvénile paraît plus petit
            float reference = (species.tailleAdulteMinCm + species.tailleAdulteMaxCm) * 0.5f;
            float factor = Mathf.Clamp(tailleCm / reference, 0.4f, 1.3f);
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