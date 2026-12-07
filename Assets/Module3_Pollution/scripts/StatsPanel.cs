using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Écran de bilan final (Module 3), en World Space, même style que le quiz. Se construit par code.
/// Utilisation : StatsPanel.Show();  (ou StatsPanel.Show(() => ...) pour une suite).
/// Affiche : déchets de plage triés, déchets de mer ramassés, erreurs de tri, score du quiz, et une note de 1 à 3 étoiles.
/// Note = 40 % précision du tri + 40 % score du quiz + 20 % si au moins un déchet de mer a été vidé dans les bacs.
/// </summary>
public class StatsPanel : MonoBehaviour
{
    public static StatsPanel Instance { get; private set; }
    public static bool IsShowing { get { return Instance != null && Instance.showing; } }

    [SerializeField] float distance = 1.2f;
    [SerializeField] float heightOffset = -0.05f;
    [SerializeField] float followSpeed = 4f;
    const float BaseScale = 0.0011f;

    static readonly Color Teal = new Color(0.10f, 0.72f, 0.82f);
    static readonly Color Gold = new Color(1f, 0.80f, 0.20f);
    static readonly Color Dark = new Color(0.03f, 0.12f, 0.2f);

    Canvas canvas;
    CanvasGroup group;
    TMP_Text[] values = new TMP_Text[4];
    Image[] stars = new Image[3];
    TMP_Text messageText;
    Button endButton;
    RawImage wave1, wave2;

    bool showing;
    float anim;
    float inputLockUntil;
    Action onDone;
    static Sprite starSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; starSprite = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!SceneManager.GetActiveScene().path.Contains("Module3_Pollution")) return;
        if (FindFirstObjectByType<StatsPanel>() == null)
            new GameObject("StatsPanel").AddComponent<StatsPanel>();
    }

    public static void Show(Action done = null)
    {
        if (Instance == null) { if (done != null) done(); return; }
        Instance.StartCoroutine(Instance.ShowRoutine(done));
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
        canvas.gameObject.SetActive(false);
    }

    IEnumerator ShowRoutine(Action done)
    {
        while (QuizPanel.IsShowing) yield return null;   // on laisse finir une question en cours
        onDone = done;
        Fill();
        Camera c = Camera.main;
        if (c != null)
        {
            canvas.worldCamera = c;
            canvas.transform.position = TargetPosition(c.transform);
            Vector3 away = canvas.transform.position - c.transform.position;
            if (away.sqrMagnitude > 0.0001f) canvas.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
        anim = 0f;
        canvas.gameObject.SetActive(true);
        showing = true;
        inputLockUntil = Time.unscaledTime + 0.6f;
        Debug.Log("[StatsPanel] bilan affiché");
    }

    void Fill()
    {
        int sorted = SortingBin.Correct;
        int wrong = SortingBin.Wrong;
        int sea = MarineStats.Emptied;
        int beach = Mathf.Max(0, sorted - sea);
        int seaPicked = MarineStats.Emptied + MarineStats.Collected;

        values[0].text = beach.ToString();
        values[1].text = seaPicked.ToString();
        values[2].text = wrong.ToString();
        values[3].text = QuizPanel.Asked > 0 ? QuizPanel.Score + " / " + QuizPanel.Asked : "-";

        float triRatio = (sorted + wrong) > 0 ? (float)sorted / (sorted + wrong) : 1f;
        float quizRatio = QuizPanel.Asked > 0 ? (float)QuizPanel.Score / QuizPanel.Asked : 1f;
        float p = triRatio * 0.4f + quizRatio * 0.4f + (sea > 0 ? 0.2f : 0f);
        int n = p >= 0.85f ? 3 : (p >= 0.5f ? 2 : 1);
        for (int i = 0; i < 3; i++) stars[i].color = i < n ? Gold : new Color(1f, 1f, 1f, 0.18f);
        messageText.text = n == 3 ? "Océan sauvé ! Chaque geste compte."
                         : n == 2 ? "Bon travail ! Encore un effort pour trier parfaitement."
                         : "Mission terminée. Recommence pour mieux trier !";
        Debug.Log("[StatsPanel] plage=" + beach + " mer=" + seaPicked + " erreurs=" + wrong + " quiz=" + QuizPanel.Score + "/" + QuizPanel.Asked + " note=" + p.ToString("F2") + " étoiles=" + n);
    }

    void OnEnd()
    {
        if (!showing || Time.unscaledTime < inputLockUntil) return;
        showing = false;
        SoundFX.Correct();
        Action cb = onDone; onDone = null;
        if (cb != null) cb();
    }

    void LateUpdate()
    {
        if (canvas == null || !canvas.gameObject.activeSelf) return;

        anim = Mathf.MoveTowards(anim, showing ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        float e = anim * anim * (3f - 2f * anim);
        group.alpha = anim;
        group.blocksRaycasts = showing && anim > 0.6f;
        canvas.transform.localScale = Vector3.one * BaseScale * Mathf.Lerp(0.82f, 1f, e);
        if (!showing && anim <= 0f) { canvas.gameObject.SetActive(false); return; }

        HandleMouseClick();

        float t = Time.unscaledTime;
        wave1.uvRect = new Rect(t * 0.04f, 0f, 2.2f, 1f);
        wave2.uvRect = new Rect(-t * 0.025f + 0.3f, 0f, 1.6f, 1f);

        Camera c = Camera.main;
        if (c == null) return;
        Vector3 target = TargetPosition(c.transform);
        canvas.transform.position = Vector3.Lerp(canvas.transform.position, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        Vector3 away = canvas.transform.position - c.transform.position;
        if (away.sqrMagnitude > 0.0001f) canvas.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    Vector3 TargetPosition(Transform cam)
    {
        Vector3 f = cam.forward; f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
        return cam.position + f.normalized * distance + Vector3.up * heightOffset;
    }

    void HandleMouseClick()
    {
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || !showing || anim < 0.6f) return;
        Camera cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        if (cam == null) return;
        if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)endButton.transform, mouse.position.ReadValue(), cam))
            endButton.onClick.Invoke();
    }

    // ---------------------------------------------------------------- UI

    void BuildUI()
    {
        var go = new GameObject("StatsCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 500;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(1000f, 650f);
        rt.localScale = Vector3.one * BaseScale;
        go.AddComponent<TrackedDeviceGraphicRaycaster>();
        group = go.AddComponent<CanvasGroup>();

        var border = QuizPanel.MakeImage("Cadre", go.transform, new Vector2(1000f, 650f), Vector2.zero, Color.white, QuizPanel.BorderSprite(), true);
        border.raycastTarget = true;
        QuizPanel.MakeImage("Fond", go.transform, new Vector2(984f, 634f), Vector2.zero, Color.white, QuizPanel.BodySprite(), true);

        var clip = new GameObject("Vagues", typeof(RectTransform), typeof(RectMask2D));
        clip.transform.SetParent(go.transform, false);
        var crt = (RectTransform)clip.transform;
        crt.sizeDelta = new Vector2(900f, 72f); crt.anchoredPosition = new Vector2(0f, -279f);
        wave1 = MakeWave(clip.transform, new Color(0.35f, 0.9f, 1f, 0.22f));
        wave2 = MakeWave(clip.transform, new Color(0.2f, 0.7f, 1f, 0.20f));

        var pill = QuizPanel.MakeImage("Pastille", go.transform, new Vector2(380f, 72f), new Vector2(0f, 270f), Teal, QuizPanel.WhiteRound(), true);
        var t = QuizPanel.MakeText("Titre", pill.transform, new Vector2(340f, 60f), Vector2.zero, 36, FontStyles.Bold, Dark, TextAlignmentOptions.Center);
        t.text = "BILAN";

        var title = QuizPanel.MakeText("SousTitre", go.transform, new Vector2(900f, 56f), new Vector2(0f, 200f), 42, FontStyles.Bold, new Color(0.55f, 0.95f, 1f), TextAlignmentOptions.Center);
        title.text = "Mission accomplie !";

        string[] labels = { "Déchets de plage triés", "Déchets de mer ramassés", "Erreurs de tri", "Score du quiz" };
        for (int i = 0; i < 4; i++)
        {
            float y = 128f - 62f * i;
            var l = QuizPanel.MakeText("Label" + i, go.transform, new Vector2(560f, 56f), new Vector2(-170f, y), 36, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft);
            l.text = labels[i];
            values[i] = QuizPanel.MakeText("Valeur" + i, go.transform, new Vector2(240f, 56f), new Vector2(300f, y), 42, FontStyles.Bold, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.MidlineRight);
        }

        for (int i = 0; i < 3; i++)
            stars[i] = QuizPanel.MakeImage("Etoile" + i, go.transform, Vector2.one * 70f, new Vector2((i - 1) * 90f, -132f), Gold, StarSprite(), false);

        messageText = QuizPanel.MakeText("Message", go.transform, new Vector2(880f, 50f), new Vector2(0f, -192f), 30, FontStyles.Italic, Color.white, TextAlignmentOptions.Center);

        TMP_Text lbl; Image img;
        endButton = QuizPanel.MakeButton("Terminer", go.transform, new Vector2(400f, 80f), new Vector2(0f, -252f), Teal, 40, TextAlignmentOptions.Center, out lbl, out img);
        lbl.text = "Terminer";
        lbl.color = Dark;
        lbl.fontStyle = FontStyles.Bold;
        endButton.onClick.AddListener(OnEnd);
    }

    RawImage MakeWave(Transform parent, Color c)
    {
        var o = new GameObject("Vague", typeof(RectTransform), typeof(RawImage));
        o.transform.SetParent(parent, false);
        var r = (RectTransform)o.transform;
        r.sizeDelta = new Vector2(900f, 72f); r.anchoredPosition = Vector2.zero;
        var ri = o.GetComponent<RawImage>();
        ri.texture = QuizPanel.WaveTexture();
        ri.color = c;
        ri.raycastTarget = false;
        ri.material = QuizPanel.OnTopImageMaterial();
        return ri;
    }

    /// <summary>Étoile à 5 branches dessinée par code (aucun fichier image).</summary>
    static Sprite StarSprite()
    {
        if (starSprite != null) return starSprite;
        const int n = 96;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[n * n];
        Vector2[] poly = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float r = (i % 2 == 0) ? 0.47f : 0.20f;
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            poly[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
        }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 pt = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                bool inside = false;
                for (int i = 0, j = 9; i < 10; j = i++)
                    if (((poly[i].y > pt.y) != (poly[j].y > pt.y)) &&
                        (pt.x < (poly[j].x - poly[i].x) * (pt.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                        inside = !inside;
                px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        starSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        return starSprite;
    }
}
