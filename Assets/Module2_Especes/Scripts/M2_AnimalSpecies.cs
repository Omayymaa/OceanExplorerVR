using UnityEngine;

namespace OceanExplorer.Module2
{
    // Type d'animal (pour le classer)
    public enum AnimalKind { Crabe, Tortue, Autre }

    // Fiche d'une espèce de crabe ou de tortue : un fichier de données par espèce
    [CreateAssetMenu(fileName = "Species_", menuName = "OceanExplorer/Animal Species (crabe, tortue)")]
    public class M2_AnimalSpecies : ScriptableObject
    {
        [Header("Identité")]
        public string nomCommun = "Crabe vert";
        public string nomScientifique = "Carcinus aestuarii";
        public AnimalKind kind = AnimalKind.Crabe;
        public Sprite photo;                       // Image facultative

        [Header("Taille et poids")]
        public float tailleMinCm = 4f;             // Taille (carapace) minimale
        public float tailleMaxCm = 7f;             // Taille (carapace) maximale
        public float poidsMinKg = 0.03f;
        public float poidsMaxKg = 0.1f;

        [Header("Biologie")]
        public string habitat = "Rochers, herbiers et zones peu profondes";
        public string regime = "Omnivore (algues, petits mollusques)";
        public string profondeur = "0 - 10 m";

        [Header("Règles de pêche")]
        public bool protege = false;               // Espèce protégée : jamais pêchable
        public float tailleMinPecheCm = 4f;        // Taille minimale de capture
        [TextArea] public string description = "";

        // Taille aléatoire (cm)
        public float RandomTaille() { return Random.Range(tailleMinCm, tailleMaxCm); }

        // Poids aléatoire (kg)
        public float RandomPoids() { return Random.Range(poidsMinKg, poidsMaxKg); }
    }
}