using UnityEngine;
using OceanExplorer.Common;

namespace OceanExplorer.Module2
{
    // Identité d'un crabe ou d'une tortue : espèce + taille + poids tirés au hasard.
    // À placer sur le prefab de l'animal (à côté de SpeciesData).
    public class M2_AnimalIdentity : MonoBehaviour
    {
        [Header("Espèce")]
        public M2_AnimalSpecies species;        // Fiche de l'espèce (ScriptableObject)

        [Header("Valeurs tirées au hasard (lecture seule)")]
        public float tailleCm;                  // Taille réelle en cm
        public float poidsKg;                   // Poids réel en kg

        // Vrai si l'animal peut être pêché (le tag Fish/Crab est vérifié par la tablette)
        public bool IsCatchable
        {
            get
            {
                if (species == null) return true;               // Pas de fiche : comportement ancien
                if (species.protege) return false;              // Espèce protégée
                return tailleCm >= species.tailleMinPecheCm;    // Taille minimale
            }
        }

        // Raison du refus (affichée sur la tablette)
        public string RefusalReason
        {
            get
            {
                if (species == null) return "";
                if (species.protege) return "Espèce protégée";
                if (tailleCm < species.tailleMinPecheCm) return "Sous la taille minimale";
                return "";
            }
        }

        void Awake()
        {
            if (species == null) return;

            // Tire la taille et le poids
            tailleCm = species.RandomTaille();
            poidsKg = species.RandomPoids();

            // Légère variation visuelle selon la taille (reste discrète)
            float reference = (species.tailleMinCm + species.tailleMaxCm) * 0.5f;
            float factor = Mathf.Clamp(tailleCm / Mathf.Max(0.1f, reference), 0.85f, 1.15f);
            transform.localScale *= factor;

            // Garde le script commun SpeciesData cohérent (radar, scanner)
            var data = GetComponent<SpeciesData>();
            if (data != null)
            {
                data.nom = species.nomCommun;
                data.taille = tailleCm;
                data.protege = species.protege;
                data.description = species.description;
            }
        }
    }
}