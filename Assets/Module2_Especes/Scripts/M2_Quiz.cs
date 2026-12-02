using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OceanExplorer.Module2
{
    // Quiz après une prise : panneau flottant fixe dans l'espace, placé plus haut que les manettes.
    // La tablette est cachée pendant le quiz.
    // Visée : UN seul point blanc sur le panneau, celui de la manette que le joueur utilise.
    // Le bouton qui contient le point s'éclaire. Gâchette = réponse.
    // À placer sur l'objet "Diver" (avec M2_FishGun).
    public class M2_Quiz : MonoBehaviour
    {
        public static M2_Quiz Instance { get; private set; }

        [Header("Réglages")]
        public float answerTime = 20f;        // Temps pour répondre (secondes)
        public float resultTime = 3f;         // Durée d'affichage du résultat (secondes)
        public float inputDelay = 0.4f;       // Délai avant d'accepter une réponse (évite un double appui)

        [Header("Panneau dans l'espace")]
        public float panelDistance = 1.1f;    // Distance devant les yeux (mètres)
        public float panelWidth = 0.7f;       // Largeur du panneau (mètres)
        public float panelRaise = 0.25f;      // Hauteur au-dessus des yeux (mètres) : évite que les manettes cachent le quiz

        [Header("Tablette")]
        [Tooltip("Objet 'Tablet_Holder' à cacher pendant le quiz. Auto-détecté si vide.")]
        public GameObject tabletHolder;       // L'objet caché pendant le quiz

        [Header("Visée")]
        [Tooltip("Tolérance autour des boutons (pixels du panneau). 0 = le point doit être sur le bouton.")]
        public float tolerance = 0f;
        [Tooltip("Mouvement minimal du point (pixels par image) pour changer de manette active.")]
        public float switchThreshold = 3f;

        enum State { Idle, Waiting, Asking, Result }
        State state = State.Idle;

        // Vrai tant qu'un quiz est affiché (lu par M2_ToolSwitcher pour bloquer scanner et harpon)
        public static bool Active => Instance != null && (Instance.state == State.Asking || Instance.state == State.Result);

        // Une question : texte, 3 réponses, index de la bonne
        class Question { public string text; public string[] answers = new string[3]; public int correct; }

        const float W = 640f, H = 420f;                  // Taille du panneau (pixels)
        static readonly Color btnColor = new Color(0.08f, 0.20f, 0.32f);        // Bouton normal
        static readonly Color btnHover = new Color(0.12f, 0.45f, 0.65f);        // Bouton visé
        static readonly Color btnGood = new Color(0.15f, 0.60f, 0.30f);         // Bonne réponse
        static readonly Color btnBad = new Color(0.70f, 0.20f, 0.20f);          // Mauvaise réponse

        Question current;                   // Question en cours
        M2_FishSpecies pending;             // Espèce pêchée (sujet de la question)
        M2_AnimalSpecies pendingAnimal;     // Crabe ou tortue pêché (sujet de la question), sinon null
        float stateUntil;                   // Fin de l'état en cours
        float askedAt;                      // Moment où la question est apparue
        int score, total;                   // Score du quiz
        int lastCaught;                     // Dernier nombre de prises connu (détection de secours)

        M2_FishGun fishGun;                 // Donne le contrôleur droit et sa gâchette
        Transform rightHand, leftHand;      // Les deux contrôleurs
        InputAction leftTrigger;            // Gâchette gauche

        // Manette active (celle qui a le point) et suivi de leur mouvement
        bool activeRight = true;
        Vector2 prevLocalR, prevLocalL;
        bool hasPrevR, hasPrevL;

        // Éléments du panneau
        Canvas canvas;
        RectTransform panel;
        TMP_Text titleText, questionText;
        readonly Image[] buttons = new Image[3];
        readonly TMP_Text[] buttonTexts = new TMP_Text[3];
        RectTransform cursor;               // Le point de visée (unique)

        void Awake()
        {
            Instance = this;

            // Gâchette gauche : bouton, avec l'axe en secours (le simulateur ne remplit pas toujours le bouton)
            leftTrigger = new InputAction("QuizLeftTrigger", InputActionType.Button);
            leftTrigger.AddBinding("<XRController>{LeftHand}/triggerPressed");
            leftTrigger.AddBinding("<XRController>{LeftHand}/trigger");

            BuildPanel();
            panel.gameObject.SetActive(false);
        }

        void OnEnable() { leftTrigger.Enable(); }

        void OnDisable()
        {
            leftTrigger.Disable();
            SetTabletVisible(true);         // On ne laisse jamais la tablette cachée
        }

        void Start()
        {
            if (M2_Tablet.Instance != null) lastCaught = M2_Tablet.Instance.Caught;
        }

        // Retrouve M2_FishGun, les contrôleurs et la tablette
        void ResolveRefs()
        {
            if (fishGun == null) fishGun = GetComponent<M2_FishGun>();
            if (rightHand == null && fishGun != null) rightHand = fishGun.aimSource;
            if (leftHand == null || tabletHolder == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (leftHand == null && t.name == "Left Controller") leftHand = t;
                    if (tabletHolder == null && t.name == "Tablet_Holder") tabletHolder = t.gameObject;
                }
            }
            // À défaut, on cache le parent de l'écran de la tablette
            if (tabletHolder == null && M2_Tablet.Instance != null && M2_Tablet.Instance.transform.parent != null)
                tabletHolder = M2_Tablet.Instance.transform.parent.gameObject;
        }

        // Affiche ou cache la tablette (modèle 3D + écran)
        void SetTabletVisible(bool visible)
        {
            if (tabletHolder != null) tabletHolder.SetActive(visible);
        }

        // Appelé par M2_FishGun à chaque prise (espèce null pour un crabe)
        public static void OnCatch(M2_FishSpecies species)
        {
            if (Instance != null) Instance.Queue(species);
        }

        // Appelé par M2_FishGun quand un crabe ou une tortue est pêché
        public static void OnCatch(M2_AnimalSpecies animal)
        {
            if (Instance != null) Instance.QueueAnimal(animal);
        }

        // TEST : clic droit sur le titre du composant (en Play) -> "Tester le quiz maintenant"
        [ContextMenu("Tester le quiz maintenant")]
        void TestNow()
        {
            state = State.Idle;
            Queue(null);
        }

        // Une prise vient d'avoir lieu : la question s'affiche tout de suite (à la prochaine image)
        void Queue(M2_FishSpecies species)
        {
            if (state == State.Asking || state == State.Result) return;   // Un quiz est déjà en cours
            pending = species;
            pendingAnimal = null;
            state = State.Waiting;
        }

        // Une prise de crabe ou de tortue : la question portera sur cet animal
        void QueueAnimal(M2_AnimalSpecies animal)
        {
            if (state == State.Asking || state == State.Result) return;   // Un quiz est déjà en cours
            pending = null;
            pendingAnimal = animal;
            state = State.Waiting;
        }

        void Update()
        {
            // Détection de secours : une prise est comptée sans que M2_FishGun ait prévenu le quiz
            var tablet = M2_Tablet.Instance;
            if (tablet != null)
            {
                if (tablet.Caught > lastCaught && state == State.Idle) Queue(null);
                lastCaught = tablet.Caught;
            }

            switch (state)
            {
                case State.Waiting:
                    StartQuestion();           // Pas d'attente : affichage immédiat
                    break;

                case State.Asking:
                    UpdateAsking();
                    break;

                case State.Result:
                    if (Time.time >= stateUntil)
                    {
                        panel.gameObject.SetActive(false);
                        SetTabletVisible(true);   // La tablette revient à la fin du quiz
                        state = State.Idle;
                    }
                    break;
            }
        }

        // ---------- Déroulement ----------

        // Affiche le panneau (fixe) devant et au-dessus du joueur avec une nouvelle question
        void StartQuestion()
        {
            ResolveRefs();
            current = pendingAnimal != null ? BuildAnimalQuestion(pendingAnimal) : BuildQuestion(pending);
            SetTabletVisible(false);           // La tablette se cache pendant le quiz

            // Place le panneau devant les yeux, plus haut que les manettes, tourné vers le joueur
            var cam = Camera.main != null ? Camera.main.transform : null;
            if (cam != null)
            {
                canvas.worldCamera = Camera.main;
                Vector3 fwd = cam.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                panel.position = cam.position + fwd * panelDistance + Vector3.up * panelRaise;
                panel.rotation = Quaternion.LookRotation(fwd, Vector3.up);   // Face lisible par le joueur
            }

            questionText.text = current.text;
            for (int i = 0; i < 3; i++)
            {
                buttonTexts[i].text = "<b>" + "ABC"[i] + "</b>   " + current.answers[i];
                buttons[i].color = btnColor;
            }
            cursor.gameObject.SetActive(false);
            hasPrevR = hasPrevL = false;
            activeRight = true;
            panel.gameObject.SetActive(true);
            state = State.Asking;
            askedAt = Time.time;
            stateUntil = Time.time + answerTime;
        }

        // Pendant la question : visée, clic avec la gâchette, compte à rebours
        void UpdateAsking()
        {
            // Position visée par chaque manette sur le panneau
            bool okR = Aim(rightHand, out Vector3 worldR, out Vector2 localR);
            bool okL = Aim(leftHand, out Vector3 worldL, out Vector2 localL);

            // Mouvement de chaque point depuis l'image précédente
            float moveR = (okR && hasPrevR) ? Vector2.Distance(localR, prevLocalR) : 0f;
            float moveL = (okL && hasPrevL) ? Vector2.Distance(localL, prevLocalL) : 0f;
            prevLocalR = localR; hasPrevR = okR;
            prevLocalL = localL; hasPrevL = okL;

            // Entrées
            bool rightPressed = RightTriggerPressed();
            bool leftPressed = leftTrigger.WasPressedThisFrame();
            bool mouseClick = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

            // Choix de la manette active : gâchette appuyée > manette qui bouge
            if (rightPressed) activeRight = true;
            else if (leftPressed) activeRight = false;
            else if (moveL > switchThreshold && moveL > moveR) activeRight = false;
            else if (moveR > switchThreshold && moveR > moveL) activeRight = true;

            // Un seul point : celui de la manette active
            bool ok = activeRight ? okR : okL;
            Vector3 world = activeRight ? worldR : worldL;
            Vector2 local = activeRight ? localR : localL;

            int hover = -1;
            bool visible = ok && Mathf.Abs(local.x) <= W * 0.5f + 60f && Mathf.Abs(local.y) <= H * 0.5f + 60f;
            cursor.gameObject.SetActive(visible);
            if (visible)
            {
                cursor.localPosition = new Vector3(local.x, local.y, 0f);
                hover = ButtonAt(world);
            }

            // Couleur des boutons : visé = éclairé
            for (int i = 0; i < 3; i++)
                buttons[i].color = (i == hover) ? btnHover : btnColor;

            // Réponse : gâchette ou clic de souris (simulateur) sur le bouton éclairé, après un court délai
            if (Time.time - askedAt >= inputDelay && (rightPressed || leftPressed || mouseClick) && hover >= 0)
            {
                Answer(hover);
                return;
            }

            // Compte à rebours
            float left = Mathf.Max(0f, stateUntil - Time.time);
            titleText.text = "<b>QUIZ</b>   <size=70%>" + Mathf.CeilToInt(left) + " s</size>";
            if (left <= 0f) Answer(-1);   // Temps écoulé
        }

        // Gâchette droite (action du harpon)
        bool RightTriggerPressed()
        {
            return fishGun != null && fishGun.triggerAction != null && fishGun.triggerAction.action != null
                   && fishGun.triggerAction.action.WasPressedThisFrame();
        }

        // Axe de la manette -> point sur le plan du panneau (monde + pixels du panneau). Faux si la manette ne vise pas le plan.
        bool Aim(Transform hand, out Vector3 world, out Vector2 local)
        {
            world = Vector3.zero; local = Vector2.zero;
            if (hand == null) return false;

            var ray = new Ray(hand.position, hand.forward);
            var plane = new Plane(panel.forward, panel.position);
            if (!plane.Raycast(ray, out float d) || d > 8f) return false;

            world = ray.GetPoint(d);
            Vector3 l = panel.InverseTransformPoint(world);
            local = new Vector2(l.x, l.y);
            return true;
        }

        // Bouton qui contient le point (ou le plus proche si une tolérance est réglée), -1 = aucun
        int ButtonAt(Vector3 world)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                var rt = buttons[i].rectTransform;
                Vector2 p = rt.InverseTransformPoint(world);
                Rect r = rt.rect;
                float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
                float dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);   // 0 = le point est dans le bouton
                if (dist <= tolerance && dist < bestDist) { bestDist = dist; best = i; }
            }
            return best;
        }

        // Vérifie la réponse (-1 = temps écoulé) et affiche le résultat
        void Answer(int choice)
        {
            total++;
            bool good = choice == current.correct;
            if (good) score++;

            cursor.gameObject.SetActive(false);

            // Bonne réponse en vert, mauvaise réponse choisie en rouge
            for (int i = 0; i < 3; i++)
                buttons[i].color = (i == current.correct) ? btnGood : (i == choice ? btnBad : btnColor);

            titleText.text = "<b>QUIZ</b>   <size=70%>Score : " + score + " / " + total + "</size>";
            questionText.text = good ? "<color=#73FF8C><b>Bonne réponse !</b></color>"
                              : choice < 0 ? "<color=#FFCC59><b>Temps écoulé</b></color>\nBonne réponse : " + "ABC"[current.correct]
                              : "<color=#FF6659><b>Raté</b></color>\nBonne réponse : " + "ABC"[current.correct];

            state = State.Result;
            stateUntil = Time.time + resultTime;
        }

        // ---------- Construction du panneau (par le code) ----------

        void BuildPanel()
        {
            var go = new GameObject("Quiz_Panel", typeof(RectTransform));
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            panel = (RectTransform)go.transform;
            panel.sizeDelta = new Vector2(W, H);
            panel.localScale = Vector3.one * (panelWidth / W);   // Largeur voulue en mètres

            // Cadre bleu puis fond sombre
            MakeImage("Border", panel, 0f, 0f, 1f, 1f, 0f, new Color(0.3f, 0.75f, 1f));
            MakeImage("Background", panel, 0f, 0f, 1f, 1f, 4f, new Color(0.03f, 0.08f, 0.14f));

            // Titre, question
            titleText = MakeText("Title", panel, 0.04f, 0.88f, 0.96f, 0.98f, 28, TextAlignmentOptions.MidlineLeft, new Color(0.5f, 0.85f, 1f));
            questionText = MakeText("Question", panel, 0.04f, 0.58f, 0.96f, 0.88f, 30, TextAlignmentOptions.MidlineLeft, Color.white);

            // 3 boutons de réponse
            float[] top = { 0.54f, 0.37f, 0.20f };
            for (int i = 0; i < 3; i++)
            {
                buttons[i] = MakeImage("Answer_" + "ABC"[i], panel, 0.04f, top[i] - 0.14f, 0.96f, top[i], 0f, btnColor);
                buttonTexts[i] = MakeText("Label", buttons[i].transform, 0.03f, 0f, 0.97f, 1f, 26, TextAlignmentOptions.MidlineLeft, Color.white);
            }

            // Point de visée (créé en dernier = affiché au-dessus de tout)
            cursor = MakeCursor("Cursor");
        }

        // Petit point blanc avec un contour sombre, centré sur le panneau
        RectTransform MakeCursor(string n)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(panel, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(26f, 26f);
            var outline = go.AddComponent<Image>();
            outline.color = new Color(0.02f, 0.05f, 0.1f, 0.9f);
            outline.raycastTarget = false;

            var dot = new GameObject("Dot", typeof(RectTransform));
            dot.transform.SetParent(go.transform, false);
            var drt = (RectTransform)dot.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(16f, 16f);
            var img = dot.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;

            go.SetActive(false);
            return rt;
        }

        // Image de couleur unie qui remplit une zone (inset = marge en pixels)
        Image MakeImage(string n, Transform parent, float xMin, float yMin, float xMax, float yMax, float inset, Color color)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // Texte TMP qui remplit une zone
        TMP_Text MakeText(string n, Transform parent, float xMin, float yMin, float xMax, float yMax,
                          float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        // ---------- Génération des questions ----------

        Question BuildQuestion(M2_FishSpecies sp)
        {
            if (sp != null)
            {
                // Essaie les 3 types de questions dans un ordre aléatoire
                var types = new List<int> { 0, 1, 2 }.OrderBy(_ => UnityEngine.Random.value).ToList();
                foreach (int t in types)
                {
                    Question q = null;
                    if (t == 0) q = TextQuestion(sp, "Quel est le régime alimentaire de " + sp.nomCommun + " ?", s => Convert.ToString(s.regime));
                    else if (t == 1) q = TextQuestion(sp, "Où vit " + sp.nomCommun + " ?", s => Convert.ToString(s.habitat));
                    else q = SizeQuestion(sp);
                    if (q != null) return q;
                }
            }
            return GenericQuestion();
        }

        // Question à réponses texte : les mauvaises réponses viennent des autres espèces présentes
        Question TextQuestion(M2_FishSpecies sp, string text, Func<M2_FishSpecies, string> getter)
        {
            string correct = getter(sp);
            if (string.IsNullOrWhiteSpace(correct)) return null;

            var others = FindObjectsByType<M2_FishIdentity>(FindObjectsSortMode.None)
                .Select(f => f.species).Where(s => s != null && s != sp)
                .Select(getter).Where(v => !string.IsNullOrWhiteSpace(v) && !v.Equals(correct, StringComparison.OrdinalIgnoreCase))
                .Distinct().OrderBy(_ => UnityEngine.Random.value).Take(2).ToList();
            if (others.Count < 2) return null;

            return MakeQuestion(text, correct, others[0], others[1]);
        }

        // Question sur la taille minimale de pêche (réponses numériques)
        Question SizeQuestion(M2_FishSpecies sp)
        {
            int min = Mathf.RoundToInt(sp.tailleMinPecheCm);
            if (min <= 0) return null;
            int low = Mathf.Max(1, Mathf.RoundToInt(min * 0.6f));
            int high = Mathf.RoundToInt(min * 1.5f) + 1;
            if (low == min) low = min - 1;
            if (low <= 0 || high == min) return null;
            return MakeQuestion("Quelle est la taille minimale de pêche de " + sp.nomCommun + " ?",
                                min + " cm", low + " cm", high + " cm");
        }

        // ---------- Questions sur les crabes et les tortues ----------

        // Mauvaises réponses de secours (si les autres animaux présents n'en fournissent pas assez)
        static readonly string[] otherRegimes = {
            "Herbivore strict (algues)", "Carnivore (poissons)", "Filtreur (plancton)", "Charognard (animaux morts)" };
        static readonly string[] otherHabitats = {
            "Eaux froides polaires", "Grands fonds sans lumière", "Eau douce des rivières", "Plages de sable en surface" };
        static readonly string[] otherDepths = { "100 - 500 m", "0 - 1 m", "2000 m et plus", "50 - 100 m" };

        Question BuildAnimalQuestion(M2_AnimalSpecies a)
        {
            if (a == null) return GenericQuestion();

            // Essaie les types de questions dans un ordre aléatoire
            var types = new List<int> { 0, 1, 2, 3, 4 }.OrderBy(_ => UnityEngine.Random.value).ToList();
            foreach (int t in types)
            {
                Question q = null;
                string nom = a.nomCommun;
                if (t == 0) q = AnimalTextQuestion(a, "Que mange " + nom + " ?", x => x.regime, otherRegimes);
                else if (t == 1) q = AnimalTextQuestion(a, "Où vit " + nom + " ?", x => x.habitat, otherHabitats);
                else if (t == 2) q = AnimalTextQuestion(a, "À quelle profondeur vit " + nom + " ?", x => x.profondeur, otherDepths);
                else if (t == 3) q = AnimalSizeQuestion(a);
                else q = AnimalProtectionQuestion(a);
                if (q != null) return q;
            }
            return GenericQuestion();
        }

        // Réponse texte : les mauvaises réponses viennent d'autres animaux présents, sinon d'une liste de secours
        Question AnimalTextQuestion(M2_AnimalSpecies a, string text, Func<M2_AnimalSpecies, string> getter, string[] fallback)
        {
            string correct = getter(a);
            if (string.IsNullOrWhiteSpace(correct)) return null;

            var wrong = FindObjectsByType<M2_AnimalIdentity>(FindObjectsSortMode.None)
                .Select(x => x.species).Where(s => s != null && s != a)
                .Select(getter).Where(v => !string.IsNullOrWhiteSpace(v) && !v.Equals(correct, StringComparison.OrdinalIgnoreCase))
                .Distinct().OrderBy(_ => UnityEngine.Random.value).Take(2).ToList();

            // Complète avec la liste de secours s'il manque des réponses
            foreach (string f in fallback.OrderBy(_ => UnityEngine.Random.value))
            {
                if (wrong.Count >= 2) break;
                if (!f.Equals(correct, StringComparison.OrdinalIgnoreCase) && !wrong.Contains(f)) wrong.Add(f);
            }
            if (wrong.Count < 2) return null;
            return MakeQuestion(text, correct, wrong[0], wrong[1]);
        }

        // Taille minimale de capture (crabes), sinon taille maximale (tortues)
        Question AnimalSizeQuestion(M2_AnimalSpecies a)
        {
            if (a.tailleMinPecheCm <= 0f) return null;
            int min = Mathf.RoundToInt(a.tailleMinPecheCm);
            int low = Mathf.Max(1, Mathf.RoundToInt(min * 0.6f));
            int high = Mathf.RoundToInt(min * 1.5f) + 1;
            if (low == min) low = min - 1;
            if (low <= 0 || high == min) return null;
            return MakeQuestion("Quelle est la taille minimale de pêche de " + a.nomCommun + " ?",
                                min + " cm", low + " cm", high + " cm");
        }

        // Protection : vrai pour une espèce protégée, faux sinon
        Question AnimalProtectionQuestion(M2_AnimalSpecies a)
        {
            string yes = "Oui, elle est protégée";
            string no = "Non, on peut la pêcher";
            string maybe = "Seulement la nuit";
            return MakeQuestion("L'espèce " + a.nomCommun + " est-elle protégée ?", a.protege ? yes : no, a.protege ? no : yes, maybe);
        }

        // Questions générales (crabes, ou si les données manquent)
        Question GenericQuestion()
        {
            if (UnityEngine.Random.value < 0.5f)
                return MakeQuestion("Que faut-il faire d'un poisson juvénile ?",
                                    "Le relâcher", "Le pêcher vite", "Le garder pour plus tard");
            return MakeQuestion("Pourquoi pratiquer la pêche sélective ?",
                                "Préserver les stocks de poissons", "Pêcher plus vite", "Faire plus de bruit");
        }

        // Construit une question en mélangeant les 3 réponses
        Question MakeQuestion(string text, string correct, string wrong1, string wrong2)
        {
            var list = new List<string> { correct, wrong1, wrong2 }.OrderBy(_ => UnityEngine.Random.value).ToList();
            var q = new Question { text = text };
            for (int i = 0; i < 3; i++) q.answers[i] = list[i];
            q.correct = list.IndexOf(correct);
            return q;
        }
    }
}