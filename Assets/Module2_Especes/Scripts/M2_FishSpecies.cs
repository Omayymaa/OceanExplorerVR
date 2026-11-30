using UnityEngine;

namespace OceanExplorer.Module2
{
    // Famille du poisson (pour le classer par type)
    public enum FishFamily { Daurade, Sardine, Loup, Mulet, Rouget, Sar, Autre }

    // Stade de vie : un juvénile n'est pas pêchable
    public enum FishStage { Juvenile, Adult }

    // Fiche d'une espèce : un fichier de données par type de poisson
    [CreateAssetMenu(fileName = "Species_", menuName = "OceanExplorer/Fish Species")]
    public class M2_FishSpecies : ScriptableObject   // Le nom doit être identique au nom du fichier
    {
        [Header("Identité")]
        public string nomCommun = "Daurade royale";
        public string nomScientifique = "Sparus aurata";
        public FishFamily famille = FishFamily.Daurade;
        public Sprite photo;                       // Image affichée sur la tablette

        [Header("Adulte")]
        public float tailleAdulteMinCm = 25f;
        public float tailleAdulteMaxCm = 50f;
        public float poidsAdulteMinKg = 0.4f;
        public float poidsAdulteMaxKg = 2f;

        [Header("Juvénile")]
        public float tailleJuvenileMinCm = 5f;
        public float tailleJuvenileMaxCm = 15f;
        public float poidsJuvenileMinKg = 0.01f;
        public float poidsJuvenileMaxKg = 0.1f;

        [Header("Biologie")]
        public string habitat = "Fonds sableux et herbiers";
        public string regime = "Carnivore (mollusques, crustacés)";
        public string profondeur = "0 - 30 m";

        [Header("Règles de pêche")]
        public bool protege = false;               // Espèce protégée : jamais pêchable
        public float tailleMinPecheCm = 20f;       // Taille minimale légale
        [TextArea] public string description = "";

        // Taille aléatoire (cm) selon le stade
        public float RandomTaille(FishStage stage)
        {
            return stage == FishStage.Adult
                ? Random.Range(tailleAdulteMinCm, tailleAdulteMaxCm)
                : Random.Range(tailleJuvenileMinCm, tailleJuvenileMaxCm);
        }

        // Poids aléatoire (kg) selon le stade
        public float RandomPoids(FishStage stage)
        {
            return stage == FishStage.Adult
                ? Random.Range(poidsAdulteMinKg, poidsAdulteMaxKg)
                : Random.Range(poidsJuvenileMinKg, poidsJuvenileMaxKg);
        }
    }
}