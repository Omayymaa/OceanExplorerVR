using UnityEngine;

namespace OceanExplorer.Module4
{
    // Un appât proposé au joueur : son type, son nom affiché, son modèle 3D et sa taille sur l'hameçon
    [System.Serializable]
    public class M4_BaitOption
    {
        public M4_BaitType type;
        public string displayName = "Crevette";
        public GameObject prefab;
        public float scale = 0.2f;
    }

    // Appât actuellement choisi.
    // En VR, on le choisit en attrapant l'appât dans la boîte et en le posant au bout de la canne
    // (M4_BaitSocket / M4_BaitHome appellent SelectBait). Plus de touches du clavier.
    public class M4_BaitSelector : MonoBehaviour
    {
        public static M4_BaitSelector Instance { get; private set; }

        public M4_BaitOption[] baits;

        int current;
        bool textShown;

        public M4_BaitOption Current => (baits != null && baits.Length > 0) ? baits[current] : null;
        public int CurrentIndex => current;

        // Nombre de fois que le joueur a posé un appât sur la canne (même s'il reprend le même)
        public int Picks { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        void Update()
        {
            // Premier affichage (après le Start du PecheManager)
            if (!textShown) { RefreshText(); textShown = true; }
        }

        public void SelectBait(int index)
        {
            if (baits == null || index < 0 || index >= baits.Length) return;
            current = index;
            Picks++;
            RefreshText();
            if (M4_PecheManager.Instance != null)
                M4_PecheManager.Instance.ShowMessage("Appât choisi : " + baits[current].displayName + " (au prochain lancer)");
        }

        void RefreshText()
        {
            if (M4_PecheManager.Instance == null || M4_PecheManager.Instance.modeText == null || Current == null) return;
            M4_PecheManager.Instance.modeText.text =
                "Appât : " + Current.displayName + "   |   Attrape un appât et pose-le sur la canne   |   Gâchette : lancer / remonter";
        }
    }
}