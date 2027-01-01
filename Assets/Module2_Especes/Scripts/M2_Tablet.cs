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
        public float radarDiscSize = 150f;   // Taille du disque (pixels du canvas)
        public float dotPx = 9f;             // Taille d'un point (plus gros = plus lisible en VR)

        [Header("Accueil")]
        public int catchGoal = 10;           // Objectif de prises : la jauge circulaire se remplit jusqu'à cette valeur

        [Header("Confort de lecture")]
        public float fadeSpeed = 6f;         // Vitesse de l'apparition en fondu à chaque changement d'écran

        // Zones de l'écran (en proportion du Canvas, de 0 à 1)
        const float contentBottom = 0.13f;   // Bas de la zone de contenu (barre du bas = astuce)
        const float statusBottom = 0.85f;    // Bas de la barre d'état

        TMP_Text statusLeft, statusRight;    // Barre d'état
        TMP_Text messageText;                // Message temporaire
        TMP_Text hintText;                   // Astuce dans la barre du bas
        RectTransform homeGroup;             // Accueil : 3 tuiles de compteurs
        TMP_Text caughtValue, fishValue, otherValue;     // Valeurs de l'accueil
        Image gaugeFill;                     // Jauge circulaire (progression des prises)
        CanvasGroup contentFade;             // Fondu à chaque changement d'écran
        static Sprite roundedSprite, circleSprite, ringSprite, thickRingSprite, sheenSprite;   // Formes créées par le code
        TMP_Text infoText;                   // Fiche simple (texte libre : défaut ou animal sans fiche espèce)
        RectTransform ficheGroup;            // Fiche structurée (nom, statut, 3 stats, barre de taille, habitat)
        bool structured;                     // Vrai = fiche structurée affichée, faux = texte libre
        TMP_Text nameText, sciText, statusLabel, reasonText, sizeNote, habitatText;
        TMP_Text statSize, statWeight, statStage;
        Image statusPill, barFill;
        RectTransform barMarker;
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
        const string defaultInfo = "<size=130%><b>Aucun animal</b></size>\n<color=#9FB8CC>Visez un animal avec le scanner.</color>";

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
            MakeImage("Background", transform, 0f, 0f, 1f, 1f, backgroundColor, false);
            MakeImage("StatusBar", transform, 0f, statusBottom, 1f, 1f, barColor, false);
            MakeImage("BottomBar", transform, 0f, 0f, 1f, contentBottom, barColor, false);

            // Barre d'état : nom à gauche, heure à droite
            statusLeft = MakeText("StatusLeft", transform, 0f, statusBottom, 0.6f, 1f, 22, TextAlignmentOptions.MidlineLeft, accentColor);
            statusRight = MakeText("StatusRight", transform, 0.6f, statusBottom, 1f, 1f, 22, TextAlignmentOptions.MidlineRight, textColor);
            statusLeft.text = "<b>Ocean OS</b>";

            // Astuce dans la barre du bas (change selon l'écran)
            hintText = MakeText("Hint", transform, 0f, 0f, 1f, contentBottom, 17, TextAlignmentOptions.Center, new Color(0.6f, 0.75f, 0.9f));

            // Conteneur du contenu : un CanvasGroup pour le fondu entre les écrans
            var content = NewRect("Content", transform);
            content.anchorMin = Vector2.zero; content.anchorMax = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;
            contentFade = content.gameObject.AddComponent<CanvasGroup>();
            contentFade.blocksRaycasts = false;

            // Contenus (même zone, un seul visible à la fois)
            BuildHome(content);
            MakeImage("InfoCard", content, 0.02f, contentBottom + 0.015f, 0.98f, statusBottom - 0.015f, Color.Lerp(backgroundColor, Color.white, 0.07f), true);
            infoText = MakeText("Info", content, 0.03f, contentBottom + 0.02f, 0.97f, statusBottom - 0.02f, 24, TextAlignmentOptions.MidlineLeft, textColor);
            infoText.enableAutoSizing = true; infoText.fontSizeMin = 14; infoText.fontSizeMax = 26;   // Le texte s'adapte à la place disponible
            infoText.lineSpacing = 14f;                                                              // Lignes plus aérées : la pastille de statut ne colle plus à l'habitat
            BuildFiche(content);
            quizText = MakeText("Quiz", content, 0f, contentBottom, 1f, statusBottom, 18, TextAlignmentOptions.Left, textColor);
            messageText = MakeText("Message", content, 0f, contentBottom, 1f, statusBottom, 30, TextAlignmentOptions.Center, Color.white);
            messageText.enableAutoSizing = true; messageText.fontSizeMin = 16; messageText.fontSizeMax = 32;
            messageText.text = "";

            BuildRadar(content);

            // Reflet de verre par-dessus l'écran (très léger) : l'écran ressemble à une vraie dalle
            var sheen = NewRect("Glass", transform);
            sheen.anchorMin = Vector2.zero; sheen.anchorMax = Vector2.one;
            sheen.offsetMin = sheen.offsetMax = Vector2.zero;
            var sheenImg = sheen.gameObject.AddComponent<Image>();
            sheenImg.sprite = Sheen();
            sheenImg.color = Color.white;
            sheenImg.raycastTarget = false;
        }

        // Fiche structurée : nom + pastille de statut, nom scientifique, 3 stats, barre de taille légale, habitat
        void BuildFiche(Transform parent)
        {
            ficheGroup = NewRect("Fiche", parent);
            ficheGroup.anchorMin = new Vector2(0f, contentBottom);
            ficheGroup.anchorMax = new Vector2(1f, statusBottom);
            ficheGroup.offsetMin = ficheGroup.offsetMax = Vector2.zero;

            Color tile = Color.Lerp(backgroundColor, Color.white, 0.13f);   // Petites cartes plus claires que la carte de fond
            Color grey = new Color(0.62f, 0.72f, 0.80f);

            // Ligne du haut : nom (grand) à gauche, pastille de statut à droite
            nameText = MakeText("Fiche_Name", ficheGroup, 0.02f, 0.62f, 0.68f, 0.97f, 34, TextAlignmentOptions.MidlineLeft, Color.white);
            nameText.enableAutoSizing = true; nameText.fontSizeMin = 18; nameText.fontSizeMax = 34;
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            sciText = MakeText("Fiche_Sci", ficheGroup, 0.02f, 0.47f, 0.68f, 0.64f, 17, TextAlignmentOptions.MidlineLeft, grey);
            sciText.fontStyle = FontStyles.Italic;

            statusPill = MakeImage("Fiche_Pill", ficheGroup, 0.70f, 0.68f, 0.97f, 0.95f, accentColor, true);
            statusLabel = MakeText("Fiche_Status", ficheGroup, 0.70f, 0.68f, 0.97f, 0.95f, 18, TextAlignmentOptions.Center, Color.black);
            statusLabel.enableAutoSizing = true; statusLabel.fontSizeMin = 11; statusLabel.fontSizeMax = 19;

            // Trois stats : taille, poids, stade
            statSize = MakeStat(ficheGroup, "Taille", 0.02f, 0.23f, tile, grey);
            statWeight = MakeStat(ficheGroup, "Poids", 0.25f, 0.46f, tile, grey);
            statStage = MakeStat(ficheGroup, "Stade", 0.48f, 0.68f, tile, grey);

            // Barre de taille : la marque blanche = taille minimale de pêche
            sizeNote = MakeText("Fiche_SizeNote", ficheGroup, 0.70f, 0.50f, 0.97f, 0.65f, 15, TextAlignmentOptions.MidlineLeft, grey);
            sizeNote.enableAutoSizing = true; sizeNote.fontSizeMin = 10; sizeNote.fontSizeMax = 15;
            var track = MakeImage("Fiche_BarTrack", ficheGroup, 0.71f, 0.42f, 0.96f, 0.49f, new Color(1f, 1f, 1f, 0.14f), true);
            barFill = MakeImage("Fiche_BarFill", track.transform, 0f, 0f, 1f, 1f, accentColor, false);
            var mk = MakeImage("Fiche_BarMarker", track.transform, 0.5f, -0.35f, 0.5f, 1.35f, Color.white, false);
            barMarker = mk.rectTransform;
            barMarker.offsetMin = new Vector2(-1.5f, barMarker.offsetMin.y);
            barMarker.offsetMax = new Vector2(1.5f, barMarker.offsetMax.y);
            reasonText = MakeText("Fiche_Reason", ficheGroup, 0.70f, 0.17f, 0.97f, 0.40f, 14, TextAlignmentOptions.TopLeft, new Color(1f, 0.8f, 0.35f));
            reasonText.enableAutoSizing = true; reasonText.fontSizeMin = 9; reasonText.fontSizeMax = 14;

            // Habitat en bas
            habitatText = MakeText("Fiche_Habitat", ficheGroup, 0.02f, 0.02f, 0.97f, 0.15f, 16, TextAlignmentOptions.MidlineLeft, grey);
            habitatText.enableAutoSizing = true; habitatText.fontSizeMin = 10; habitatText.fontSizeMax = 16;
            ficheGroup.gameObject.SetActive(false);
        }

        // Petite carte de stat : valeur en gras + titre gris dessous
        TMP_Text MakeStat(Transform parent, string title, float x0, float x1, Color tile, Color grey)
        {
            MakeImage("Stat_" + title, parent, x0, 0.17f, x1, 0.46f, tile, true);
            var value = MakeText("Stat_" + title + "_Value", parent, x0, 0.29f, x1, 0.46f, 22, TextAlignmentOptions.Center, Color.white);
            value.enableAutoSizing = true; value.fontSizeMin = 11; value.fontSizeMax = 22;
            var label = MakeText("Stat_" + title + "_Label", parent, x0, 0.17f, x1, 0.30f, 12, TextAlignmentOptions.Center, grey);
            label.text = title.ToUpper();
            return value;
        }

        // Accueil : jauge circulaire (prises / objectif) + deux tuiles (poissons, crabes et tortues)
        void BuildHome(Transform parent)
        {
            homeGroup = NewRect("Home", parent);
            homeGroup.anchorMin = new Vector2(0f, contentBottom);
            homeGroup.anchorMax = new Vector2(1f, statusBottom);
            homeGroup.offsetMin = homeGroup.offsetMax = Vector2.zero;

            Color card = Color.Lerp(backgroundColor, Color.white, 0.09f);   // Carte un peu plus claire que le fond

            // Carte de la jauge (à gauche)
            MakeImage("Gauge_Card", homeGroup, 0.02f, 0.04f, 0.40f, 0.96f, card, true);

            var track = NewRect("Gauge_Track", homeGroup);
            track.anchorMin = track.anchorMax = new Vector2(0.21f, 0.58f);
            track.sizeDelta = new Vector2(112f, 112f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = ThickRing(); trackImg.color = new Color(1f, 1f, 1f, 0.12f); trackImg.raycastTarget = false;

            var fill = NewRect("Gauge_Fill", homeGroup);
            fill.anchorMin = fill.anchorMax = new Vector2(0.21f, 0.58f);
            fill.sizeDelta = new Vector2(112f, 112f);
            gaugeFill = fill.gameObject.AddComponent<Image>();
            gaugeFill.sprite = ThickRing();
            gaugeFill.color = accentColor;
            gaugeFill.type = Image.Type.Filled;
            gaugeFill.fillMethod = Image.FillMethod.Radial360;
            gaugeFill.fillOrigin = (int)Image.Origin360.Top;       // Part du haut, sens horaire
            gaugeFill.fillClockwise = true;
            gaugeFill.raycastTarget = false;

            caughtValue = MakeText("Gauge_Value", homeGroup, 0.06f, 0.36f, 0.36f, 0.80f, 40, TextAlignmentOptions.Center, accentColor);
            var gl = MakeText("Gauge_Label", homeGroup, 0.02f, 0.05f, 0.40f, 0.22f, 15, TextAlignmentOptions.Center, new Color(0.65f, 0.78f, 0.9f));
            gl.text = "<b>PÊCHÉS / OBJECTIF</b>";
            gl.enableAutoSizing = true; gl.fontSizeMin = 10; gl.fontSizeMax = 15;

            // Deux tuiles à droite : titre à gauche, grande valeur à droite
            fishValue = MakeRowTile(homeGroup, "Tile_Fish", 0.52f, 0.96f, "POISSONS", card);
            otherValue = MakeRowTile(homeGroup, "Tile_Other", 0.04f, 0.48f, "CRABES / TORTUES", card);
        }

        // Une tuile large : petit titre à gauche, grande valeur à droite
        TMP_Text MakeRowTile(Transform parent, string n, float yMin, float yMax, string label, Color card)
        {
            MakeImage(n, parent, 0.43f, yMin, 0.98f, yMax, card, true);
            var title = MakeText(n + "_Label", parent, 0.44f, yMin, 0.72f, yMax, 18, TextAlignmentOptions.MidlineLeft, new Color(0.65f, 0.78f, 0.9f));
            title.text = "<b>" + label + "</b>";
            title.enableAutoSizing = true; title.fontSizeMin = 11; title.fontSizeMax = 18;
            return MakeText(n + "_Value", parent, 0.70f, yMin, 0.97f, yMax, 46, TextAlignmentOptions.MidlineRight, textColor);
        }

        // Radar : disque à gauche (avec anneaux), légende à droite
        void BuildRadar(Transform parent)
        {
            radarGroup = NewRect("Radar", parent);
            radarGroup.anchorMin = new Vector2(0f, contentBottom);
            radarGroup.anchorMax = new Vector2(1f, statusBottom);
            radarGroup.offsetMin = radarGroup.offsetMax = Vector2.zero;

            // Carte de fond du radar
            MakeImage("Radar_Card", radarGroup, 0.02f, 0.04f, 0.98f, 0.96f, Color.Lerp(backgroundColor, Color.white, 0.07f), true);

            // Disque du radar
            radarDisc = NewRect("Radar_Disc", radarGroup);
            radarDisc.anchorMin = radarDisc.anchorMax = new Vector2(0.28f, 0.5f);
            radarDisc.sizeDelta = new Vector2(radarDiscSize, radarDiscSize);
            var discImg = radarDisc.gameObject.AddComponent<Image>();
            discImg.sprite = Circle();
            discImg.color = new Color(0.05f, 0.25f, 0.2f, 1f);
            discImg.raycastTarget = false;

            // Anneaux de distance (1/3 et 2/3 de la portée) et contour
            AddRing(radarDisc, 1f, new Color(0.3f, 0.9f, 0.7f, 0.9f));
            AddRing(radarDisc, 0.66f, new Color(0.3f, 0.9f, 0.7f, 0.35f));
            AddRing(radarDisc, 0.33f, new Color(0.3f, 0.9f, 0.7f, 0.35f));

            // Repère "devant toi" (le haut du radar)
            var front = MakeText("Radar_Front", radarDisc, 0.3f, 0.86f, 0.7f, 1f, 16, TextAlignmentOptions.Center, Color.cyan);
            front.text = "▲";

            // Point central = le joueur (cyan)
            var me = NewRect("Radar_Me", radarDisc);
            me.anchorMin = me.anchorMax = new Vector2(0.5f, 0.5f);
            me.sizeDelta = new Vector2(dotPx + 3f, dotPx + 3f);
            var meImg = me.gameObject.AddComponent<Image>();
            meImg.sprite = Circle();
            meImg.color = Color.cyan;
            meImg.raycastTarget = false;

            // Légende
            var legend = MakeText("Radar_Legend", radarGroup, 0.52f, 0f, 1f, 1f, 20, TextAlignmentOptions.MidlineLeft, textColor);
            legend.text = "<b>RADAR</b> <size=70%>" + radarRange.ToString("0") + " m</size>\n"
                        + "<color=#33ff66>●</color> Pêchable\n"
                        + "<color=#ffaa22>●</color> Juvénile\n"
                        + "<color=#ff4444>●</color> Protégé\n"
                        + "<color=#99b3cc>●</color> Autre";
        }

        // Anneau fin dessiné dans le disque (scale = part du diamètre)
        void AddRing(RectTransform disc, float scale, Color color)
        {
            var r = NewRect("Ring", disc);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(radarDiscSize * scale, radarDiscSize * scale);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = Ring();
            img.color = color;
            img.raycastTarget = false;
        }

        static RectTransform NewRect(string n, Transform parent)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        // ---------- Formes créées par le code ----------

        // Rectangle à coins arrondis (étirable sans déformer les coins)
        static Sprite Rounded()
        {
            if (roundedSprite != null) return roundedSprite;
            const int n = 64; const float r = 18f;
            var tex = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                }
            tex.Apply();
            roundedSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return roundedSprite;
        }

        // Disque plein
        static Sprite Circle()
        {
            if (circleSprite != null) return circleSprite;
            const int n = 128;
            var tex = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n * 0.5f - d + 0.5f)));
                }
            tex.Apply();
            circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return circleSprite;
        }

        // Anneau fin
        static Sprite Ring()
        {
            if (ringSprite != null) return ringSprite;
            const int n = 128; const float thick = 2.5f;
            var tex = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    float edge = Mathf.Clamp01(n * 0.5f - d + 0.5f) * Mathf.Clamp01(d - (n * 0.5f - thick) + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge));
                }
            tex.Apply();
            ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return ringSprite;
        }

        // Anneau épais (jauge circulaire)
        static Sprite ThickRing()
        {
            if (thickRingSprite != null) return thickRingSprite;
            const int n = 128; const float thick = 13f;
            var tex = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    float edge = Mathf.Clamp01(n * 0.5f - d + 0.5f) * Mathf.Clamp01(d - (n * 0.5f - thick) + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge));
                }
            tex.Apply();
            thickRingSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return thickRingSprite;
        }

        // Reflet de verre : bande diagonale très légère
        static Sprite Sheen()
        {
            if (sheenSprite != null) return sheenSprite;
            const int n = 64;
            var tex = NewTex(n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float t = (x + (n - y)) / (2f * n);                       // 0 en haut à gauche, 1 en bas à droite
                    float band = Mathf.Clamp01(1f - Mathf.Abs(t - 0.28f) * 4f);   // Bande diagonale
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, band * 0.07f));
                }
            tex.Apply();
            sheenSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return sheenSprite;
        }

        static Texture2D NewTex(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        // Image de couleur unie qui remplit une zone (rounded = coins arrondis)
        Image MakeImage(string objName, Transform parent, float xMin, float yMin, float xMax, float yMax, Color color, bool rounded)
        {
            var rt = NewRect(objName, parent);
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            if (rounded) { img.sprite = Rounded(); img.type = Image.Type.Sliced; }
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
            rt.offsetMin = new Vector2(12f, 0f);      // Marges gauche/droite seulement
            rt.offsetMax = new Vector2(-12f, 0f);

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

        // Montre la fiche structurée ou le texte libre (jamais les deux), seulement sur l'écran Fiche sans message
        void UpdateFicheVisibility()
        {
            bool show = messageUntil <= 0f && screen == TabletScreen.Fiche;
            infoText.gameObject.SetActive(show && !structured);
            ficheGroup.gameObject.SetActive(show && structured);
        }

        // Affiche seulement le contenu de l'écran actif (un message temporaire passe par-dessus)
        void ApplyScreen()
        {
            bool hasMessage = messageUntil > 0f;
            messageText.gameObject.SetActive(hasMessage);
            homeGroup.gameObject.SetActive(!hasMessage && screen == TabletScreen.Home);
            UpdateFicheVisibility();   // Fiche structurée ou texte libre selon le cas
            quizText.gameObject.SetActive(!hasMessage && screen == TabletScreen.Quiz);
            radarGroup.gameObject.SetActive(!hasMessage && screen == TabletScreen.Radar);
            if (radarGroup.gameObject.activeSelf) radarTimer = radarRefresh;   // Radar mis à jour tout de suite

            // Astuce de la barre du bas selon l'écran
            hintText.text = hasMessage ? ""
                          : screen == TabletScreen.Home ? "Bouton A : scanner / harpon"
                          : screen == TabletScreen.Radar ? "Visez un animal avec le scanner"
                          : screen == TabletScreen.Fiche ? "Gâchette : scanner  ·  A : harpon"
                          : "";
            contentFade.alpha = 0f;   // Le nouvel écran apparaît en fondu (voir Update)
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
            structured = false;
            UpdateFicheVisibility();
        }

        // Remplit la fiche structurée. kind : 0 = pêchable (vert), 1 = protégée (rouge), 2 = non pêchable (orange)
        void SetFiche(string name, string sci, string size, string weight, string stage, string habitat,
                      int kind, string reason, float sizeCm, float minCm)
        {
            nameText.text = "<b>" + name + "</b>";
            sciText.text = sci;
            statSize.text = "<b>" + size + "</b>";
            statWeight.text = "<b>" + weight + "</b>";
            statStage.text = "<b>" + stage + "</b>";
            habitatText.text = habitat;

            // Pastille de statut
            Color c = kind == 0 ? new Color(0.45f, 1f, 0.55f) : kind == 1 ? new Color(1f, 0.4f, 0.35f) : new Color(1f, 0.8f, 0.35f);
            statusPill.color = c;
            statusLabel.color = new Color(0.03f, 0.08f, 0.12f);
            statusLabel.text = kind == 0 ? "<b>PÊCHABLE</b>" : kind == 1 ? "<b>PROTÉGÉE</b>" : "<b>NON PÊCHABLE</b>";

            // Barre : la taille de l'animal par rapport à 2 x la taille minimale (marque blanche = minimum)
            bool hasBar = minCm > 0f && sizeCm > 0f;
            barFill.transform.parent.gameObject.SetActive(hasBar);
            sizeNote.gameObject.SetActive(hasBar);
            if (hasBar)
            {
                float ratio = Mathf.Clamp01(sizeCm / (minCm * 2f));
                barFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                barFill.color = sizeCm >= minCm ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.8f, 0.35f);
                sizeNote.text = "Min. de pêche : " + minCm.ToString("0") + " cm";
            }
            reasonText.text = kind == 2 ? reason : (kind == 1 ? "Espèce interdite à la pêche" : "");

            structured = true;
            UpdateFicheVisibility();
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
            int kind = s.protege ? 1 : id.IsCatchable ? 0 : 2;
            SetFiche(s.nomCommun, s.nomScientifique, id.tailleCm.ToString("0") + " cm", id.poidsKg.ToString("0.00") + " kg", stage,
                     s.habitat, kind, id.RefusalReason, id.tailleCm, s.tailleMinPecheCm);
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
                string poids = animal.poidsKg >= 1f ? animal.poidsKg.ToString("0.0") : animal.poidsKg.ToString("0.00");
                int kind = s.protege ? 1 : IsCatchableAnimal(d) ? 0 : 2;
                SetFiche(s.nomCommun, s.nomScientifique, animal.tailleCm.ToString("0") + " cm", poids + " kg", "Adulte",
                         s.habitat, kind, reason, animal.tailleCm, s.tailleMinPecheCm);
                SetScreen(TabletScreen.Fiche);
                return;
            }

            // Fiche simple (animal sans fiche espèce)
            string status = d.protege ? "<mark=#FF665933><color=#FF6659><b> PROTÉGÉE </b></color></mark>"
                          : IsCatchableAnimal(d) ? "<mark=#73FF8C33><color=#73FF8C><b> PÊCHABLE </b></color></mark>"
                          : "<color=#FFCC59>Non pêchable</color>";
            ShowInfo("<size=150%><b>" + d.nom + "</b></size>\nTaille : " + d.taille.ToString("0") + " cm\n" + status);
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
            caughtValue.text = "<b>" + caught + "</b><size=50%><color=#9FB8CC>/" + catchGoal + "</color></size>";
            gaugeFill.fillAmount = catchGoal > 0 ? Mathf.Clamp01(caught / (float)catchGoal) : 0f;   // Jauge = prises / objectif
            fishValue.text = "<b>" + fish + "</b>";
            otherValue.text = "<b>" + others + "</b>";
        }

        // ---------- Radar ----------

        // Replace les points selon la position des animaux autour du joueur (poissons, crabes, tortues)
        void RefreshRadar()
        {
            if (cam == null) return;
            var animals = FindObjectsByType<SpeciesData>(FindObjectsSortMode.None);
            Quaternion yaw = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);   // Le haut du radar = devant toi
            float radius = radarDiscSize * 0.5f - dotPx;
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
                r.sizeDelta = new Vector2(dotPx, dotPx);
                var img = r.gameObject.AddComponent<Image>();
                img.sprite = Circle();   // Point rond
                img.raycastTarget = false;
                dots.Add(img);
            }
            dots[i].gameObject.SetActive(true);
            return dots[i];
        }

        void Update()
        {
            // Fondu : l'écran apparaît en douceur (plus agréable en VR qu'un changement brutal)
            if (contentFade != null && contentFade.alpha < 1f) contentFade.alpha = Mathf.MoveTowards(contentFade.alpha, 1f, Time.deltaTime * fadeSpeed);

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