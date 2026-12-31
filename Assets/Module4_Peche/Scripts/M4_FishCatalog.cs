using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace OceanExplorer.Module4
{
    // Une espèce du carnet
    [System.Serializable]
    public class M4_CatalogEntry
    {
        public string speciesName;              // identique au Species Name du poisson (M4_FishSpecies)
        public string latinName;
        public string habitat;
        [TextArea(3, 5)] public string info;
        public string bait;
        public Texture2D picture;               // Fiche_Dorade.png (en couleur)
        public Texture2D pictureGrey;           // Fiche_Dorade_Gris.png (page pas encore pêchée)

        [HideInInspector] public bool caught;
    }

    // Une face de page (un petit canvas posé sur le papier du livre)
    [System.Serializable]
    public class M4_PageFace
    {
        public Canvas canvas;
        public Image paper;
        public RawImage picture;
        public TMP_Text title, subtitle, body, footer, stamp, hint;
    }

    // Carnet du pêcheur : un vrai livre ouvert sur un pupitre.
    // Clic sur la page de droite = page suivante, page de gauche = page précédente.
    // Les pages d'une espèce sont grises tant qu'elle n'est pas pêchée, puis en couleur avec un tampon « PÊCHÉ ».
    public class M4_FishCatalog : MonoBehaviour
    {
        public static M4_FishCatalog Instance { get; private set; }

        public M4_CatalogEntry[] entries =
        {
            new M4_CatalogEntry { speciesName = "Dorade", latinName = "Sparus aurata", habitat = "fonds sableux et herbiers",
                info = "On la reconnaît à la bande dorée entre ses yeux. Ses dents puissantes broient les crabes et les coquillages.", bait = "crabe" },
            new M4_CatalogEntry { speciesName = "Loup", latinName = "Dicentrarchus labrax", habitat = "côtes, ports et estuaires",
                info = "Aussi appelé bar. C'est un chasseur rapide, surtout actif à l'aube et au crépuscule.", bait = "crevette" },
            new M4_CatalogEntry { speciesName = "Sar", latinName = "Diplodus sargus", habitat = "rochers peu profonds",
                info = "Son corps argenté porte des bandes noires. Il casse les coquillages avec ses dents solides.", bait = "coquillage" },
            new M4_CatalogEntry { speciesName = "Mérou", latinName = "Epinephelus marginatus", habitat = "grottes et failles rocheuses",
                info = "Il vit caché dans les rochers et peut dépasser cinquante ans. Il est protégé dans plusieurs zones de Méditerranée.", bait = "seiche" },
        };

        [Header("Couleurs du papier et de l'encre")]
        public Color paperColor = new Color(0.98f, 0.94f, 0.83f);
        public Color lockedPaper = new Color(0.70f, 0.70f, 0.70f);
        public Color ink = new Color(0.28f, 0.17f, 0.09f);
        public Color lockedInk = new Color(0.38f, 0.38f, 0.38f);
        public Color stampColor = new Color(0.78f, 0.12f, 0.10f, 0.9f);

        [Header("Tourner les pages")]
        public float flipTime = 0.7f;
        public AudioSource pageSound;            // Page_Tourne.wav

        [Header("Voix d'Ali (optionnel)")]
        public M4_GuideNPC guide;
        public AudioClip vFirstPage;             // 22_carnet_page
        public AudioClip vComplete;              // 23_carnet_complet

        // Références créées par « Construire le livre »
        [HideInInspector] public M4_PageFace leftFace, rightFace, flipFront, flipBack;
        [HideInInspector] public Transform flipPivot;
        [HideInInspector] public XRSimpleInteractable zoneLeft, zoneRight;

        int spread;          // double page affichée (0 = sommaire, 1..4 = espèces)
        bool flipping;
        int caughtCount;
        readonly List<int> pending = new List<int>();   // espèces remontées, page pas encore coloriée

        int LastSpread => entries.Length;

        void Awake()
        {
            Instance = this;

            // Si les pages n'ont pas été construites dans l'éditeur, on les construit au lancement
            if (leftFace == null || leftFace.canvas == null || zoneRight == null)
            {
                Debug.Log("[Carnet] Pages absentes : construction automatique du livre.");
                Build();
            }
        }

        void OnEnable()
        {
            if (zoneRight != null) zoneRight.selectEntered.AddListener(OnRightPage);
            if (zoneLeft != null) zoneLeft.selectEntered.AddListener(OnLeftPage);
        }

        void OnDisable()
        {
            if (zoneRight != null) zoneRight.selectEntered.RemoveListener(OnRightPage);
            if (zoneLeft != null) zoneLeft.selectEntered.RemoveListener(OnLeftPage);
        }

        void Start()
        {
            if (flipPivot != null) flipPivot.gameObject.SetActive(false);
            ShowSpread(0);
        }

        void OnRightPage(SelectEnterEventArgs args) { NextPage(); }
        void OnLeftPage(SelectEnterEventArgs args) { PreviousPage(); }

        public void NextPage()
        {
            if (!flipping && spread < LastSpread) StartCoroutine(Flip(spread + 1, false));
        }

        public void PreviousPage()
        {
            if (!flipping && spread > 0) StartCoroutine(Flip(spread - 1, false));
        }

        // ---------- Quand un poisson est remonté (appelé par la canne) ----------

        public void Register(string species)
        {
            int i = Find(species);
            Debug.Log("[Carnet] Poisson remonté : " + species + (i < 0 ? " (espèce inconnue du carnet !)" : ""));
            if (i < 0 || entries[i].caught || pending.Contains(i)) return;

            // La page se colorera quand Ali montrera le carnet : une fois le poisson rangé ou relâché
            pending.Add(i);
            int total = caughtCount + pending.Count;
            if (total == entries.Length)
                NewPage("Ton carnet est complet ! Tu connais maintenant les quatre poissons du port, et l'appât que chacun préfère.", vComplete);
            else if (total == 1)
                NewPage("Regarde ton carnet sur le pupitre : la page de ce poisson s'est colorée. Trouve les autres espèces !", vFirstPage);
            else
                NewPage(null, null);             // la page brille, sans phrase
        }

        // Appelé par Ali au moment où il parle du carnet : la page se colore sous les yeux du joueur
        public void Reveal()
        {
            if (pending.Count > 0) StartCoroutine(RevealPages());
        }

        IEnumerator RevealPages()
        {
            while (flipping) yield return null;     // le joueur est en train de tourner une page
            if (pending.Count == 0) yield break;

            int page = pending[pending.Count - 1] + 1;
            foreach (int i in pending)
            {
                entries[i].caught = true;
                caughtCount++;
            }
            pending.Clear();

            // Le livre s'ouvre tout seul à la page de l'espèce, puis le tampon tombe
            if (spread != page) StartCoroutine(Flip(page, true));
            else { ShowSpread(spread); StartCoroutine(StampPop(leftFace)); }
        }

        // Un poisson vient d'être gardé : la page affichée se met à jour
        public void Refresh()
        {
            if (!flipping) ShowSpread(spread);
        }

        // Nombre de poissons gardés de cette espèce (le compteur est dans M4_FishBucket)
        static int Kept(string species)
        {
            return M4_FishBucket.Instance != null ? M4_FishBucket.Instance.Count(species) : 0;
        }

        int Find(string species)
        {
            string key = Normalize(species);
            for (int i = 0; i < entries.Length; i++)
                if (Normalize(entries[i].speciesName) == key) return i;
            return -1;
        }

        // « Mérou » = « merou » : on ignore les accents et les majuscules
        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder();
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        void NewPage(string message, AudioClip voice)
        {
            if (guide != null) guide.NewBookPage(message, voice);
            else
            {
                Reveal();
                if (message != null && M4_PecheManager.Instance != null) M4_PecheManager.Instance.ShowMessage(message);
            }
        }

        // ---------- Animation : la page tourne autour du dos du livre ----------

        IEnumerator Flip(int target, bool stampAfter)
        {
            flipping = true;
            bool forward = target > spread;
            if (pageSound != null) pageSound.Play();

            if (forward)
            {
                Fill(flipFront, spread, false);   // recto = page de droite actuelle
                Fill(flipBack, target, true);     // verso = nouvelle page de gauche
                Fill(rightFace, target, false);   // dessous : nouvelle page de droite
            }
            else
            {
                Fill(flipFront, target, false);   // recto = page de droite qui revient
                Fill(flipBack, spread, true);     // verso = page de gauche actuelle
                Fill(leftFace, target, true);     // dessous : nouvelle page de gauche
            }

            flipPivot.gameObject.SetActive(true);
            float from = forward ? 0f : 180f, to = forward ? 180f : 0f;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / flipTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                float a = Mathf.Lerp(from, to, k);
                flipPivot.localRotation = Quaternion.Euler(0f, a, 0f);

                // la face visible passe devant l'autre à mi-course
                bool backVisible = a > 90f;
                flipFront.canvas.sortingOrder = backVisible ? 1 : 2;
                flipBack.canvas.sortingOrder = backVisible ? 2 : 1;
                yield return null;
            }

            flipPivot.gameObject.SetActive(false);
            ShowSpread(target);
            flipping = false;

            if (stampAfter) StartCoroutine(StampPop(leftFace));
        }

        // Le tampon « PÊCHÉ » tombe sur la page
        IEnumerator StampPop(M4_PageFace face)
        {
            if (face == null || face.stamp == null || !face.stamp.gameObject.activeSelf) yield break;
            Transform s = face.stamp.transform;
            Vector3 end = Vector3.one;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.35f;
                s.localScale = Vector3.Lerp(end * 2.5f, end, Mathf.SmoothStep(0f, 1f, t));
                Color c = stampColor; c.a *= Mathf.Clamp01(t * 1.5f);
                face.stamp.color = c;
                yield return null;
            }
            s.localScale = end;
            face.stamp.color = stampColor;
            M4_SoundManager.Play(M4_Sound.Catch);
        }

        // ---------- Contenu des pages ----------

        void ShowSpread(int s)
        {
            spread = s;
            Fill(leftFace, s, true);
            Fill(rightFace, s, false);
        }

        void Fill(M4_PageFace f, int s, bool left)
        {
            if (f == null) return;
            f.stamp.gameObject.SetActive(false);
            f.picture.gameObject.SetActive(false);
            f.hint.text = "";

            if (s == 0 && left)                    // page de garde
            {
                Look(f, true);
                Layout(f, false);
                f.title.text = "Carnet du pêcheur";
                f.subtitle.text = "Les poissons du port";
                f.body.text = "Chaque espèce que tu remontes colore sa page.\n\nTouche la page de droite pour tourner, la page de gauche pour revenir.";
                f.footer.text = "";
            }
            else if (s == 0)                       // sommaire
            {
                Look(f, true);
                Layout(f, false);
                f.title.text = "Sommaire";
                f.subtitle.text = caughtCount + " / " + entries.Length + " espèces trouvées";
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < entries.Length; i++)
                    sb.Append(entries[i].speciesName).Append("  -  ").Append(entries[i].caught ? "pêché" : "à trouver").Append("\n\n");
                f.body.text = sb.ToString();
                f.footer.text = "1";
                if (caughtCount == entries.Length) ShowStamp(f, "COMPLET");
                f.hint.text = "Tourner la page  >";
            }
            else
            {
                M4_CatalogEntry e = entries[s - 1];
                Look(f, e.caught);
                if (left)                          // portrait du poisson
                {
                    Layout(f, true);
                    f.picture.gameObject.SetActive(true);
                    f.picture.texture = e.caught || e.pictureGrey == null ? e.picture : e.pictureGrey;
                    f.picture.color = e.caught || e.pictureGrey != null ? Color.white : new Color(0.4f, 0.4f, 0.4f);
                    f.title.text = e.speciesName;
                    f.subtitle.text = e.latinName;
                    f.body.text = e.caught ? "Pêché !\nGardés : " + Kept(e.speciesName) : "Pas encore pêché...";
                    f.footer.text = (s * 2).ToString();
                    if (e.caught) ShowStamp(f, "PÊCHÉ");
                    f.hint.text = "<  Retour";
                }
                else                               // fiche d'informations
                {
                    Layout(f, false);
                    f.title.text = "Fiche";
                    f.subtitle.text = "Habitat : " + e.habitat;
                    f.body.text = e.info + "\n\n<b>Appât préféré :</b> " + e.bait;
                    f.footer.text = (s * 2 + 1).ToString();
                    if (s < LastSpread) f.hint.text = "Tourner la page  >";
                }
            }
        }

        void ShowStamp(M4_PageFace f, string word)
        {
            f.stamp.gameObject.SetActive(true);
            f.stamp.text = word;
            f.stamp.color = stampColor;
            f.stamp.transform.localScale = Vector3.one;
        }

        // Page grise (pas encore pêchée) ou page en couleur
        void Look(M4_PageFace f, bool colored)
        {
            f.paper.color = colored ? paperColor : lockedPaper;
            Color c = colored ? ink : lockedInk;
            f.title.color = c; f.subtitle.color = c; f.body.color = c; f.footer.color = c;
            f.hint.color = new Color(c.r, c.g, c.b, 0.6f);
        }

        // Avec image : image en haut, texte en dessous. Sans image : texte depuis le haut.
        static void Layout(M4_PageFace f, bool withPicture)
        {
            Place(f.title.rectTransform, new Vector2(0, withPicture ? 20 : 300), new Vector2(520, 80));
            Place(f.subtitle.rectTransform, new Vector2(0, withPicture ? -40 : 235), new Vector2(520, 50));
            Place(f.body.rectTransform, new Vector2(0, withPicture ? -150 : 0), new Vector2(500, withPicture ? 150 : 390));
        }

        static void Place(RectTransform r, Vector2 pos, Vector2 size)
        {
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        // ---------- Construction du livre dans l'éditeur (clic droit sur le composant) ----------

        // Position du papier sur le modèle Pupitre_Carnet.fbx (plateau incliné de 20°)
        static readonly Vector3 PagesPosition = new Vector3(0f, 1.0274f, -0.0173f);
        static readonly Vector3 PagesRotation = new Vector3(70f, 0f, 0f);
        const float PageX = 0.152f;               // centre d'une page par rapport au dos du livre

        [ContextMenu("Construire le livre")]
        void Build()
        {
            Transform old = transform.Find("Pages");
            if (old != null) DestroyImmediate(old.gameObject);

            GameObject pages = new GameObject("Pages");
            pages.transform.SetParent(transform, false);
            pages.transform.localPosition = PagesPosition;
            pages.transform.localRotation = Quaternion.Euler(PagesRotation);

            leftFace = BuildFace(pages.transform, "Page_Gauche", -PageX, 0f, 0f, 0);
            rightFace = BuildFace(pages.transform, "Page_Droite", PageX, 0f, 0f, 0);

            GameObject pivot = new GameObject("Page_Qui_Tourne");
            pivot.transform.SetParent(pages.transform, false);
            flipPivot = pivot.transform;
            flipFront = BuildFace(flipPivot, "Recto", PageX, -0.002f, 0f, 2);
            flipBack = BuildFace(flipPivot, "Verso", PageX, -0.0012f, 180f, 1);

            zoneLeft = BuildZone(pages.transform, "Zone_Page_Gauche", -PageX);
            zoneRight = BuildZone(pages.transform, "Zone_Page_Droite", PageX);

            ShowSpread(0);
            pivot.SetActive(false);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(this);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
#endif
        }

        static XRSimpleInteractable BuildZone(Transform parent, string name, float x)
        {
            GameObject z = new GameObject(name);
            z.transform.SetParent(parent, false);
            z.transform.localPosition = new Vector3(x, 0f, -0.01f);
            BoxCollider box = z.AddComponent<BoxCollider>();
            box.size = new Vector3(0.29f, 0.39f, 0.02f);
            return z.AddComponent<XRSimpleInteractable>();
        }

        M4_PageFace BuildFace(Transform parent, string name, float x, float z, float rotY, int order)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            g.transform.SetParent(parent, false);
            RectTransform root = g.GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(600, 800);          // 0,30 m x 0,40 m
            root.localScale = Vector3.one * 0.0005f;
            root.localPosition = new Vector3(x, 0f, z);
            root.localRotation = Quaternion.Euler(0f, rotY, 0f);

            M4_PageFace f = new M4_PageFace();
            f.canvas = g.GetComponent<Canvas>();
            f.canvas.renderMode = RenderMode.WorldSpace;
            f.canvas.sortingOrder = order;

            GameObject p = new GameObject("Papier", typeof(RectTransform), typeof(Image));
            p.transform.SetParent(root, false);
            f.paper = p.GetComponent<Image>();
            f.paper.rectTransform.sizeDelta = new Vector2(600, 800);
            f.paper.raycastTarget = false;

            GameObject pic = new GameObject("Image", typeof(RectTransform), typeof(RawImage));
            pic.transform.SetParent(root, false);
            f.picture = pic.GetComponent<RawImage>();
            f.picture.rectTransform.anchoredPosition = new Vector2(0, 200);
            f.picture.rectTransform.sizeDelta = new Vector2(520, 260);
            f.picture.raycastTarget = false;

            f.title = NewText(root, "Titre", 60, FontStyles.Bold, TextAlignmentOptions.Center);
            f.subtitle = NewText(root, "Sous_titre", 28, FontStyles.Italic, TextAlignmentOptions.Center);
            f.body = NewText(root, "Texte", 30, FontStyles.Normal, TextAlignmentOptions.Top);
            f.footer = NewText(root, "Numero", 24, FontStyles.Normal, TextAlignmentOptions.Center);
            Place(f.footer.rectTransform, new Vector2(0, -360), new Vector2(100, 40));
            f.hint = NewText(root, "Indication", 24, FontStyles.Italic, TextAlignmentOptions.Center);
            Place(f.hint.rectTransform, new Vector2(0, -320), new Vector2(500, 40));

            f.stamp = NewText(root, "Tampon", 70, FontStyles.Bold, TextAlignmentOptions.Center);
            Place(f.stamp.rectTransform, new Vector2(140, 110), new Vector2(340, 110));
            f.stamp.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);

            Layout(f, false);
            return f;
        }

        static TMP_Text NewText(RectTransform parent, string name, float size, FontStyles style, TextAlignmentOptions align)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            g.transform.SetParent(parent, false);
            TextMeshProUGUI t = g.GetComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }
    }
}