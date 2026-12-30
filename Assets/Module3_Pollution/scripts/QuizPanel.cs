using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Cours + quiz en World Space (Module 3). Le panneau se construit par code (aucun objet ni image à ajouter dans la scène),
/// suit doucement le regard du joueur et se manipule avec le rayon de la manette.
///
/// Déroulé : COURS (texte + Continuer) -> QUESTION (3 réponses) -> EXPLICATION (+ Terminer).
/// Utilisation depuis un autre script :   QuizPanel.Trigger("Q1");
/// Avec suite :                           QuizPanel.Trigger("Q1", () => ...);
/// Chaque question ne se pose qu'une fois. Score : QuizPanel.Score / QuizPanel.Asked (pour les stats finales).
/// </summary>
public class QuizPanel : MonoBehaviour
{
    [Serializable]
    public class Item
    {
        public string id;
        public string courseTitle;
        [TextArea(2, 6)] public string course;
        [TextArea(2, 4)] public string question;
        public string[] answers = new string[3];
        public int correct;                       // index de la bonne réponse dans "answers"
        [TextArea(2, 4)] public string explanation;
    }

    public static QuizPanel Instance { get; private set; }
    public static int Score;     // bonnes réponses
    public static int Asked;     // questions auxquelles le joueur a répondu
    public static bool IsShowing { get { return Instance != null && Instance.showing; } }

    [SerializeField] private List<Item> items = new List<Item>();
    [SerializeField] private float distance = 1.2f;
    [SerializeField] private float heightOffset = -0.05f;
    [SerializeField] private float followSpeed = 4f;

    private const float BaseScale = 0.0011f;   // ~1,1 m de large pour 1000 unités

    // palette océan
    private static readonly Color Teal = new Color(0.10f, 0.72f, 0.82f);
    private static readonly Color Amber = new Color(0.97f, 0.66f, 0.15f);
    private static readonly Color Green = new Color(0.18f, 0.68f, 0.35f);
    private static readonly Color Red = new Color(0.82f, 0.28f, 0.26f);
    private static readonly Color AnswerBlue = new Color(0.10f, 0.38f, 0.60f);

    private struct Pending { public Item item; public Action onDone; }

    private readonly Dictionary<string, Item> byId = new Dictionary<string, Item>();
    private readonly HashSet<string> done = new HashSet<string>();
    private readonly Dictionary<string, int> results = new Dictionary<string, int>();   // 1 juste, 2 faux
    private readonly Queue<Pending> queue = new Queue<Pending>();

    private Canvas canvas;
    private CanvasGroup group;
    private TMP_Text pillText, iconText, subTitleText, bodyText, continueLabel;
    private Image pillImage;
    private Button continueButton;
    private readonly Button[] answerButtons = new Button[3];
    private readonly TMP_Text[] answerLabels = new TMP_Text[3];
    private readonly Image[] answerImages = new Image[3];
    private readonly List<Image> dots = new List<Image>();
    private RawImage wave1, wave2;

    private Item current;
    private Action currentDone;
    private readonly int[] order = new int[3];   // order[position] = index de la réponse affichée
    private int phase;                           // 0 cours, 1 question, 2 explication
    private bool showing;
    private bool answered;
    private bool lastOk;
    private float inputLockUntil;                // évite qu'un même clic active deux boutons successifs
    private float anim;                          // 0 = caché, 1 = affiché (animation d'apparition)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; Score = 0; Asked = 0; whiteRound = null; circle = null; bodySprite = null; borderSprite = null; waveTex = null; onTopMat = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!SceneManager.GetActiveScene().path.Contains("Module3_Pollution")) return;
        if (FindFirstObjectByType<QuizPanel>() == null)
            new GameObject("QuizPanel").AddComponent<QuizPanel>();
    }

    // ---------------------------------------------------------------- API

    public static bool Trigger(string id, Action onDone = null, bool once = true)
    {
        var q = Instance;
        if (q == null) { onDone?.Invoke(); return false; }
        return q.Enqueue(id, onDone, once);
    }

    private bool Enqueue(string id, Action onDone, bool once)
    {
        if (!byId.TryGetValue(id, out var it))
        {
            Debug.LogWarning("[QuizPanel] question inconnue : " + id);
            onDone?.Invoke();
            return false;
        }
        if (once && done.Contains(id)) { Debug.Log("[QuizPanel] " + id + " déjà posée : ignorée"); onDone?.Invoke(); return false; }
        Debug.Log("[QuizPanel] " + id + " demandée" + (showing ? " (un panneau est déjà ouvert : mise en attente)" : ""));
        done.Add(id);
        queue.Enqueue(new Pending { item = it, onDone = onDone });
        if (!showing) ShowNext();
        return true;
    }

    // ---------------------------------------------------------------- Cycle de vie

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (items == null || items.Count == 0) items = BuildDefaults();
        foreach (var it in items) if (it != null && !string.IsNullOrEmpty(it.id)) byId[it.id] = it;
        BuildUI();
        canvas.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (EventSystem.current == null)
            Debug.LogWarning("[QuizPanel] Aucun EventSystem dans la scène : le quiz ne sera pas cliquable.");
        else if (FindFirstObjectByType<XRUIInputModule>() == null)
            Debug.LogWarning("[QuizPanel] L'EventSystem n'a pas de XR UI Input Module : le rayon de la manette ne cliquera probablement pas sur le quiz.");
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void LateUpdate()
    {
        if (canvas == null || !canvas.gameObject.activeSelf) return;

        // apparition / disparition animée
        anim = Mathf.MoveTowards(anim, showing ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        float e = anim * anim * (3f - 2f * anim);
        group.alpha = anim;
        group.blocksRaycasts = showing && anim > 0.6f;
        canvas.transform.localScale = Vector3.one * BaseScale * Mathf.Lerp(0.82f, 1f, e);
        if (!showing && anim <= 0f) { canvas.gameObject.SetActive(false); return; }

        HandleMouseClick();

        // vague animée
        float t = Time.unscaledTime;
        if (wave1 != null) wave1.uvRect = new Rect(t * 0.04f, 0f, 2.2f, 1f);
        if (wave2 != null) wave2.uvRect = new Rect(-t * 0.025f + 0.3f, 0f, 1.6f, 1f);

        // suit le regard
        Transform cam = CamTransform();
        if (cam == null) return;
        Vector3 target = TargetPosition(cam);
        canvas.transform.position = Vector3.Lerp(canvas.transform.position, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        Vector3 away = canvas.transform.position - cam.position;
        if (away.sqrMagnitude > 0.0001f) canvas.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    /// <summary>Clic gauche de la souris sur un bouton du panneau (en plus du rayon de la manette).</summary>
    private void HandleMouseClick()
    {
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
        if (!showing || anim < 0.6f) return;

        Camera cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        if (cam == null) return;
        Vector2 pos = mouse.position.ReadValue();

        for (int i = 0; i < 4; i++)
        {
            Button b = i < 3 ? answerButtons[i] : continueButton;
            if (b == null || !b.gameObject.activeInHierarchy || !b.interactable) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, pos, cam))
            {
                Debug.Log("[QuizPanel] clic souris sur : " + b.name + " (écran " + pos + ")");
                b.onClick.Invoke();
                return;
            }
        }
        Debug.Log("[QuizPanel] clic souris sur aucun bouton (écran " + pos + ")");
    }

    private Transform CamTransform()
    {
        Camera c = Camera.main;
        return c != null ? c.transform : null;
    }

    private Vector3 TargetPosition(Transform cam)
    {
        Vector3 f = cam.forward; f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
        return cam.position + f.normalized * distance + Vector3.up * heightOffset;
    }

    // ---------------------------------------------------------------- Déroulé

    private void ShowNext()
    {
        if (queue.Count == 0) { showing = false; return; }
        var p = queue.Dequeue();
        current = p.item;
        currentDone = p.onDone;
        answered = false;

        // ordre des réponses mélangé
        for (int i = 0; i < 3; i++) order[i] = i;
        for (int i = 2; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }

        Transform cam = CamTransform();
        if (cam != null)
        {
            canvas.worldCamera = Camera.main;
            if (!canvas.gameObject.activeSelf)
            {
                canvas.transform.position = TargetPosition(cam);
                Vector3 away = canvas.transform.position - cam.position;
                if (away.sqrMagnitude > 0.0001f) canvas.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
                anim = 0f;
            }
        }
        canvas.gameObject.SetActive(true);
        showing = true;
        SetPhase(0);
    }

    private void SetPhase(int p)
    {
        phase = p;
        inputLockUntil = Time.unscaledTime + 0.45f;
        bool q = (p == 1);
        for (int i = 0; i < 3; i++) answerButtons[i].gameObject.SetActive(q);
        continueButton.gameObject.SetActive(!q);
        subTitleText.gameObject.SetActive(p == 0);

        if (p == 0)
        {
            SetPill("COURS", "i", Teal);
            subTitleText.text = current.courseTitle;
            bodyText.text = current.course;
            bodyText.fontSize = 36; bodyText.fontStyle = FontStyles.Normal;
            continueLabel.text = "Continuer";
        }
        else if (p == 1)
        {
            SetPill("QUESTION", "?", Amber);
            bodyText.text = current.question;
            bodyText.fontSize = 42; bodyText.fontStyle = FontStyles.Bold;
            for (int i = 0; i < 3; i++)
            {
                answerLabels[i].text = current.answers[order[i]];
                answerImages[i].color = AnswerBlue;
                answerButtons[i].interactable = true;
            }
        }
        UpdateDots();
    }

    private void SetPill(string label, string icon, Color c)
    {
        pillText.text = label;
        iconText.text = icon;
        pillImage.color = c;
    }

    private void UpdateDots()
    {
        int cur = current != null ? items.IndexOf(current) : -1;
        for (int i = 0; i < dots.Count; i++)
        {
            Color c = new Color(1f, 1f, 1f, 0.22f);
            if (i < items.Count && items[i] != null && results.TryGetValue(items[i].id, out int r)) c = r == 1 ? Green : Red;
            else if (i == cur) c = new Color(1f, 1f, 1f, 0.95f);
            dots[i].color = c;
            dots[i].rectTransform.sizeDelta = Vector2.one * (i == cur ? 26f : 18f);
        }
    }

    private void OnContinue()
    {
        if (Time.unscaledTime < inputLockUntil) return;
        if (phase == 0) { SetPhase(1); return; }
        if (phase == 2)
        {
            Action cb = currentDone;
            currentDone = null;
            current = null;
            cb?.Invoke();
            ShowNext();
        }
    }

    private void OnAnswer(int position)
    {
        if (answered || current == null) return;
        if (Time.unscaledTime < inputLockUntil) { Debug.Log("[QuizPanel] clic ignoré (trop tôt après le changement d'écran)"); return; }
        Debug.Log("[QuizPanel] réponse cliquée : position " + position + " -> " + (order[position] == current.correct ? "JUSTE" : "FAUX"));
        answered = true;
        bool ok = order[position] == current.correct;
        lastOk = ok;
        Asked++;
        if (ok) Score++;
        results[current.id] = ok ? 1 : 2;
        UpdateDots();

        for (int i = 0; i < 3; i++) answerButtons[i].interactable = false;
        answerImages[position].color = ok ? Green : Red;
        if (!ok)
            for (int i = 0; i < 3; i++) if (order[i] == current.correct) answerImages[i].color = Green;

        SoundFX.Correct();
        phase = 2;
        Invoke(nameof(ShowExplanation), 1.2f);   // le temps de voir la couleur
    }

    private void ShowExplanation()
    {
        if (current == null) return;
        for (int i = 0; i < 3; i++) answerButtons[i].gameObject.SetActive(false);
        continueButton.gameObject.SetActive(true);
        inputLockUntil = Time.unscaledTime + 0.45f;
        subTitleText.gameObject.SetActive(false);
        if (lastOk) SetPill("BONNE RÉPONSE", "OK", Green);
        else SetPill("À RETENIR", "×", Red);
        bodyText.text = current.explanation;
        bodyText.fontSize = 38; bodyText.fontStyle = FontStyles.Normal;
        continueLabel.text = "Terminer";
    }

    // ---------------------------------------------------------------- Construction de l'UI

    private void BuildUI()
    {
        var go = new GameObject("QuizCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 500;   // l'écume de la plage (ShoreFoam) a un ordre de 100 : le panneau doit passer après
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(1000f, 650f);
        rt.localScale = Vector3.one * BaseScale;
        go.AddComponent<TrackedDeviceGraphicRaycaster>();
        group = go.AddComponent<CanvasGroup>();

        // cadre turquoise + fond dégradé arrondi
        var border = MakeImage("Cadre", go.transform, new Vector2(1000f, 650f), Vector2.zero, Color.white, BorderSprite(), true);
        border.raycastTarget = true;
        MakeImage("Fond", go.transform, new Vector2(984f, 634f), Vector2.zero, Color.white, BodySprite(), true);

        // vagues animées en bas (derrière les boutons)
        var clip = new GameObject("Vagues", typeof(RectTransform), typeof(RectMask2D));
        clip.transform.SetParent(go.transform, false);
        var crt = (RectTransform)clip.transform;
        crt.sizeDelta = new Vector2(900f, 72f); crt.anchoredPosition = new Vector2(0f, -279f);
        wave1 = MakeWave(clip.transform, new Color(0.35f, 0.9f, 1f, 0.22f));
        wave2 = MakeWave(clip.transform, new Color(0.2f, 0.7f, 1f, 0.20f));

        // pastille d'en-tête (icône + titre de la phase)
        pillImage = MakeImage("Pastille", go.transform, new Vector2(380f, 72f), new Vector2(0f, 270f), Teal, WhiteRound(), true);
        var iconBg = MakeImage("Icone", pillImage.transform, new Vector2(54f, 54f), new Vector2(-150f, 0f), new Color(0.03f, 0.12f, 0.2f, 0.9f), Circle(), false);
        iconText = MakeText("Symbole", iconBg.transform, new Vector2(54f, 54f), Vector2.zero, 28, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        pillText = MakeText("Titre", pillImage.transform, new Vector2(280f, 60f), new Vector2(28f, 0f), 36, FontStyles.Bold, new Color(0.03f, 0.12f, 0.2f), TextAlignmentOptions.Center);

        // progression (une pastille par question)
        for (int i = 0; i < items.Count; i++)
        {
            var d = MakeImage("Point" + (i + 1), go.transform, Vector2.one * 18f, new Vector2((i - (items.Count - 1) * 0.5f) * 34f, 220f), new Color(1f, 1f, 1f, 0.22f), Circle(), false);
            dots.Add(d);
        }

        // titre du cours + texte
        subTitleText = MakeText("SousTitre", go.transform, new Vector2(900f, 56f), new Vector2(0f, 172f), 40, FontStyles.Bold, new Color(0.55f, 0.95f, 1f), TextAlignmentOptions.Center);
        bodyText = MakeText("Texte", go.transform, new Vector2(900f, 290f), new Vector2(0f, 10f), 36, FontStyles.Normal, Color.white, TextAlignmentOptions.Top);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.overflowMode = TextOverflowModes.Overflow;
        bodyText.rectTransform.anchoredPosition = new Vector2(0f, 15f);

        string[] letters = { "A", "B", "C" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            answerButtons[i] = MakeButton("Reponse" + letters[i], go.transform, new Vector2(900f, 80f), new Vector2(0f, -62f - 98f * i),
                AnswerBlue, 34, TextAlignmentOptions.MidlineLeft, out answerLabels[i], out answerImages[i]);
            answerLabels[i].rectTransform.sizeDelta = new Vector2(760f, 76f);
            answerLabels[i].rectTransform.anchoredPosition = new Vector2(50f, 0f);
            var badge = MakeImage("Lettre", answerButtons[i].transform, new Vector2(56f, 56f), new Vector2(-405f, 0f), new Color(0.03f, 0.12f, 0.2f, 0.9f), Circle(), false);
            MakeText("L", badge.transform, new Vector2(56f, 56f), Vector2.zero, 32, FontStyles.Bold, Color.white, TextAlignmentOptions.Center).text = letters[i];
            answerButtons[i].onClick.AddListener(() => OnAnswer(idx));
        }

        Image contImg;
        continueButton = MakeButton("Continuer", go.transform, new Vector2(460f, 88f), new Vector2(0f, -230f),
            Teal, 40, TextAlignmentOptions.Center, out continueLabel, out contImg);
        continueLabel.color = new Color(0.03f, 0.12f, 0.2f);
        continueLabel.fontStyle = FontStyles.Bold;
        continueButton.onClick.AddListener(OnContinue);
    }

    private RawImage MakeWave(Transform parent, Color c)
    {
        var o = new GameObject("Vague", typeof(RectTransform), typeof(RawImage));
        o.transform.SetParent(parent, false);
        var r = (RectTransform)o.transform;
        r.sizeDelta = new Vector2(900f, 72f); r.anchoredPosition = Vector2.zero;
        var ri = o.GetComponent<RawImage>();
        ri.texture = WaveTexture();
        ri.color = c;
        ri.raycastTarget = false;
        ri.material = OnTopImageMaterial();
        return ri;
    }

    // ---- sprites générés par code (aucun fichier image)

    private static Sprite whiteRound, circle, bodySprite, borderSprite;
    private static Texture2D waveTex;
    private static Material onTopMat;

    internal static Sprite WhiteRound() { if (whiteRound == null) whiteRound = RoundedSprite(64, 64, 30, Color.white, Color.white); return whiteRound; }
    internal static Sprite Circle() { if (circle == null) circle = RoundedSprite(64, 64, 32, Color.white, Color.white); return circle; }
    internal static Sprite BodySprite() { if (bodySprite == null) bodySprite = RoundedSprite(128, 128, 36, new Color(0.07f, 0.36f, 0.56f), new Color(0.02f, 0.08f, 0.19f)); return bodySprite; }
    internal static Sprite BorderSprite() { if (borderSprite == null) borderSprite = RoundedSprite(128, 128, 40, new Color(0.35f, 0.95f, 1f), new Color(0.10f, 0.55f, 0.85f)); return borderSprite; }

    private static Sprite RoundedSprite(int w, int h, int r, Color top, Color bottom)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            Color rowCol = Color.Lerp(bottom, top, y / (float)(h - 1));
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - r), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - r), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float a = Mathf.Clamp01(0.5f - d);
                Color c = rowCol; c.a = a;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
    }

    internal static Texture2D WaveTexture()
    {
        if (waveTex != null) return waveTex;
        const int w = 256, h = 64;
        waveTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        waveTex.wrapMode = TextureWrapMode.Repeat;
        waveTex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)w * Mathf.PI * 2f;
            float line = 30f + Mathf.Sin(u * 2f) * 9f + Mathf.Sin(u * 5f + 1f) * 3.5f;   // périodique : se répète sans couture
            for (int y = 0; y < h; y++)
            {
                float a = Mathf.Clamp01(line - y + 0.5f);
                px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        waveTex.SetPixels32(px);
        waveTex.Apply(false, true);
        return waveTex;
    }

    /// <summary>Matériau UI qui ignore la profondeur : le panneau n'est jamais caché par les objets de la scène.</summary>
    internal static Material OnTopImageMaterial()
    {
        if (onTopMat == null)
        {
            var sh = Shader.Find("UI/Default");
            if (sh == null) return null;
            onTopMat = new Material(sh);
            onTopMat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            onTopMat.renderQueue = 3990;   // dessiné après les objets transparents de la scène (écume, eau...)
        }
        return onTopMat;
    }

    internal static Image MakeImage(string name, Transform parent, Vector2 size, Vector2 pos, Color c, Sprite sprite, bool sliced)
    {
        var o = new GameObject(name, typeof(RectTransform), typeof(Image));
        o.transform.SetParent(parent, false);
        var r = (RectTransform)o.transform;
        r.sizeDelta = size; r.anchoredPosition = pos;
        var img = o.GetComponent<Image>();
        img.sprite = sprite;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.color = c;
        img.raycastTarget = false;
        img.material = OnTopImageMaterial();
        return img;
    }

    internal static TMP_Text MakeText(string name, Transform parent, Vector2 size, Vector2 pos, float fontSize, FontStyles style, Color c, TextAlignmentOptions align)
    {
        var o = new GameObject(name, typeof(RectTransform));
        o.transform.SetParent(parent, false);
        var r = (RectTransform)o.transform;
        r.sizeDelta = size; r.anchoredPosition = pos;
        var t = o.AddComponent<TextMeshProUGUI>();
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = c;
        t.alignment = align;
        t.raycastTarget = false;
        var ov = Shader.Find("TextMeshPro/Distance Field Overlay");
        if (ov != null && t.fontSharedMaterial != null)
        {
            var m = new Material(t.fontSharedMaterial);
            m.shader = ov;
            t.fontSharedMaterial = m;
        }
        return t;
    }

    internal static Button MakeButton(string name, Transform parent, Vector2 size, Vector2 pos, Color c, float fontSize,
                                     TextAlignmentOptions align, out TMP_Text label, out Image image)
    {
        image = MakeImage(name, parent, size, pos, c, WhiteRound(), true);
        image.raycastTarget = true;
        var b = image.gameObject.AddComponent<Button>();
        b.targetGraphic = image;
        var cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);   // survol au rayon
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.disabledColor = Color.white;
        cb.colorMultiplier = 1f;
        b.colors = cb;
        image.gameObject.AddComponent<HoverScale>();
        label = MakeText("Texte", image.transform, size - new Vector2(20f, 6f), Vector2.zero, fontSize, FontStyles.Normal, Color.white, align);
        return b;
    }

    /// <summary>Le bouton grossit légèrement quand le rayon le survole.</summary>
    private class HoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private bool over;
        public void OnPointerEnter(PointerEventData e) { over = true; }
        public void OnPointerExit(PointerEventData e) { over = false; }
        private void OnDisable() { over = false; transform.localScale = Vector3.one; }
        private void Update()
        {
            float target = over ? 1.05f : 1f;
            float s = Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 0.8f);
            transform.localScale = Vector3.one * s;
        }
    }

    // ---------------------------------------------------------------- Test

    [ContextMenu("Test : poser Q1")]
    private void TestQ1()
    {
        if (!byId.ContainsKey("Q1")) return;
        done.Remove("Q1");
        Enqueue("Q1", null, false);
    }

    // ---------------------------------------------------------------- Données (cours + questions)

    private static Item I(string id, string ct, string course, string q, string a, string b, string c, string expl)
    {
        return new Item { id = id, courseTitle = ct, course = course, question = q, answers = new[] { a, b, c }, correct = 0, explanation = expl };
    }

    private static List<Item> BuildDefaults()
    {
        return new List<Item>
        {
            I("Q1","D'où viennent les déchets de plage ?",
              "Une partie vient des visiteurs, une autre est apportée par les rivières, le vent et les marées. Laissés sur le sable, ils sont repris par la mer à la prochaine marée haute.",
              "Pourquoi les déchets laissés sur la plage finissent-ils en mer ?",
              "Le vent, les marées et les rivières les emportent", "Les poissons viennent les chercher", "Ils fondent dans le sable",
              "Vent, vagues et marées entraînent les déchets vers la mer."),
            I("Q2","Pourquoi trier ?",
              "Chaque matériau (plastique, verre, métal, papier) se recycle différemment. Un déchet bien trié devient une nouvelle matière première, un déchet mélangé est souvent perdu.",
              "Pourquoi trier ses déchets ?",
              "Pour que les matériaux puissent être recyclés", "Pour que les bacs soient plus jolis", "Pour que les déchets disparaissent plus vite",
              "Un déchet bien trié peut redevenir une matière première."),
            I("Q3","Le chemin des déchets vers la mer",
              "Les déchets jetés dans la rue ou sur le sol sont entraînés par la pluie vers les égouts et les rivières, puis vers la mer. La pollution marine commence souvent à terre.",
              "Où finissent beaucoup de déchets mal jetés ?",
              "Ils atteignent la mer", "Ils sont tous détruits par le soleil", "Ils restent toujours à l'endroit où on les jette",
              "Une grande partie rejoint les cours d'eau puis la mer."),
            I("Q5","Les microplastiques",
              "Soleil, sel et vagues cassent le plastique en fragments de plus en plus petits. Ces microplastiques sont avalés par les animaux marins et très difficiles à récupérer.",
              "Que deviennent les plastiques sous le soleil et les vagues ?",
              "Ils se fragmentent en microplastiques", "Ils se transforment en sable", "Ils deviennent des algues",
              "Ils se cassent en minuscules morceaux, avalés par la faune et très difficiles à récupérer."),
        };
    }
}
