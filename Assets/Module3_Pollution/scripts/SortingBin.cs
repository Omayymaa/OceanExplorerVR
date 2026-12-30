using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class SortingBin : MonoBehaviour
{
    public WasteType acceptedType;
    public bool autoTypeFromName = true;
    public KeyCode sortKey = KeyCode.F;
    public float reach = 3f;
    public float sideMargin = 0.6f;

    public float signHeightRatio = 0.55f;
    public float signOffset = 0.03f;
    public Vector2 signSize = new Vector2(0.6f, 0.32f);
    public float maxSignGrow = 2.2f;

    public float zoneWidthFactor = 1.1f;
    public float zoneHeight = 1f;
    public float rejectSpeed = 3f;

    public static int Correct;
    public static int Wrong;
    public static SortingBin Current;

    static float currentDist;
    static int stamp = -1;

    PlayerGrab player;
    Camera cam;
    Bounds binBounds;
    Transform signTf;
    readonly Dictionary<WasteItem, float> rejected = new Dictionary<WasteItem, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Correct = 0;
        Wrong = 0;
        Current = null;
        stamp = -1;
    }

    static string ShortLabel(WasteType t)
    {
        switch (t)
        {
            case WasteType.Plastique: return "PLASTIQUE";
            case WasteType.Verre: return "VERRE";
            case WasteType.Metal: return "MÉTAL";
            default: return "PAPIER";
        }
    }

    void Start()
    {
        player = Object.FindAnyObjectByType<PlayerGrab>();
        cam = Camera.main;

        if (autoTypeFromName)
        {
            string n = name.ToLower();
            if (n.Contains("plastique")) acceptedType = WasteType.Plastique;
            else if (n.Contains("verre")) acceptedType = WasteType.Verre;
            else if (n.Contains("metal")) acceptedType = WasteType.Metal;
            else if (n.Contains("papier")) acceptedType = WasteType.Papier;
        }

        if (player == null) Debug.LogWarning("SortingBin : aucun PlayerGrab dans la scène.");

        ComputeBounds();
        BuildSign();
        BuildZone();

        Debug.Log("Poubelle prête : " + name + " | type " + acceptedType + " | taille " + binBounds.size);
    }

    void ComputeBounds()
    {
        Renderer[] rs = GetComponentsInChildren<Renderer>();

        if (rs.Length == 0)
        {
            binBounds = new Bounds(transform.position + Vector3.up * 0.5f, new Vector3(0.8f, 1f, 0.8f));
            return;
        }

        binBounds = rs[0].bounds;
        foreach (Renderer r in rs) binBounds.Encapsulate(r.bounds);
    }

    // ---------- Etiquette : panneau arrondi + icone + retour visuel ----------
    SpriteRenderer srGlow;
    float flashUntil;
    float glowA;
    bool flashGood;
    static Sprite sprPanel, sprSmall, sprThin;

    static Sprite MakeRounded(int w, int h, int r, float ppu)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float g = Mathf.Lerp(0.80f, 1f, y / (float)(h - 1));
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - r), 0f);
                float dy = Mathf.Max(Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - r), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float a = Mathf.Clamp01(0.5f - d);
                px[y * w + x] = new Color(g, g, g, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
    }

    static void EnsureSprites()
    {
        if (sprPanel == null) sprPanel = MakeRounded(128, 128, 36, 512f);
        if (sprSmall == null) sprSmall = MakeRounded(32, 32, 10, 512f);
        if (sprThin == null) sprThin = MakeRounded(16, 16, 3, 512f);
    }

    SpriteRenderer Part(Transform parent, string n, Vector2 size, Vector2 pos, Color col, float z, int order)
    {
        float m = Mathf.Min(size.x, size.y);
        Sprite s = m >= 0.16f ? sprPanel : (m >= 0.045f ? sprSmall : sprThin);
        GameObject g = new GameObject(n);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(pos.x, pos.y, z);
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size;
        sr.color = col;
        sr.sortingOrder = order;
        return sr;
    }

    TextMeshPro Word(Transform parent, string n, string txt, Vector2 box, Vector2 pos, float minSize, float maxSize, Color col)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(pos.x, pos.y, -0.02f);
        TextMeshPro t = g.AddComponent<TextMeshPro>();
        t.text = txt;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = false;
        t.fontSize = maxSize;
        t.overflowMode = TextOverflowModes.Overflow;
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = box;
        t.color = col;
        t.sortingOrder = 30;
        return t;
    }

    void BuildIcon(Transform p, Vector2 c0, Color ink, Color bg)
    {
        float z = -0.012f;
        switch (acceptedType)
        {
            case WasteType.Plastique:
                Part(p, "Bouchon", new Vector2(0.055f, 0.022f), c0 + new Vector2(0f, 0.105f), ink, z, 10);
                Part(p, "Goulot", new Vector2(0.045f, 0.05f), c0 + new Vector2(0f, 0.07f), ink, z, 10);
                Part(p, "Corps", new Vector2(0.105f, 0.14f), c0 + new Vector2(0f, -0.02f), ink, z, 10);
                Part(p, "Etiquette", new Vector2(0.105f, 0.04f), c0 + new Vector2(0f, -0.02f), new Color(bg.r, bg.g, bg.b, 0.85f), z - 0.002f, 11);
                break;
            case WasteType.Verre:
                Part(p, "Couvercle", new Vector2(0.12f, 0.03f), c0 + new Vector2(0f, 0.09f), ink, z, 10);
                Part(p, "Col", new Vector2(0.10f, 0.03f), c0 + new Vector2(0f, 0.06f), ink, z, 10);
                Part(p, "Corps", new Vector2(0.14f, 0.14f), c0 + new Vector2(0f, -0.03f), ink, z, 10);
                Part(p, "Reflet", new Vector2(0.02f, 0.08f), c0 + new Vector2(-0.04f, -0.03f), new Color(bg.r, bg.g, bg.b, 0.7f), z - 0.002f, 11);
                break;
            case WasteType.Metal:
                Part(p, "Corps", new Vector2(0.12f, 0.16f), c0 + new Vector2(0f, -0.005f), ink, z, 10);
                Part(p, "BordHaut", new Vector2(0.13f, 0.02f), c0 + new Vector2(0f, 0.085f), ink, z - 0.002f, 11);
                Part(p, "BordBas", new Vector2(0.13f, 0.02f), c0 + new Vector2(0f, -0.095f), ink, z - 0.002f, 11);
                Part(p, "Bande", new Vector2(0.12f, 0.05f), c0 + new Vector2(0f, -0.005f), new Color(bg.r, bg.g, bg.b, 0.85f), z - 0.004f, 12);
                break;
            default:
                Part(p, "Feuille", new Vector2(0.12f, 0.16f), c0 + new Vector2(0f, -0.005f), ink, z, 10);
                Part(p, "L1", new Vector2(0.08f, 0.012f), c0 + new Vector2(0f, 0.04f), bg, z - 0.002f, 11);
                Part(p, "L2", new Vector2(0.08f, 0.012f), c0 + new Vector2(0f, 0.01f), bg, z - 0.002f, 11);
                Part(p, "L3", new Vector2(0.08f, 0.012f), c0 + new Vector2(0f, -0.02f), bg, z - 0.002f, 11);
                Part(p, "L4", new Vector2(0.05f, 0.012f), c0 + new Vector2(-0.015f, -0.05f), bg, z - 0.002f, 11);
                break;
        }
    }

    void BuildSign()
    {
        EnsureSprites();
        Color c = WasteInfo.GetColor(acceptedType);
        Color dark = Color.Lerp(c, Color.black, 0.55f);
        float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        Color ink = lum > 0.55f ? new Color(0.10f, 0.10f, 0.12f) : Color.white;

        GameObject root = new GameObject("Ticket");
        root.transform.SetParent(transform, true);
        signTf = root.transform;
        Transform r = signTf;

        srGlow = Part(r, "Halo", new Vector2(0.60f, 0.39f), Vector2.zero, new Color(1f, 1f, 1f, 0f), 0.010f, 0);
        Part(r, "Ombre", new Vector2(0.56f, 0.35f), new Vector2(0.008f, -0.010f), new Color(0f, 0f, 0f, 0.35f), 0.006f, 1);
        Part(r, "Bord", new Vector2(0.55f, 0.34f), Vector2.zero, dark, 0f, 2);
        Part(r, "Fond", new Vector2(0.535f, 0.325f), Vector2.zero, c, -0.004f, 3);
        Part(r, "Reflet", new Vector2(0.50f, 0.10f), new Vector2(0f, 0.105f), new Color(1f, 1f, 1f, 0.20f), -0.008f, 4);

        BuildIcon(r, new Vector2(-0.14f, -0.01f), ink, c);

        Word(r, "Entete", "TRI", new Vector2(0.40f, 0.06f), new Vector2(0.09f, 0.108f), 0.2f, 0.28f, new Color(ink.r, ink.g, ink.b, 0.75f));
        Part(r, "Trait", new Vector2(0.22f, 0.008f), new Vector2(0.09f, 0.072f), new Color(ink.r, ink.g, ink.b, 0.45f), -0.010f, 9);
        Word(r, "Mot", ShortLabel(acceptedType), new Vector2(0.40f, 0.12f), new Vector2(0.09f, -0.025f), 0.2f, 0.55f, ink);
    }

    public void Flash(bool good)
    {
        flashGood = good;
        flashUntil = Time.time + 0.8f;
    }

    void UpdateFeedback()
    {
        if (srGlow == null) return;

        int state = 0; // 0 neutre, 1 bon, 2 mauvais
        if (Time.time < flashUntil) state = flashGood ? 1 : 2;
        else if (player != null)
        {
            if (Current == this)
            {
                bool any = false;
                foreach (WasteItem w in player.Bag)
                    if (w != null && w.type == acceptedType) { any = true; break; }
                state = any ? 1 : 2;
            }
            if (state == 0)
            {
                WasteItem h = player.Held;
                if (h != null && !h.sorted && binBounds.SqrDistance(h.transform.position) < 1.44f)
                    state = h.type == acceptedType ? 1 : 2;
            }
        }

        Color target = new Color(1f, 1f, 1f, 0f);
        if (state == 1) target = new Color(0.25f, 1f, 0.35f, 1f);
        else if (state == 2) target = new Color(1f, 0.25f, 0.2f, 1f);

        if (state != 0)
            target.a = Time.time < flashUntil ? 0.95f : 0.50f + 0.30f * Mathf.Sin(Time.time * 7f);

        Color cur = srGlow.color;
        cur = Color.Lerp(cur, target, Mathf.Clamp01(12f * Time.deltaTime));
        if (state == 0) cur.a = Mathf.Lerp(cur.a, 0f, Mathf.Clamp01(12f * Time.deltaTime));
        srGlow.color = cur;
        glowA = cur.a;
    }

    void LateUpdate()
    {
        if (signTf == null) return;
        UpdateFeedback();
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector3 toCam = cam.transform.position - binBounds.center;
        float dist = new Vector2(toCam.x, toCam.z).magnitude;
        toCam.y = 0f;
        if (toCam.sqrMagnitude < 0.0001f) return;
        toCam.Normalize();

        float tx = Mathf.Abs(toCam.x) > 0.0001f ? binBounds.extents.x / Mathf.Abs(toCam.x) : float.MaxValue;
        float tz = Mathf.Abs(toCam.z) > 0.0001f ? binBounds.extents.z / Mathf.Abs(toCam.z) : float.MaxValue;
        float t = Mathf.Min(tx, tz);

        Vector3 pos = binBounds.center + toCam * (t + signOffset);
        pos.y = binBounds.min.y + binBounds.size.y * signHeightRatio;

        signTf.position = pos;
        signTf.rotation = Quaternion.LookRotation(-toCam, Vector3.up);

        float grow = Mathf.Clamp(dist / 4f, 1f, maxSignGrow);
        signTf.localScale = Vector3.one * (grow * (signSize.x / 0.55f) * 0.7f * (1f + 0.07f * glowA));
    }

    void BuildZone()
    {
        GameObject z = new GameObject("ZoneDepot");
        z.transform.SetParent(transform, true);
        z.transform.position = new Vector3(binBounds.center.x, binBounds.max.y, binBounds.center.z);
        z.transform.rotation = Quaternion.identity;

        Vector3 s = z.transform.lossyScale;
        BoxCollider col = z.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(
            binBounds.size.x * zoneWidthFactor / Mathf.Max(0.0001f, s.x),
            zoneHeight / Mathf.Max(0.0001f, s.y),
            binBounds.size.z * zoneWidthFactor / Mathf.Max(0.0001f, s.z));

        BinTrigger bt = z.AddComponent<BinTrigger>();
        bt.bin = this;
    }

    bool IsFacing(out float dist)
    {
        dist = 0f;

        Bounds b = binBounds;
        b.Expand(new Vector3(sideMargin * 2f, 0f, sideMargin * 2f));

        Vector3 o = cam.transform.position;
        o.y = b.center.y;

        Vector3 d = cam.transform.forward;
        d.y = 0f;
        if (d.sqrMagnitude < 0.001f) return false;
        d.Normalize();

        float t;
        if (!b.IntersectRay(new Ray(o, d), out t)) return false;

        dist = t;
        return t <= reach;
    }

    void Update()
    {
        if (player == null || cam == null) return;

        float d = 0f;
        bool facing = player.Bag.Count > 0 && IsFacing(out d);

        if (facing)
        {
            if (stamp != Time.frameCount)
            {
                stamp = Time.frameCount;
                Current = this;
                currentDist = d;
            }
            else if (d < currentDist)
            {
                Current = this;
                currentDist = d;
            }
        }
        else if (Current == this)
        {
            Current = null;
        }

        if (facing && Current == this && Input.GetKeyDown(sortKey))
            Deposit();
    }

    void Deposit()
    {
        Debug.Log("Deposit appelé sur " + name + " | sac " + player.Bag.Count);

        List<WasteItem> good = new List<WasteItem>();
        foreach (WasteItem w in player.Bag)
            if (w.type == acceptedType) good.Add(w);

        if (good.Count == 0)
        {
            Wrong++;
            SoundFX.Wrong(); AudioGuide.PlayWrong();
            Flash(false);
            SortPanel.ShowWrong(player.Held, acceptedType, player.Bag.Count, player.BagSize);
            return;
        }

        string what = good.Count == 1
            ? "<b>" + good[0].displayName + "</b>"
            : "<b>" + good.Count + " déchets</b>";

        foreach (WasteItem w in good)
        {
            w.sorted = true;
            player.RemoveFromBag(w);
            Destroy(w.gameObject);
            Correct++; AudioGuide.Play("guide_04_tri", () => QuizPanel.Trigger("Q2"));
        }

        Flash(true);
        SoundFX.Correct();
        SortPanel.ShowCorrect(what, acceptedType, player.Bag.Count, player.BagSize);
    }

    public void OnItemEntered(WasteItem w)
    {
        if (w == null || w.sorted) return;

        Debug.Log("Déchet entré dans " + name + " : " + w.displayName + " (" + w.type + ")");

        float until;
        if (rejected.TryGetValue(w, out until) && Time.time < until) return;

        SoundFX.BinHit();

        int bagCount = player != null ? player.Bag.Count : 0;
        int bagSize = player != null ? player.BagSize : 0;

        if (w.type == acceptedType)
        {
            w.sorted = true;
            Correct++; AudioGuide.Play("guide_04_tri", () => QuizPanel.Trigger("Q2"));
            Flash(true);
            SoundFX.Correct();
            SortPanel.ShowCorrect("<b>" + w.displayName + "</b>", acceptedType, bagCount, bagSize);
            Destroy(w.gameObject);
        }
        else
        {
            Wrong++;
            SoundFX.Wrong(); AudioGuide.PlayWrong();
            Flash(false);
            rejected[w] = Time.time + 1.2f;

            Rigidbody rb = w.GetComponent<Rigidbody>();
            if (rb != null)
            {
                Vector3 away = w.transform.position - binBounds.center;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.back;
                away.Normalize();
                rb.linearVelocity = away * rejectSpeed + Vector3.up * (rejectSpeed + 0.5f);
            }

            SortPanel.ShowWrong(w, acceptedType, bagCount, bagSize);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Bounds b = Application.isPlaying ? binBounds : new Bounds(transform.position + Vector3.up * 0.5f, Vector3.one);
        Gizmos.DrawWireCube(b.center, b.size);
    }
}