using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Un appât proposé au joueur : son type, son nom affiché, son modèle 3D et sa taille
    [System.Serializable]
    public class M4_BaitOption
    {
        public M4_BaitType type;
        public string displayName = "Crevette";
        public GameObject prefab;
        public float scale = 0.2f;   // même taille que dans la boîte à appâts
    }

    // Appât choisi : par la boîte à appâts (clic) ou par les touches 1 à 4
    public class M4_BaitSelector : MonoBehaviour
    {
        public static M4_BaitSelector Instance { get; private set; }

        public M4_BaitOption[] baits;

        int current;
        bool textShown;

        public int CurrentIndex => current;
        public M4_BaitOption Current => (baits != null && baits.Length > 0) ? baits[current] : null;

        void Awake()
        {
            Instance = this;
        }

        void Update()
        {
            // Premier affichage (après le Start du PecheManager)
            if (!textShown) { RefreshText(); textShown = true; }

            // Raccourcis clavier : touches du haut OU pavé numérique
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SelectBait(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SelectBait(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SelectBait(2);
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SelectBait(3);
        }

        public void SelectBait(int index)
        {
            if (baits == null || index < 0 || index >= baits.Length) return;
            current = index;
            RefreshText();
            M4_PecheManager.Instance.ShowMessage("Appât choisi : " + baits[current].displayName + " (au prochain lancer)");
        }

        // Rappel en haut de l'écran : l'appât choisi est en gras et en jaune
        void RefreshText()
        {
            if (M4_PecheManager.Instance == null || Current == null) return;
            M4_PecheManager.Instance.modeText.richText = true;
            M4_PecheManager.Instance.modeText.text =
                "Appât : <b><color=#FFD700>" + Current.displayName + "</color></b>"
                + "   |   Regarde la boîte à appâts + clic (ou 1-4)   |   Espace : lancer   |   E : remonter";
        }
    }
}