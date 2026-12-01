using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OceanExplorer.Common;

namespace OceanExplorer.Module2
{
    // Tablette world-space automatique (aucun bouton, aucun clic) :
    //  - Accueil : compteurs (mode Harpon)
    //  - Radar   : animaux autour de soi (mode Scanner sans cible)
    //  - Fiche   : détails de l'animal visé (mode Scanner avec cible)
    //  - Quiz    : question après une prise (réponses avec la main gauche)
    // À placer sur le Canvas de la tablette (Tablet_Canvas).
    public class M2_Tablet : MonoBehaviour
    {
        public static M2_Tablet Instance { get; private set; }   // Accès global : M2_Tablet.Instance

        // Les 4 écrans possibles
        public enum TabletScreen { Home, Radar, Fiche, Quiz }

        [Header("Couleurs de l'écran")]
        public Color backgroundColor = new Color(0.04f, 0.12f, 0.20f);   // Fond de l'écran
        public Color barColor = new Color(0.02f, 0.07f, 0.12f);          // Barre d'état et barre du bas
        public Color textColor = new Color(0.9f, 0.95f, 1f);             // Texte principal
        public Color accentColor = new Color(0.5f, 1f, 0.6f);            // Compteurs

        [Header("Radar")]
        public float radarRange = 15f;       // Portée du radar (mètres)
        public float radarRefresh = 0.25f;   // Mise à jour des points (secondes)
        public float radarSize = 130f;       // Taille du disque (pixels du canvas)
        public float dotSize = 6f;           // Taille d'un point

        // Zones de l'écran (en proportion du Canvas, de 0 à 1)
        const float contentBottom = 0.08f;   // Bas de la zone de contenu
        const float statusBottom = 0.86f;    // Bas de la barre d'état

        TMP_Text statusLeft, statusRight;    // Barre d'état
        TMP_Text homeText, messageText;      // Accueil : compteurs / message temporaire
        TMP_Text infoText;                   // Fiche de l'animal
        TMP_Text quizText;                   // Quiz : question, réponses, résultat
        RectTransform radarGroup;            // Radar (disque + légende)
        RectTransform radarDisc;             // Zone où les points sont dessinés
        readonly List<Image> dots = new List<Image>();   // Points réutilisés (pas de création à chaque frame)

        int caught;                          // Nombre de prises
        public int Caught => caught;         // Nombre de prises, lu par M2_ToolSwitcher (retour au scanner après la pêche)
        public bool QuizActive => screen == TabletScreen.Quiz;   // Vrai pendant un quiz
        TabletScreen screen = TabletScreen.Home;   // Écran affiché
        float messageUntil;                  // Moment où le message disparaît (0 = aucun)
        float refreshTimer;                  // Temps entre deux mises à jour des compteurs
        float radarTimer;                    // Temps entre deux mises à jour du radar
        Transform cam;                       // Caméra du joueur (centre du radar)
        const string defaultInfo = "Aucun animal sélectionné.\nVisez un animal avec le scanner.";

        void Awake()
        {
            Instance = this;
            var canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null) canvas.worldCamera = Camera.main;
            BuildScreen();
            ShowInfo(defaultInfo);
            SetCaught(0);
            ApplyScreen();
        }

        void Start() { cam = Camera.main != null ? Camera.main.transform : null; }

        // ---------- Règle de pêche commune (poissons ET crabes) ----------

        // Pêchable = tag Fish ou Crab, non protégé, et adulte de taille légale (si l'animal a une fiche)
        public static bool IsCatchableAnimal(SpeciesData d)
        {
            if (d == null || d.protege) return false;
            string tag = d.gameObject.tag;
            if (tag != "Fish" && tag != "Crab") return false;          // Tortues, etc. : non pêchables

            // Crabe (ou autre animal) avec fiche : taille minimale de la fiche
            var animal = d.GetComponentInParent<M2_AnimalIdentity>();
            if (animal != null) return animal.IsCatchable;

            // Poisson avec fiche : adulte de taille légale
            var id = d.GetComponentInParent<M2_FishIdentity>();
            return id == null || id.IsCatchable;                        // Sans fiche : pêchable
        }

        // ---------- Construction de l'écran par le code ----------
        void BuildScreen()
        {
            // Fond et barres
            MakeImage("Background", transform, 0f, 0f, 1f, 1f, backgroundColor);
            MakeImage("StatusBar", transform, 0f, statusBottom, 1f, 1f, barColor);
            MakeImage("BottomBar", transform, 0f, 0f, 1f, contentBottom, barColor);

            // Barre d'état : nom à gauche, heure à droite
            statusLeft = MakeText("StatusLeft", transform, 0f, statusBottom, 0.6f, 1f, 16, TextAlignmentOptions.MidlineLeft, accentColor);
            statusRight = MakeText("StatusRight", transform, 0.6f, statusBottom, 1f, 1f, 16, TextAlignmentOptions.MidlineRight, textColor);
            statusLeft.text = "<b>Ocean OS</b>";

            // Contenus (même zone, un seul visible à la fois)
            homeText = MakeText("Home", transform, 0f, contentBottom, 1f, statusBottom, 20, TextAlignmentOptions.Center, accentColor);
            infoText = MakeText("Info", transform, 0f, contentBottom, 1f, statusBottom, 20, TextAlignmentOptions.Left, textColor);
            quizText = MakeText("Quiz", transform, 0f, contentBottom, 1f, statusBottom, 15, TextAlignmentOptions.Left, textColor);
            messageText = MakeText("Message", transform, 0f, contentBottom, 1f, statusBottom, 24, TextAlignmentOptions.Center, Color.white);
            messageText.text = "";

            BuildRadar();
        }

        // Radar : disque à gauche, légende à droite
        void BuildRadar()
        {
            radarGroup = NewRect("Radar", transform);
            radarGroup.anchorMin = new Vector2(0f, contentBottom);
            radarGroup.anchorMax = new Vector2(1f, statusBottom);
            radarGroup.offsetMin = radarGroup.offsetMax = Vector2.zero;

            // Disque du radar
            radarDisc = NewRect("Radar_Disc", radarGroup);
            radarDisc.anchorMin = radarDisc.anchorMax = new Vector2(0.3f, 0.5f);
            radarDisc.sizeDelta = new Vector2(radarSize, radarSize);
            var discImg = radarDisc.gameObject.AddComponent<Image>();
            discImg.color = new Color(0.05f, 0.25f, 0.2f, 1f);
            discImg.raycastTarget = false;

            // Point central = le joueur (cyan)
            var me = NewRect("Radar_Me", radarDisc);
            me.anchorMin = me.anchorMax = new Vector2(0.5f, 0.5f);
            me.sizeDelta = new Vector2(dotSize + 2f, dotSize + 2f);
            var meImg = me.gameObject.AddComponent<Image>();
            meImg.color = Color.cyan;
            meImg.raycastTarget = false;

            // Légende
            var legend = MakeText("Radar_Legend", radarGroup, 0.55f, 0f, 1f, 1f, 14, TextAlignmentOptions.MidlineLeft, textColor);
            legend.text = "<b>RADAR</b>\n"
                        + "<color=#33ff66>● Pêchable</color>\n"
                        + "<color=#ffaa22>● Juvénile</color>\n"
                        + "<color=#ff4444>● Protégé</color>\n"
                        + "<color=#99b3cc>● Autre</color>";
        }

        static RectTransform NewRect(string n, Transform parent)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        // Image de couleur unie qui remplit une zone
        Image MakeImage(string objName, Transform parent, float xMin, float yMin, float xMax, float yMax, Color color)
        {
            var rt = NewRect(objName, parent);
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // Texte TMP qui remplit une zone
        TMP_Text MakeText(string objName, Transform parent, float xMin, float yMin, float xMax, float yMax,
                          float size, TextAlignmentOptions align, Color color)
        {
            var rt = NewRect(objName, parent);
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(14f, 0f);      // Marges gauche/droite seulement
            rt.offsetMax = new Vector2(-14f, 0f);

            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;   // Le texte reste visible même dans une zone fine
            t.raycastTarget = false;
            return t;
        }

        // ---------- Gestion des écrans ----------

        // Change d'écran (appelé automatiquement par M2_AutoScan). Ignoré pendant un quiz.
        public void SetScreen(TabletScreen s)
        {
            if (screen == s) return;
            if (screen == TabletScreen.Quiz) return;   // Le quiz garde l'écran jusqu'à EndQuiz()
            screen = s;
            ApplyScreen();
        }

        // Compatibilité : anciens appels ShowTab(0/1/2) -> Accueil / Fiche / Accueil
        public void ShowTab(int index)
        {
            SetScreen(index == 1 ? TabletScreen.Fiche : TabletScreen.Home);
        }

        // Affiche seulement le contenu de l'écran actif (un message temporaire passe par-dessus)
        void ApplyScreen()
        {
            bool hasMessage = messageUntil > 0f;
            messageText.gameObject.SetActive(hasMessage);
            homeText.gameObject.SetActive(!hasMessage && screen == TabletScreen.Home);
            infoText.gameObject.SetActive(!hasMessage && screen == TabletScreen.Fiche);
            quizText.gameObject.SetActive(!hasMessage && screen == TabletScreen.Quiz);
            radarGroup.gameObject.SetActive(!hasMessage && screen == TabletScreen.Radar);
            if (radarGroup.gameObject.activeSelf) radarTimer = radarRefresh;   // Radar mis à jour tout de suite
        }

        // ---------- Quiz ----------

        // Affiche (ou met à jour) le texte du quiz et passe sur l'écran Quiz
        public void ShowQuiz(string text)
        {
            quizText.text = text;
            screen = TabletScreen.Quiz;
            ApplyScreen();
        }

        // Ferme le quiz et revient à l'accueil
        public void EndQuiz()
        {
            if (screen != TabletScreen.Quiz) return;
            screen = TabletScreen.Home;
            ApplyScreen();
        }

        // Message temporaire par-dessus l'écran (ex : "Pêché : Daurade royale")
        public void ShowMessage(string msg, Color color, float duration = 2f)
        {
            messageText.text = msg;
            messageText.color = color;
            messageUntil = Time.time + duration;
            ApplyScreen();
        }

        // Affiche un texte dans la fiche
        public void ShowInfo(string text)
        {
            infoText.text = text;
        }

        // Affiche la fiche complète d'un poisson et ouvre l'écran Fiche
        public void ShowFish(M2_FishIdentity id)
        {
            if (id == null || id.species == null)
            {
                // Pas de fiche espèce : on utilise la fiche simple de l'animal
                var data = id != null ? id.GetComponentInParent<SpeciesData>() : null;
                if (data != null) { ShowAnimal(data); return; }
                ShowInfo(defaultInfo);
                SetScreen(TabletScreen.Fiche);
                return;
            }
            var s = id.species;
            string stage = id.stage == FishStage.Juvenile ? "Juvénile" : "Adulte";
            string status = s.protege ? "<color=#FF6659>Protégée</color>"
                          : id.IsCatchable ? "<color=#73FF8C>Pêchable</color>"
                          : "<color=#FFCC59>Non pêchable : " + id.RefusalReason + "</color>";
            ShowInfo("<b>" + s.nomCommun + "</b>  <i><size=75%>" + s.nomScientifique + "</size></i>\n"
                   + stage + " : " + id.tailleCm.ToString("0") + " cm, " + id.poidsKg.ToString("0.00") + " kg\n"
                   + s.habitat + "\n"
                   + status);
            SetScreen(TabletScreen.Fiche);
        }

        // Fiche d'un crabe, d'une tortue ou de tout animal : complète s'il a une fiche espèce, simple sinon
        public void ShowAnimal(SpeciesData d)
        {
            if (d == null) return;

            // Fiche complète (M2_AnimalSpecies) : nom scientifique, taille, poids, habitat, statut
            var animal = d.GetComponentInParent<M2_AnimalIdentity>();
            if (animal != null && animal.species != null)
            {
                var s = animal.species;
                string reason = animal.RefusalReason;
                string st = s.protege ? "<color=#FF6659>Protégée</color>"
                          : IsCatchableAnimal(d) ? "<color=#73FF8C>Pêchable</color>"
                          : "<color=#FFCC59>Non pêchable" + (reason != "" ? " : " + reason : "") + "</color>";
                string poids = animal.poidsKg >= 1f ? animal.poidsKg.ToString("0.0") : animal.poidsKg.ToString("0.00");
                ShowInfo("<b>" + s.nomCommun + "</b>  <i><size=75%>" + s.nomScientifique + "</size></i>\n"
                       + animal.tailleCm.ToString("0") + " cm, " + poids + " kg\n"
                       + s.habitat + "\n"
                       + st);
                SetScreen(TabletScreen.Fiche);
                return;
            }

            // Fiche simple (animal sans fiche espèce)
            string status = d.protege ? "<color=#FF6659>Protégée</color>"
                          : IsCatchableAnimal(d) ? "<color=#73FF8C>Pêchable</color>"
                          : "<color=#FFCC59>Non pêchable</color>";
            ShowInfo("<b>" + d.nom + "</b>\nTaille : " + d.taille.ToString("0") + " cm\n" + status);
            SetScreen(TabletScreen.Fiche);
        }

        // Le guide est maintenant uniquement sonore : ces méthodes sont gardées pour la compatibilité
        public void ShowGuide(string text, float duration = 5f) { }
        public void HideGuideToast() { }

        // Plus de clic sur la tablette : le harpon tire toujours normalement
        public bool IsAimedAt(Ray ray) { return false; }
        public void ClickAt(Ray ray) { }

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

        // ---------- Radar ----------

        // Replace les points selon la position des animaux autour du joueur (poissons, crabes, tortues)
        void RefreshRadar()
        {
            if (cam == null) return;
            var animals = FindObjectsByType<SpeciesData>(FindObjectsSortMode.None);
            Quaternion yaw = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);   // Le haut du radar = devant toi
            float radius = radarSize * 0.5f - dotSize;
            int used = 0;

            foreach (var a in animals)
            {
                // Position de l'animal dans le repère du joueur (x = droite, z = devant)
                Vector3 local = Quaternion.Inverse(yaw) * (a.transform.position - cam.position);
                Vector2 p = new Vector2(local.x, local.z);
                if (p.magnitude > radarRange) continue;      // Hors portée

                var dot = GetDot(used++);
                dot.rectTransform.anchoredPosition = p / radarRange * radius;
                dot.color = DotColor(a);
            }

            // Cache les points inutilisés
            for (int i = used; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
        }

        // Couleur selon l'état de l'animal
        static Color DotColor(SpeciesData d)
        {
            if (d.protege) return new Color(1f, 0.27f, 0.27f);                  // Protégé : rouge
            if (IsCatchableAnimal(d)) return new Color(0.2f, 1f, 0.4f);         // Pêchable (poisson ou crabe) : vert
            string tag = d.gameObject.tag;
            if (tag == "Fish" || tag == "Crab") return new Color(1f, 0.67f, 0.13f);   // Juvénile / trop petit : orange
            return new Color(0.6f, 0.7f, 0.8f);                                 // Autre (tortue...) : gris-bleu
        }

        // Récupère (ou crée) un point
        Image GetDot(int i)
        {
            if (i >= dots.Count)
            {
                var r = NewRect("Dot", radarDisc);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(dotSize, dotSize);
                var img = r.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                dots.Add(img);
            }
            dots[i].gameObject.SetActive(true);
            return dots[i];
        }

        void Update()
        {
            // Efface le message une fois le délai écoulé
            if (messageUntil > 0f && Time.time > messageUntil)
            {
                messageText.text = "";
                messageUntil = 0f;
                ApplyScreen();
            }

            // Radar : mise à jour régulière quand il est visible
            if (radarGroup.gameObject.activeSelf)
            {
                radarTimer += Time.deltaTime;
                if (radarTimer >= radarRefresh) { radarTimer = 0f; RefreshRadar(); }
            }

            // Compteurs et heure toutes les 0,5 s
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