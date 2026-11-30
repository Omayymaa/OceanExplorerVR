using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace OceanExplorer.Module2
{
    // Tablette world-space : vrai écran avec barre d'état, 3 onglets cliquables, compteurs
    // et bandeau du guide. À placer sur le Canvas de la tablette (Tablet_Canvas).
    public class M2_Tablet : MonoBehaviour
    {
        public static M2_Tablet Instance { get; private set; }   // Accès global : M2_Tablet.Instance

        [Header("Couleurs de l'écran")]
        public Color backgroundColor = new Color(0.04f, 0.12f, 0.20f);   // Fond de l'écran
        public Color barColor = new Color(0.02f, 0.07f, 0.12f);          // Barre d'état et barre du bas
        public Color tabColor = new Color(0.08f, 0.20f, 0.32f);          // Bouton inactif
        public Color tabActiveColor = new Color(0.12f, 0.42f, 0.62f);    // Bouton actif
        public Color textColor = new Color(0.9f, 0.95f, 1f);             // Texte principal
        public Color accentColor = new Color(0.5f, 1f, 0.6f);            // Compteurs

        // Zones de l'écran (en proportion du Canvas, de 0 à 1)
        const float navTop = 0.24f;        // Haut de la barre des boutons
        const float statusBottom = 0.86f;  // Bas de la barre d'état
        const float toastTop = 0.66f;      // Haut du bandeau du guide

        TMP_Text statusLeft, statusRight;      // Barre d'état
        TMP_Text homeText, messageText;        // Onglet Accueil : compteurs / message temporaire
        TMP_Text infoText;                     // Onglet Fiche
        TMP_Text guideText;                    // Onglet Guide (dernière phrase du guide)
        Image toastPanel;                      // Bandeau du guide (par-dessus l'écran)
        TMP_Text toastText;                    // Texte du bandeau
        readonly Image[] tabButtons = new Image[3];   // Les 3 boutons du bas

        int caught;              // Nombre de prises
        int tab;                 // Onglet affiché : 0 Accueil, 1 Fiche, 2 Guide
        float messageUntil;      // Moment où le message disparaît (0 = aucun message)
        float toastUntil;        // Moment où le bandeau du guide disparaît (0 = aucun)
        float refreshTimer;      // Temps entre deux mises à jour
        const string defaultInfo = "Aucun poisson sélectionné.\nScannez un poisson pour voir sa fiche.";
        const string defaultGuide = "Les messages du guide apparaîtront ici.";

        void Awake()
        {
            Instance = this;
            SetupCanvasForXR();
            BuildScreen();
            ShowInfo(defaultInfo);
            guideText.text = defaultGuide;      // Sans bandeau au démarrage
            SetCaught(0);
            ShowTab(0);
        }

        // Prépare le Canvas pour être cliqué avec les contrôleurs (rayon + gâchette)
        void SetupCanvasForXR()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null) canvas.worldCamera = Camera.main;

            var xrRaycaster = GetComponent<TrackedDeviceGraphicRaycaster>();
            if (xrRaycaster == null) gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            // Le raycaster souris classique est inutile en VR
            var classic = GetComponent<GraphicRaycaster>();
            if (classic != null) classic.enabled = false;
        }

        // Construit tout l'écran par le code
        void BuildScreen()
        {
            // Fond et barres
            MakeImage("Background", transform, 0f, 0f, 1f, 1f, backgroundColor);
            MakeImage("StatusBar", transform, 0f, statusBottom, 1f, 1f, barColor);
            MakeImage("NavBar", transform, 0f, 0f, 1f, navTop, barColor);

            // Barre d'état : nom à gauche, heure à droite
            statusLeft = MakeText("StatusLeft", transform, 0f, statusBottom, 0.6f, 1f, 16, TextAlignmentOptions.MidlineLeft, accentColor);
            statusRight = MakeText("StatusRight", transform, 0.6f, statusBottom, 1f, 1f, 16, TextAlignmentOptions.MidlineRight, textColor);
            statusLeft.text = "<b>Ocean OS</b>";

            // Contenu des onglets (même zone, un seul visible à la fois)
            homeText = MakeText("Home", transform, 0f, navTop, 1f, statusBottom, 20, TextAlignmentOptions.Center, accentColor);
            messageText = MakeText("Message", transform, 0f, navTop, 1f, statusBottom, 24, TextAlignmentOptions.Center, Color.white);
            infoText = MakeText("Info", transform, 0f, navTop, 1f, statusBottom, 20, TextAlignmentOptions.TopLeft, textColor);
            guideText = MakeText("Guide", transform, 0f, navTop, 1f, statusBottom, 22, TextAlignmentOptions.Center, textColor);
            messageText.text = "";

            // Bandeau du guide : opaque (alpha 1), par-dessus le contenu, au-dessus des boutons
            toastPanel = MakeImage("GuideToast", transform, 0f, navTop, 1f, toastTop + 0.2f, new Color(0.02f, 0.07f, 0.12f, 1f));
            toastPanel.raycastTarget = false;                 // Ne bloque pas le rayon
            toastText = MakeText("ToastText", toastPanel.transform, 0f, 0f, 1f, 1f, 17, TextAlignmentOptions.MidlineLeft, textColor);
            toastPanel.gameObject.SetActive(false);

            // 3 boutons en bas
            MakeTabButton(0, "Accueil", 0.02f, 0.34f);
            MakeTabButton(1, "Fiche", 0.34f, 0.66f);
            MakeTabButton(2, "Guide", 0.66f, 0.98f);
        }

        // Image de couleur unie qui remplit une zone
        Image MakeImage(string objName, Transform parent, float xMin, float yMin, float xMax, float yMax, Color color)
        {
            var go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        // Texte TMP qui remplit une zone (ne bloque pas le rayon des contrôleurs)
        TMP_Text MakeText(string objName, Transform parent, float xMin, float yMin, float xMax, float yMax,
                          float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(14f, 0f);      // Marges gauche/droite seulement (pixels du Canvas)
            rt.offsetMax = new Vector2(-14f, 0f);

            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;   // Le texte reste visible même dans une zone fine
            t.raycastTarget = false;                  // Seul le bouton reçoit le clic
            return t;
        }

        // Bouton d'onglet cliquable
        void MakeTabButton(int index, string label, float xMin, float xMax)
        {
            var img = MakeImage("Tab_" + label, transform, xMin, 0.04f, xMax - 0.02f, navTop - 0.04f, tabColor);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            // Teintes au survol et au clic (le rayon du contrôleur survole le bouton)
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            btn.colors = colors;

            int i = index;
            btn.onClick.AddListener(() => ShowTab(i));

            var t = MakeText("Label", img.transform, 0f, 0f, 1f, 1f, 18, TextAlignmentOptions.Center, Color.white);
            t.text = "<b>" + label + "</b>";
            tabButtons[index] = img;
        }

        // Change d'onglet
        public void ShowTab(int index)
        {
            tab = index;
            ApplyTab();
        }

        // Affiche seulement le contenu de l'onglet actif et colore le bon bouton
        void ApplyTab()
        {
            bool hasMessage = messageUntil > 0f;
            // Le bandeau du guide n'est pas affiché sur l'onglet Guide (le texte y est déjà)
            bool toastVisible = toastUntil > 0f && tab != 2;
            homeText.gameObject.SetActive(tab == 0 && !hasMessage && !toastVisible);   // Compteurs cachés sous le bandeau
            messageText.gameObject.SetActive(tab == 0 && hasMessage);
            infoText.gameObject.SetActive(tab == 1);
            guideText.gameObject.SetActive(tab == 2);
            toastPanel.gameObject.SetActive(toastVisible);
            for (int i = 0; i < tabButtons.Length; i++)
                if (tabButtons[i] != null) tabButtons[i].color = (i == tab) ? tabActiveColor : tabColor;
        }

        // Affiche un message temporaire sur l'accueil (ex : "Pêché : Daurade royale")
        public void ShowMessage(string msg, Color color, float duration = 2f)
        {
            messageText.text = msg;
            messageText.color = color;
            messageUntil = Time.time + duration;
            tab = 0;                                  // Revient sur l'accueil pour montrer le message
            ApplyTab();
        }

        // Affiche un texte dans l'onglet Fiche
        public void ShowInfo(string text)
        {
            infoText.text = text;
        }

        // Affiche la fiche complète d'un poisson et ouvre l'onglet Fiche (utilisé par le scanner)
        public void ShowFish(M2_FishIdentity id)
        {
            if (id == null || id.species == null) { ShowInfo(defaultInfo); return; }
            var s = id.species;
            string stage = id.stage == FishStage.Juvenile ? "Juvénile" : "Adulte";
            string status = s.protege ? "<color=#FF6659>Protégée</color>"
                          : id.IsCatchable ? "<color=#73FF8C>Pêchable</color>"
                          : "<color=#FFCC59>Non pêchable : " + id.RefusalReason + "</color>";
            ShowInfo("<b>" + s.nomCommun + "</b>  <i><size=75%>" + s.nomScientifique + "</size></i>\n"
                   + stage + " : " + id.tailleCm.ToString("0") + " cm, " + id.poidsKg.ToString("0.00") + " kg\n"
                   + s.habitat + "\n"
                   + status);
            ShowTab(1);
        }

        // Affiche une phrase du guide : bandeau temporaire + mémorisée dans l'onglet Guide
        public void ShowGuide(string text, float duration = 5f)
        {
            guideText.text = text;
            toastText.text = "<color=#80FF99><b>Guide</b></color>  " + text;
            toastUntil = Time.time + duration;
            ApplyTab();
        }

        // Cache le bandeau du guide (quand la voix est coupée)
        public void HideGuideToast()
        {
            toastUntil = 0f;
            ApplyTab();
        }

        // Met à jour le compteur de prises
        public void SetCaught(int total)
        {
            caught = total;
            RefreshCounters();
        }

        // Écrit les compteurs (prises + animaux présents)
        void RefreshCounters()
        {
            int fish = GameObject.FindGameObjectsWithTag("Fish").Length;
            int others = GameObject.FindGameObjectsWithTag("Species").Length;
            homeText.text = "<size=130%>Pêchés : <b>" + caught + "</b></size>\n"
                          + "Poissons : " + fish + "\nCrabes et tortues : " + others;
        }

        // Vrai si le rayon (ex : celui du harpon) vise l'écran : on ne tire pas dans ce cas
        public bool IsAimedAt(Ray ray)
        {
            var rt = (RectTransform)transform;
            var plane = new Plane(transform.forward, transform.position);
            if (!plane.Raycast(ray, out float distance) || distance > 3f) return false;
            Vector3 local = transform.InverseTransformPoint(ray.GetPoint(distance));
            return rt.rect.Contains(new Vector2(local.x, local.y));
        }

        // [NOUVEAU] Clic sur un bouton de la tablette avec un rayon (gâchette ou clic gauche).
        // Retourne true si un bouton a été touché. Fonctionne pour tous les boutons du Canvas (onglets, quiz...).
        public bool ClickAt(Ray ray)
        {
            var plane = new Plane(transform.forward, transform.position);
            if (!plane.Raycast(ray, out float distance) || distance > 3f) return false;
            Vector3 worldPoint = ray.GetPoint(distance);       // Point visé sur l'écran

            // Cherche un bouton actif qui contient ce point
            foreach (var btn in GetComponentsInChildren<Button>())
            {
                if (!btn.interactable) continue;
                var rt = (RectTransform)btn.transform;
                Vector3 local = rt.InverseTransformPoint(worldPoint);
                if (rt.rect.Contains(new Vector2(local.x, local.y)))
                {
                    btn.onClick.Invoke();                      // Appuie sur le bouton
                    return true;
                }
            }
            return false;
        }

        void Update()
        {
            // Efface le message une fois le délai écoulé
            if (messageUntil > 0f && Time.time > messageUntil)
            {
                messageText.text = "";
                messageUntil = 0f;
                ApplyTab();
            }

            // Cache le bandeau du guide une fois le délai écoulé
            if (toastUntil > 0f && Time.time > toastUntil)
            {
                toastUntil = 0f;
                ApplyTab();
            }

            // Met à jour compteurs et heure toutes les 0,5 s
            refreshTimer += Time.deltaTime;
            if (refreshTimer > 0.5f)
            {
                refreshTimer = 0f;
                RefreshCounters();
                statusRight.text = DateTime.Now.ToString("HH:mm");
            }
        }
    }
}