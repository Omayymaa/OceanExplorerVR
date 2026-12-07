using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Sac de collecte tenu à la main GAUCHE (grip). La main droite ne peut pas le prendre.
/// Il se remplit quand la pince lâche un déchet au-dessus de son ouverture (capacité limitée).
/// À mettre sur l'objet "enveloppe" du sac (avec XRGrabInteractable).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class SacCollecte : MonoBehaviour
{
    public static SacCollecte Instance;

    [Header("Capacité")]
    public int capacity = 6;

    [Header("Ouverture du sac (zone où on peut lâcher un déchet)")]
    [Tooltip("Rayon horizontal (m) autour de l'ouverture.")]
    public float acceptRadius = 0.25f;
    [Tooltip("Hauteur max (m) au-dessus de l'ouverture.")]
    public float acceptHeightAbove = 0.35f;
    [Tooltip("Hauteur max (m) en dessous de l'ouverture.")]
    public float acceptHeightBelow = 0.15f;

    [Header("Vidage dans les bacs")]
    [Tooltip("Angle d'inclinaison (degrés) à partir duquel le sac se vide (180 = ouverture vers le bas).")]
    public float pourTilt = 60f;
    [Tooltip("Temps (s) entre deux déchets qui sortent.")]
    public float pourInterval = 0.35f;
    [Tooltip("Marge horizontale (m) autour du bac.")]
    public float binReach = 0.6f;
    [Tooltip("Hauteur max (m) de l'ouverture au-dessus du bac.")]
    public float binHeight = 1.5f;
    [Tooltip("Vidage : l'ouverture peut descendre jusqu'à ce nombre de mètres SOUS le bord du bac (plus bas = vidage moins haut).")]
    public float binMinBelow = 0.6f;
    [Tooltip("Vidage : hauteur max (m) de l'ouverture AU-DESSUS du bord du bac (remplace binHeight).")]
    public float binMaxAbove = 0.9f;

    [Tooltip("Coché : la gâchette de la main gauche vide aussi le sac quand il est au-dessus d'un bac (sans avoir à le pencher).")]
    public bool pourWithTrigger = true;
    public InputActionProperty leftTrigger = new InputActionProperty(
        new InputAction("Gâchette sac", InputActionType.Value, "<XRController>{LeftHand}/{Trigger}"));

    public bool IsHeld { get { return holder != null; } }
    public int Count { get { return contents.Count; } }
    public bool IsFull { get { return contents.Count >= capacity; } }
    public IReadOnlyList<WasteItem> Contents { get { return contents; } }

    XRGrabInteractable grab;
    IXRSelectInteractor holder;
    Transform mouth;
    Transform fill;
    Vector3 fillFullScale;
    readonly List<WasteItem> contents = new List<WasteItem>();

    // Collisions : le sac tenu ne pousse pas les déchets (Trigger) + récupération s'il tombe à l'eau.
    Collider[] ownColliders;
    Rigidbody ownBody;
    Vector3 startPos;
    Quaternion startRot;
    const float fallLimitY = -2f;
    SortingBin[] bins;
    float nextPour;
    float hintUntil;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        ownColliders = GetComponents<Collider>();
        ownBody = GetComponent<Rigidbody>();
        Instance = this;
    }

    void Start()
    {
        startPos = transform.position;
        startRot = transform.rotation;
        mouth = FindDeep(transform, "ANC_Mouth");
        if (mouth == null) Debug.LogWarning("[SacCollecte] ANC_Mouth introuvable : ouverture estimée.");

        fill = FindDeep(transform, "Bag_Fill");
        if (fill != null) fillFullScale = fill.localScale;
        UpdateFill();
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(OnSelectEntered);
        grab.selectExited.AddListener(OnSelectExited);
        if (leftTrigger.action != null) leftTrigger.action.Enable();
    }

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnSelectEntered);
        grab.selectExited.RemoveListener(OnSelectExited);
        if (leftTrigger.action != null) leftTrigger.action.Disable();
    }

    void OnSelectEntered(SelectEnterEventArgs args)
    {
        // Seule la main gauche peut tenir le sac.
        if (args.interactorObject.handedness != InteractorHandedness.Left)
        {
            Debug.Log("[SacCollecte] Le sac se tient à la main GAUCHE : prise refusée.");
            grab.interactionManager.SelectExit(args.interactorObject, grab);
            return;
        }
        holder = args.interactorObject;
        SetOwnTrigger(true);
        Debug.Log("[SacCollecte] Sac pris en main gauche");
    }

    void OnSelectExited(SelectExitEventArgs args)
    {
        if (holder == null || args.interactorObject != holder) return;
        holder = null;
        SetOwnTrigger(false);
        Debug.Log("[SacCollecte] Sac lâché");
    }

    void SetOwnTrigger(bool on)
    {
        foreach (Collider c in ownColliders) if (c != null) c.isTrigger = on;
    }

    void Update()
    {
        if (holder == null && transform.position.y < fallLimitY)
        {
            if (ownBody != null) { ownBody.linearVelocity = Vector3.zero; ownBody.angularVelocity = Vector3.zero; }
            transform.SetPositionAndRotation(startPos, startRot);
            Debug.Log("[SacCollecte] Sac tombé à l'eau : remis à sa place de départ.");
        }

        UpdatePour();
    }

    // ---------- Vidage dans les bacs ----------

    void UpdatePour()
    {
        if (holder == null || contents.Count == 0) return;
        bool tilted = Vector3.Angle(transform.up, Vector3.up) >= pourTilt;
        bool trig = pourWithTrigger && leftTrigger.action != null && leftTrigger.action.ReadValue<float>() > 0.5f;
        if (!tilted && !trig) return;

        SortingBin bin = BinUnderMouth();
        if (bin == null)
        {
            if (Time.time >= hintUntil)
            {
                HUDMessage.ShowTimed("Place le sac au-dessus d'un bac pour le vider", 2f);
                hintUntil = Time.time + 3f;
            }
            return;
        }

        // Seuls les déchets du BON type sortent ; les autres restent dans le sac.
        int idx = IndexOfType(bin.acceptedType);
        if (idx < 0)
        {
            AudioGuide.PlayWrong();
            if (Time.time >= hintUntil)
            {
                HUDMessage.ShowTimed("Aucun déchet de ce type dans le sac : essaie un autre bac", 2.5f);
                hintUntil = Time.time + 3f;
            }
            return;
        }

        if (Time.time < nextPour) return;
        nextPour = Time.time + pourInterval;
        PourOne(bin, idx);
    }

    SortingBin BinUnderMouth()
    {
        if (bins == null || bins.Length == 0)
            bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);

        Vector3 m = MouthPosition();
        SortingBin best = null;
        float bestD = float.MaxValue;
        foreach (SortingBin b in bins)
        {
            if (b == null) continue;
            Renderer[] rs = b.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds bb = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);

            if (m.x < bb.min.x - binReach || m.x > bb.max.x + binReach) continue;
            if (m.z < bb.min.z - binReach || m.z > bb.max.z + binReach) continue;
            if (m.y < bb.max.y - binMinBelow || m.y > bb.max.y + binMaxAbove) continue;

            float d = Vector2.Distance(new Vector2(m.x, m.z), new Vector2(bb.center.x, bb.center.z));
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    int IndexOfType(WasteType t)
    {
        for (int i = contents.Count - 1; i >= 0; i--)
            if (contents[i] != null && contents[i].type == t) return i;
        return -1;
    }

    void PourOne(SortingBin bin, int idx)
    {
        WasteItem w = contents[idx];
        contents.RemoveAt(idx);
        if (w == null) { UpdateFill(); return; }

        w.transform.SetParent(null, true);
        w.transform.position = MouthPosition() + Random.insideUnitSphere * 0.03f;
        w.transform.rotation = Random.rotation;
        w.gameObject.SetActive(true);

        foreach (Collider c in w.GetComponentsInChildren<Collider>()) c.enabled = true;
        Rigidbody rb = w.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.down * 0.5f;
            rb.angularVelocity = Random.insideUnitSphere;
        }

        UpdateFill();
        Debug.Log("[SacCollecte] Déchet versé au-dessus de " + bin.name + " : " + w.displayName + " (reste " + contents.Count + ")");
        if (contents.Count == 0) HUDMessage.ShowTimed("Sac vide", 2f);
    }

    Vector3 MouthPosition()
    {
        if (mouth != null) return mouth.position;
        return transform.position + transform.up * (0.74f * transform.lossyScale.y);
    }

    /// <summary>Le point (monde) est-il au-dessus de l'ouverture du sac ?</summary>
    public bool IsOverMouth(Vector3 worldPos)
    {
        Vector3 d = worldPos - MouthPosition();
        float h = Vector3.Dot(d, transform.up);
        Vector3 flat = d - transform.up * h;
        return flat.magnitude <= acceptRadius && h <= acceptHeightAbove && h >= -acceptHeightBelow;
    }

    /// <summary>Essaie de ranger un déchet dans le sac. Retourne true s'il est accepté.</summary>
    public bool TryAdd(WasteItem w, Vector3 worldPos)
    {
        if (!IsOverMouth(worldPos)) return false;

        if (IsFull)
        {
            HUDMessage.Secondary("Sac plein (" + contents.Count + "/" + capacity + ") : va le vider dans les bacs", 3f);
            Debug.Log("[SacCollecte] Sac plein : déchet refusé.");
            return false;
        }

        contents.Add(w);
        w.transform.SetParent(transform, true);
        w.gameObject.SetActive(false);
        UpdateFill();

        AudioGuide.Play(IsFull ? "guide_03_sac_plein" : "guide_02_premier_dechet", () => QuizPanel.Trigger("Q1"));
        HUDMessage.Secondary("Sac " + contents.Count + "/" + capacity, 2f);
        Debug.Log("[SacCollecte] Déchet ajouté : " + w.displayName + " (" + contents.Count + "/" + capacity + ")");
        return true;
    }

    /// <summary>Retire et renvoie tous les déchets du sac (pour l'étape de vidage).</summary>
    public List<WasteItem> TakeAll()
    {
        var all = new List<WasteItem>(contents);
        contents.Clear();
        UpdateFill();
        return all;
    }

    void UpdateFill()
    {
        if (fill == null) return;
        float k = capacity > 0 ? (float)contents.Count / capacity : 0f;
        fill.gameObject.SetActive(contents.Count > 0);
        fill.localScale = new Vector3(fillFullScale.x, fillFullScale.y * Mathf.Max(0.05f, k), fillFullScale.z);
    }

    static Transform FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        foreach (Transform c in root)
        {
            var f = FindDeep(c, n);
            if (f != null) return f;
        }
        return null;
    }
}
