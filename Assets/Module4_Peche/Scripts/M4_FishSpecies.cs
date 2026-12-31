using UnityEngine;

namespace OceanExplorer.Module4
{
    // Les 4 appâts disponibles
    public enum M4_BaitType { Crevette, Crabe, Seiche, Coquillage }

    // Un appât + son pouvoir d'attraction sur ce poisson (0 = ignoré, 1 = idéal)
    [System.Serializable]
    public class M4_BaitPreference
    {
        public M4_BaitType bait;
        [Range(0f, 1f)] public float attraction = 1f;
    }

    // Espèce du poisson et appâts qu'il aime (réglés dans l'Inspector)
    public class M4_FishSpecies : MonoBehaviour
    {
        public string speciesName = "Dorade";
        public M4_BaitPreference[] preferences;

        [Header("Combat")]
        [Range(0f, 1f)] public float strength = 0.5f;   // 0 = très facile, 1 = très fort

        [Header("Taille (en mètres)")]
        public float minLength = 0.15f;                 // plus petit poisson possible
        public float maxLength = 0.40f;                 // plus grand poisson possible
        public float legalMinimum = 0.23f;              // taille minimum pour avoir le droit de le garder

        float length;

        // Taille de CE poisson : tirée au hasard une seule fois, arrondie au centimètre
        public float Length
        {
            get
            {
                if (length <= 0f) length = Mathf.Round(Random.Range(minLength, maxLength) * 100f) / 100f;
                return length;
            }
        }

        // Assez grand pour être gardé ? (comparaison en centimètres entiers)
        public bool IsLegal => Mathf.RoundToInt(Length * 100f) >= Mathf.RoundToInt(legalMinimum * 100f);

        // Renvoie l'attraction de cet appât (0 si le poisson ne l'aime pas)
        public float GetAttraction(M4_BaitType bait)
        {
            foreach (M4_BaitPreference p in preferences)
                if (p.bait == bait) return p.attraction;
            return 0f;
        }

        public bool Likes(M4_BaitType bait)
        {
            return GetAttraction(bait) > 0f;
        }
    }
}