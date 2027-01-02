using TMPro;
using UnityEngine;

namespace OceanExplorer.Module4
{
    // Interface (UI) du module pêche à la canne + ambiance (brouillard d'horizon)
    public class M4_PecheManager : MonoBehaviour
    {
        public static M4_PecheManager Instance { get; private set; }

        [Header("Panneau en bois du bateau (Panneau_Messages)")]
        public TMP_Text messageText;
        public TMP_Text modeText;

        [Header("Brouillard d'horizon (cache le bord de la mer)")]
        public bool useFog = true;
        public Color fogColor = new Color(0.72f, 0.82f, 0.90f);   // bleu ciel clair
        public float fogStart = 30f;
        public float fogEnd = 120f;

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            RenderSettings.fog = useFog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;

            ShowMessage("Attrape un appât dans la boîte et pose-le au bout de ta canne");
            if (modeText != null) modeText.text = "Pêche à la canne : gâchette pour lancer et remonter";
        }

        public void ShowMessage(string msg)
        {
            if (messageText != null) messageText.text = msg;
        }
    }
}