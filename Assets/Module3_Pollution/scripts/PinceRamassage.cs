using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Pince de ramassage tenue à la main DROITE (grip). Quand on la tient, la gâchette du contrôleur droit
/// ferme les mâchoires (Jaw_L et Jaw_R de Pince_Ramassage.fbx). La main gauche ne peut pas la prendre.
/// Le sens de fermeture des mâchoires est détecté automatiquement (case "Inverser" si c'est faux).
/// À mettre sur l'objet "enveloppe" de la pince (avec XRGrabInteractable).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class PinceRamassage : MonoBehaviour
{
    [Header("Entrée (contrôleur droit)")]
    public InputActionProperty trigger = new InputActionProperty(
        new InputAction("Gâchette pince", InputActionType.Value, "<XRController>{RightHand}/{Trigger}"));

    [Tooltip("Coché : un appui sur la gâchette ferme la pince (elle reste fermée), un 2e appui l'ouvre. Décoché : il faut garder la gâchette appuyée.")]
    public bool toggleMode = true;

    [Header("Mâchoires")]
    [Tooltip("Angle (degrés) de fermeture de chaque mâchoire quand la gâchette est à fond.")]
    public float closeAngle = 14f;
    [Tooltip("Vitesse de la fermeture / ouverture.")]
    public float speed = 10f;
    [Tooltip("Coche si les mâchoires s'ouvrent au lieu de se fermer.")]
    public bool invertJaws = false;

    [Header("Ramassage des déchets")]
    [Tooltip("Distance max (m) entre le bout de la pince et le déchet pour l'attraper.")]
    public float grabRadius = 0.35f;
    [Tooltip("La pince attrape quand la fermeture dépasse cette valeur.")]
    public float grabClosure = 0.6f;
    [Tooltip("La pince relâche quand la fermeture redescend sous cette valeur.")]
    public float openThreshold = 0.5f;

    [Tooltip("Taille du déchet pendant qu'il est tenu par la pince (1 = taille normale).")]
    [Range(0.1f, 1f)] public float heldScale = 0.35f;

    /// <summary>Déchet actuellement tenu au bout de la pince (ou null).</summary>
    public WasteItem Carried { get { return carried; } }

    /// <summary>0 = mâchoires ouvertes, 1 = fermées.</summary>
    public float Closure { get; private set; }
    public bool IsHeld { get { return holder != null; } }

    XRGrabInteractable grab;
    IXRSelectInteractor holder;
    Transform jawL, jawR;
    Quaternion restL, restR;
    float signL = 1f, signR = 1f;

    Transform tip;
    WasteItem carried;
    Transform carriedOldParent;
    Vector3 carriedOldScale;
    Rigidbody carriedBody;
    Collider[] carriedColliders;
    bool armed = true;

    // Collisions : la pince tenue ne pousse pas les déchets (Trigger) + récupération si elle tombe à l'eau.
    Collider[] ownColliders;
    Rigidbody ownBody;
    Vector3 startPos;
    Quaternion startRot;
    Vector3 carriedPickPos;
    readonly System.Collections.Generic.List<WasteItem> dropped = new System.Collections.Generic.List<WasteItem>();
    readonly System.Collections.Generic.List<Vector3> droppedHome = new System.Collections.Generic.List<Vector3>();
    const float fallLimitY = -2f;
    bool latched;
    bool wasPressed;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        ownColliders = GetComponents<Collider>();
        ownBody = GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(OnSelectEntered);
        grab.selectExited.AddListener(OnSelectExited);
        if (trigger.action != null) trigger.action.Enable();
    }

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnSelectEntered);
        grab.selectExited.RemoveListener(OnSelectExited);
        if (trigger.action != null) trigger.action.Disable();
    }

    void Start()
    {
        startPos = transform.position;
        startRot = transform.rotation;
        tip = FindDeep(transform, "ANC_Tip");
        if (tip == null)
        {
            Debug.LogWarning("[PinceRamassage] ANC_Tip introuvable : on utilise le centre des mâchoires.");
            tip = transform;
        }
        jawL = FindDeep(transform, "Jaw_L");
        jawR = FindDeep(transform, "Jaw_R");
        if (jawL == null || jawR == null)
        {
            Debug.LogWarning("[PinceRamassage] Jaw_L / Jaw_R introuvables sous " + name);
            return;
        }
        restL = jawL.localRotation;
        restR = jawR.localRotation;
        signL = ClosingSign(jawL);
        signR = ClosingSign(jawR);
        Debug.Log("[PinceRamassage] Sens de fermeture détecté : L=" + signL + " R=" + signR);
    }

    // Quel sens (autour de l'axe Y local de la mâchoire) rapproche la mâchoire de l'axe central de la pince ?
    float ClosingSign(Transform jaw)
    {
        var r = jaw.GetComponent<Renderer>();
        if (r == null) return 1f;

        float before = Mathf.Abs(transform.InverseTransformPoint(r.bounds.center).x);
        Quaternion q = jaw.localRotation;
        jaw.localRotation = q * Quaternion.Euler(0f, 5f, 0f);
        float after = Mathf.Abs(transform.InverseTransformPoint(r.bounds.center).x);
        jaw.localRotation = q;
        return after < before ? 1f : -1f;
    }

    void OnSelectEntered(SelectEnterEventArgs args)
    {
        // Un socket (rangement) n'est pas une main : on le laisse garder la pince.
        if (args.interactorObject is XRSocketInteractor) return;
        // Seule la main droite peut tenir la pince.
        if (args.interactorObject.handedness != InteractorHandedness.Right)
        {
            Debug.Log("[PinceRamassage] La pince se tient à la main DROITE : prise refusée.");
            grab.interactionManager.SelectExit(args.interactorObject, grab);
            return;
        }
        holder = args.interactorObject;
        SetOwnTrigger(true);
        Debug.Log("[PinceRamassage] Pince prise en main droite");
    }

    void OnSelectExited(SelectExitEventArgs args)
    {
        if (holder == null || args.interactorObject != holder) return;
        holder = null;
        SetOwnTrigger(false);
        latched = false;
        if (carried != null) DropCarried();
        Debug.Log("[PinceRamassage] Pince lâchée");
    }

    void Update()
    {
        float target = 0f;
        if (holder != null && trigger.action != null)
        {
            float v = Mathf.Clamp01(trigger.action.ReadValue<float>());
            if (toggleMode)
            {
                bool pressed = v > 0.5f;
                if (pressed && !wasPressed) latched = !latched;
                wasPressed = pressed;
                target = latched ? 1f : 0f;
            }
            else target = v;
        }
        else wasPressed = false;

        Closure = Mathf.MoveTowards(Closure, target, speed * Time.deltaTime);

        UpdatePickup();
        CheckFalls();

        if (jawL == null || jawR == null) return;
        float a = closeAngle * Closure * (invertJaws ? -1f : 1f);
        jawL.localRotation = restL * Quaternion.Euler(0f, a * signL, 0f);
        jawR.localRotation = restR * Quaternion.Euler(0f, a * signR, 0f);
    }

    // ---------- Ramassage ----------

    void UpdatePickup()
    {
        if (holder == null) return;

        if (Closure < 0.3f) armed = true;

        if (carried == null)
        {
            if (armed && Closure >= grabClosure)
            {
                armed = false; // il faudra rouvrir la pince avant un nouvel essai
                WasteItem w = FindNearestWaste();
                if (w != null) PickUp(w);
                else Debug.Log("[PinceRamassage] Rien attrapé : déchet le plus proche à " + NearestDistance().ToString("F2") + " m (rayon " + grabRadius + " m)");
            }
        }
        else if (Closure <= openThreshold)
        {
            ReleaseCarried();
        }
    }

    WasteItem FindNearestWaste()
    {
        WasteItem best = null;
        float bestD = grabRadius;
        foreach (WasteItem w in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
        {
            if (w == null || !w.gameObject.activeInHierarchy) continue;
            if (w.sorted || w.inSea) continue; // seulement les déchets de la plage
            float d = Vector3.Distance(tip.position, CenterOf(w.gameObject));
            if (d < bestD) { bestD = d; best = w; }
        }
        return best;
    }

    float NearestDistance()
    {
        float best = float.MaxValue;
        foreach (WasteItem w in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
        {
            if (w == null || !w.gameObject.activeInHierarchy || w.sorted || w.inSea) continue;
            best = Mathf.Min(best, Vector3.Distance(tip.position, CenterOf(w.gameObject)));
        }
        return best;
    }

    void PickUp(WasteItem w)
    {
        carried = w;
        carriedOldParent = w.transform.parent;
        carriedBody = w.GetComponent<Rigidbody>();
        carriedColliders = w.GetComponentsInChildren<Collider>();

        if (carriedBody != null)
        {
            carriedBody.linearVelocity = Vector3.zero;
            carriedBody.angularVelocity = Vector3.zero;
            carriedBody.isKinematic = true;
        }
        foreach (Collider c in carriedColliders) c.enabled = false;

        carriedPickPos = w.transform.position;
        carriedOldScale = w.transform.localScale;
        w.transform.localScale = carriedOldScale * heldScale;
        w.transform.position += tip.position - CenterOf(w.gameObject);
        w.transform.SetParent(tip, true);
        Debug.Log("[PinceRamassage] Déchet attrapé : " + w.displayName);
    }

    void ReleaseCarried()
    {
        WasteItem w = carried;
        Vector3 pos = CenterOf(w.gameObject);

        // On rend d'abord au déchet sa taille normale.
        w.transform.SetParent(carriedOldParent, true);
        w.transform.localScale = carriedOldScale;

        if (SacCollecte.Instance != null && SacCollecte.Instance.TryAdd(w, pos))
        {
            if (carriedColliders != null)
                foreach (Collider c in carriedColliders) if (c != null) c.enabled = true;
            if (carriedBody != null) carriedBody.isKinematic = false;
            Debug.Log("[PinceRamassage] Déchet mis dans le sac : " + w.displayName);
            carried = null; carriedBody = null; carriedColliders = null;
            return;
        }
        DropCarried();
    }

    void DropCarried()
    {
        WasteItem w = carried;
        carried = null;
        if (w == null) return;

        w.transform.SetParent(carriedOldParent, true);
        w.transform.localScale = carriedOldScale;
        if (carriedColliders != null)
            foreach (Collider c in carriedColliders) if (c != null) c.enabled = true;
        if (carriedBody != null) carriedBody.isKinematic = false;
        carriedBody = null; carriedColliders = null;
        dropped.Add(w); droppedHome.Add(carriedPickPos);
        Debug.Log("[PinceRamassage] Déchet lâché : " + w.displayName);
    }

    void SetOwnTrigger(bool on)
    {
        foreach (Collider c in ownColliders) if (c != null) c.isTrigger = on;
    }

    // Si la pince ou un déchet lâché tombe sous le niveau de la mer, on le remet à sa place d'origine.
    void CheckFalls()
    {
        if (holder == null && transform.position.y < fallLimitY)
        {
            if (ownBody != null) { ownBody.linearVelocity = Vector3.zero; ownBody.angularVelocity = Vector3.zero; }
            transform.SetPositionAndRotation(startPos, startRot);
            Debug.Log("[PinceRamassage] Pince tombée à l'eau : remise à sa place de départ.");
        }
        for (int i = dropped.Count - 1; i >= 0; i--)
        {
            WasteItem w = dropped[i];
            if (w == null || w.sorted || !w.gameObject.activeInHierarchy) { dropped.RemoveAt(i); droppedHome.RemoveAt(i); continue; }
            if (w.transform.position.y < fallLimitY)
            {
                var rb = w.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                w.transform.position = droppedHome[i];
                Debug.Log("[PinceRamassage] Déchet tombé à l'eau : remis à sa place d'origine.");
            }
        }
    }

    public static Vector3 CenterOf(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return g.transform.position;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b.center;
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
