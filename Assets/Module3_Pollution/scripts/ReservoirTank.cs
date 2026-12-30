using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Étape 5 : le réservoir détachable du bateau.
/// - Posé dans son Socket (XRSocketInteractor) sur ANC_ReservoirSlot.
/// - Le skimmer le remplit automatiquement quand son filet passe au-dessus de l'ouverture (voir SkimmerTool).
/// - On ne peut le sortir de son Socket (G) que lorsque le bateau est au quai ; en mer il reste verrouillé.
/// - Rapporté près du Socket, il s'y refixe tout seul (choix A : manuel).
/// - Les déchets sont gardés dans 'contents' pour le vidage dans les bacs (étape 6).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class ReservoirTank : MonoBehaviour
{
    public static ReservoirTank Instance;

    [Tooltip("Le Socket du bateau (rempli par l'outil d'installation).")]
    public XRSocketInteractor socket;
    [Tooltip("Taille (Scale) du réservoir quand il est dans son Socket sur le bateau.")]
    public float restScale = 0.9f;
    [Tooltip("Taille (Scale) du réservoir quand une main le tient.")]
    public float heldScale = 0.1f;
    [Header("Vidage dans les bacs (réservoir porté et incliné)")]
    [Tooltip("Angle d'inclinaison (degrés) à partir duquel le réservoir se vide.")]
    public float pourTilt = 60f;
    [Tooltip("Délai (s) entre deux déchets versés.")]
    public float pourInterval = 0.5f;
    [Tooltip("Distance horizontale (m) autour du bac où le bec est accepté.")]
    public float binReach = 0.6f;
    [Tooltip("Le bec peut descendre jusqu'à ce nombre de mètres SOUS le bord du bac.")]
    public float binMinBelow = 0.6f;
    [Tooltip("Le bec peut monter jusqu'à ce nombre de mètres AU-DESSUS du bord du bac.")]
    public float binMaxAbove = 0.9f;

    [Tooltip("Rayon (m) autour de l'ouverture dans lequel le filet du skimmer peut se vider.")]
    public float openingRadius = 0.9f;

    public readonly List<WasteItem> contents = new List<WasteItem>();
    public int Count { get { return contents.Count; } }
    public bool IsFull { get { return MarineStats.Full; } }
    public bool IsInSocket { get { return grab != null && grab.firstInteractorSelecting is XRSocketInteractor; } }
    public bool IsHeld { get { return grab != null && grab.isSelected && !IsInSocket; } }

    XRGrabInteractable grab;
    Transform opening;       // ANC_FillVolume du modèle
    Transform indicator;     // Reservoir_FillIndicator
    Vector3 indicatorBottom, indicatorTop;   // positions locales (parent de l'indicateur)
    float nextLockMsg;
    float nextDiag;
    Transform spout;           // ANC_Spout du modèle (bec verseur)
    SortingBin[] bins;
    float nextPour, hintUntil;
    BoatBoarding boarding;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    Transform restParent;
    Vector3 restLocalPos;
    Quaternion restLocalRot;

    void Awake()
    {
        Instance = this;
        restParent = transform.parent;
        restLocalPos = transform.localPosition;
        restLocalRot = transform.localRotation;
        grab = GetComponent<XRGrabInteractable>();
        transform.localScale = Vector3.one * restScale;   // taille au repos (avant la prise)
        grab.selectEntered.AddListener(OnSelectEnteringScale);
        grab.trackScale = false;   // sinon XRI remet la taille d'origine à chaque image pendant la prise
        if (socket != null) socket.startingSelectedInteractable = null;   // remplacé par SnapToSocket (le bateau est caché au départ)
        grab.farAttachMode = InteractableFarAttachMode.Near;   // pris de loin : il vient se coller à la main
        grab.selectFilters.Add(new XRSelectFilterDelegate(CanSelect));
        grab.hoverFilters.Add(new XRHoverFilterDelegate(CanHover));
        grab.hoverEntered.AddListener(e => Debug.Log("[ReservoirTank] SURVOL par " + e.interactorObject.transform.name));
        opening = FindDeep(transform, "ANC_FillVolume");
        spout = FindDeep(transform, "ANC_Spout");
        MakeCarryPoint();
        SetupIndicator();
    }

    bool reselecting;

    /// <summary>
    /// Pris par une main : taille 'heldScale' ; repris par le Socket : taille 'restScale'.
    /// XRI calcule le décalage main/réservoir au moment de la prise (avec l'ancienne taille) : après un changement de taille,
    /// on relâche puis on reprend la poignée avec la même main pour que le décalage soit recalculé à la nouvelle taille.
    /// </summary>
    void OnSelectEnteringScale(SelectEnterEventArgs e)
    {
        bool bySocket = e.interactorObject is XRSocketInteractor;
        if (!bySocket && contents.Count > 0) AudioGuide.Play("guide_12b_prise_reservoir");   // première prise : consigne de vidage (une seule fois)
        Vector3 target = Vector3.one * (bySocket ? restScale : heldScale);
        if ((transform.localScale - target).sqrMagnitude < 1e-6f) return;   // déjà à la bonne taille
        transform.localScale = target;
        if (!bySocket && !reselecting) StartCoroutine(Reselect(e.interactorObject));
    }

    IEnumerator Reselect(IXRSelectInteractor hand)
    {
        reselecting = true;
        XRInteractionManager mgr = grab.interactionManager;
        if (mgr != null && hand != null)
        {
            mgr.SelectExit(hand, (IXRSelectInteractable)grab);
            yield return null;
            if (!grab.isSelected) mgr.SelectEnter(hand, (IXRSelectInteractable)grab);
        }
        reselecting = false;
    }

    void OnEnable()
    {
        // Le bateau est caché au départ puis apparaît : le Socket ne peut pas le saisir tout seul à ce moment-là.
        // À chaque activation, on remet le réservoir à sa place et on le fait saisir par le Socket.
        StartCoroutine(SnapToSocket());
    }

    IEnumerator SnapToSocket()
    {
        PlaceAtRest();
        yield return null;
        yield return null;
        if (socket != null && !IsInSocket && !grab.isSelected && socket.interactionManager != null)
        {
            PlaceAtRest();
            socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)grab);
            Debug.Log("[ReservoirTank] Réservoir fixé dans son Socket");
        }
    }

    void PlaceAtRest()
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        transform.SetParent(restParent, false);
        transform.localPosition = restLocalPos;
        transform.localRotation = restLocalRot;
    }

    void Start()
    {
        boarding = FindAnyObjectByType<BoatBoarding>();

        // Le réservoir (Rigidbody enfant du bateau) ne doit jamais pousser la coque.
        BoatController boat = BoatController.Instance;
        if (boat != null)
            foreach (Collider bc in boat.GetComponentsInChildren<Collider>(true))
                foreach (Collider oc in GetComponentsInChildren<Collider>())
                    if (bc != null && oc != null && oc != bc) Physics.IgnoreCollision(oc, bc, true);

        UpdateIndicator();
    }

    /// <summary>
    /// On porte le réservoir par le bout de sa sangle (ANC_Handle_L du modèle), comme une valise : la manette tient l'extrémité
    /// et la caisse reste devant elle, le bec verseur (ANC_Spout) étant à l'autre bout.
    /// </summary>
    void MakeCarryPoint()
    {
        Transform ap = FindDeep(transform, "ANC_Handle_L");
        if (ap == null)
        {
            // Secours : l'ancienne méthode (centre de la poignée) si l'ancre n'existe pas dans le modèle.
            Transform handle = FindDeep(transform, "Reservoir_Handle");
            Renderer hr = handle != null ? handle.GetComponentInChildren<Renderer>() : null;
            if (hr == null) return;
            GameObject g = new GameObject("AttachPoint (réservoir)");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = transform.InverseTransformPoint(hr.bounds.center);
            g.transform.localRotation = Quaternion.identity;
            ap = g.transform;
        }
        grab.attachTransform = ap;
        grab.useDynamicAttach = false;

        // Le Socket aligne le POINT DE PRISE du réservoir sur lui-même : on le place sur ce point, en position de repos.
        if (socket != null)
        {
            socket.transform.position = ap.position;
            socket.transform.rotation = ap.rotation;
        }
    }

    static Transform FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        foreach (Transform c in root)
        {
            Transform r = FindDeep(c, n);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>Centre de l'ouverture du réservoir (où l'on verse les déchets).</summary>
    public Vector3 OpeningPosition
    {
        get
        {
            if (opening != null) return opening.position;
            Collider c = GetComponentInChildren<Collider>();
            return c != null ? c.bounds.center + Vector3.up * c.bounds.extents.y : transform.position;
        }
    }

    /// <summary>Vrai quand le bateau est assez près du quai pour sortir le réservoir.</summary>
    public bool BoatDocked
    {
        get
        {
            if (boarding == null) return true;
            if (boarding.exitPoint == null || boarding.seatAnchor == null) return true;
            Vector3 a = boarding.seatAnchor.position, b = boarding.exitPoint.position;
            a.y = b.y = 0f;
            return Vector3.Distance(a, b) <= boarding.exitRadius;
        }
    }

    /// <summary>Vrai si le réservoir est tenu à la main par un autre interacteur que celui-ci.</summary>
    bool HeldByAnother(IXRSelectInteractor interactor)
    {
        if (grab == null || !grab.isSelected || IsInSocket) return false;
        if (interactor == null) return true;
        for (int i = 0; i < grab.interactorsSelecting.Count; i++)
            if (grab.interactorsSelecting[i] == interactor) return false;
        return true;
    }

    /// <summary>Tenu par une main : l'autre main ne le survole plus, son rayon reste libre (poignées de descente, skimmer...).</summary>
    bool CanHover(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        if (interactor is XRSocketInteractor) return true;
        return !HeldByAnother(interactor as IXRSelectInteractor);
    }

    bool CanSelect(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        // DIAGNOSTIC TEMPORAIRE
        if (Time.time >= nextDiag) { nextDiag = Time.time + 1f; Debug.Log("[ReservoirTank] CanSelect par " + ((Component)interactor).name + " | aBord=" + (boarding != null && boarding.IsAboard) + " | dansSocket=" + IsInSocket + " | bateauAuQuai=" + BoatDocked); }
        if (interactor is XRSocketInteractor) return true;   // le Socket peut toujours le reprendre
        if (HeldByAnother(interactor as IXRSelectInteractor)) return false;   // déjà tenu par l'autre main
        if (IsInSocket && !BoatDocked)
        {
            if (Time.time >= nextLockMsg)
            {
                nextLockMsg = Time.time + 2.5f;
                HUDMessage.Secondary("Le réservoir est verrouillé en mer\nRamène le bateau au quai pour le sortir", 2.5f);
            }
            return false;
        }
        return true;
    }

    /// <summary>Ajoute un déchet venant du skimmer. Faux si le réservoir est plein.</summary>
    public bool TryAdd(WasteItem w)
    {
        if (w == null || MarineStats.Full) return false;
        contents.Add(w);
        MarineStats.Collected++;
        UpdateIndicator();
        return true;
    }

    // ---- Indicateur de remplissage : se déplace le long du rail (Reservoir_FillRail) -------------------------------

    void SetupIndicator()
    {
        indicator = FindDeep(transform, "Reservoir_FillIndicator");
        Transform rail = FindDeep(transform, "Reservoir_FillRail");
        Renderer rr = rail != null ? rail.GetComponentInChildren<Renderer>() : null;
        if (indicator == null || rr == null || indicator.parent == null) { indicator = null; return; }

        Bounds b = rr.bounds;
        int axis = 0;
        if (b.size.y > b.size[axis]) axis = 1;
        if (b.size.z > b.size[axis]) axis = 2;

        Vector3 bottom = indicator.position, top = indicator.position;
        bottom[axis] = b.min[axis];
        top[axis] = b.max[axis];
        indicatorBottom = indicator.parent.InverseTransformPoint(bottom);
        indicatorTop = indicator.parent.InverseTransformPoint(top);
    }

    void UpdateIndicator()
    {
        if (indicator == null) return;
        float k = MarineStats.Capacity > 0 ? Mathf.Clamp01((float)MarineStats.Collected / MarineStats.Capacity) : 0f;
        indicator.localPosition = Vector3.Lerp(indicatorBottom, indicatorTop, k);
    }

    // ---- Vidage dans les bacs ------------------------------------------------------------------------------------

    Vector3 SpoutPosition { get { return spout != null ? spout.position : OpeningPosition; } }

    float nextPourDiag;   // diagnostic temporaire du vidage (à retirer)

    void PourDiag()
    {
        float tilt = Vector3.Angle(transform.up, Vector3.up);
        Vector3 m = SpoutPosition;
        if (bins == null || bins.Length == 0) bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);
        string best = "aucun bac";
        float bestD = float.MaxValue;
        foreach (SortingBin b in bins)
        {
            if (b == null) continue;
            Renderer[] rs = b.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds bb = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);
            float dx = Mathf.Max(bb.min.x - m.x, 0f, m.x - bb.max.x);
            float dz = Mathf.Max(bb.min.z - m.z, 0f, m.z - bb.max.z);
            float dh = Mathf.Sqrt(dx * dx + dz * dz);
            if (dh < bestD)
            {
                bestD = dh;
                best = b.name + " (" + b.acceptedType + ") écart horizontal=" + dh.ToString("F2") + " m (max " + binReach + ")"
                     + " | bec au-dessus du haut du bac de " + (m.y - bb.max.y).ToString("F2") + " m (permis " + (-binMinBelow) + " à " + binMaxAbove + ")";
            }
        }
        Debug.Log("[ReservoirPour] inclinaison=" + tilt.ToString("F0") + "° (min " + pourTilt + "°) | déchets=" + contents.Count + " | bac le plus proche : " + best);
    }

    void UpdatePour()
    {
        if (!IsHeld || contents.Count == 0) return;
        if (Time.time >= nextPourDiag) { nextPourDiag = Time.time + 1f; PourDiag(); }
        if (Vector3.Angle(transform.up, Vector3.up) < pourTilt) return;   // pas assez incliné

        SortingBin bin = BinUnderSpout();
        if (bin == null)
        {
            if (Time.time >= hintUntil)
            {
                HUDMessage.Secondary("Place le bec du réservoir au-dessus d'un bac pour le vider", 2f);
                hintUntil = Time.time + 3f;
            }
            return;
        }

        // Seuls les déchets du BON type sortent ; les autres restent dans le réservoir.
        int idx = IndexOfType(bin.acceptedType);
        if (idx < 0)
        {
            AudioGuide.PlayWrong();
            if (Time.time >= hintUntil)
            {
                HUDMessage.Secondary("Aucun déchet de ce type dans le réservoir : essaie un autre bac", 2.5f);
                hintUntil = Time.time + 3f;
            }
            return;
        }

        if (Time.time < nextPour) return;
        nextPour = Time.time + pourInterval;
        PourOne(idx);
    }

    SortingBin BinUnderSpout()
    {
        if (bins == null || bins.Length == 0)
            bins = FindObjectsByType<SortingBin>(FindObjectsSortMode.None);

        Vector3 m = SpoutPosition;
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

    void PourOne(int idx)
    {
        WasteItem w = contents[idx];
        contents.RemoveAt(idx);
        MarineStats.Collected = Mathf.Max(0, MarineStats.Collected - 1);
        UpdateIndicator();
        if (w == null) return;

        w.transform.SetParent(null, true);
        w.transform.position = SpoutPosition + Random.insideUnitSphere * 0.03f;
        w.transform.rotation = Random.rotation;
        w.sorted = false;      // le bac doit pouvoir le compter
        w.inSea = false;
        w.gameObject.SetActive(true);

        FloatBob bob = w.GetComponent<FloatBob>();
        if (bob != null) bob.enabled = false;
        foreach (Collider c in w.GetComponentsInChildren<Collider>()) c.enabled = true;

        Rigidbody rb = w.GetComponent<Rigidbody>();
        if (rb == null) { rb = w.gameObject.AddComponent<Rigidbody>(); rb.mass = 0.2f; }
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = Vector3.down * 0.5f;
        rb.angularVelocity = Random.insideUnitSphere;

        MarineStats.Emptied++;
        AudioGuide.Play("guide_13_vidage");
        Debug.Log("[ReservoirTank] Déchet versé : " + w.displayName + " (reste " + contents.Count + ")");
        if (contents.Count == 0) { HUDMessage.ShowTimed("Réservoir vidé\nRemets-le sur le bateau", 3f); QuizPanel.Trigger("Q3"); bilanPending = true; }
    }

    bool bilanPending;   // réservoir vidé : bilan (clip 15) une fois remis sur le bateau
    bool wasAway;   // le bateau a quitte le quai (pour le clip de retour)

    void Update()
    {
        UpdatePour();
        if (bilanPending && IsInSocket && !IsHeld && !QuizPanel.IsShowing)
        {
            bilanPending = false;
            AudioGuide.Play("guide_15_bilan", () => StatsPanel.Show());
        }
        if (BoatReveal.Docked)
        {
            if (!BoatDocked) wasAway = true;
            else if (wasAway && MarineStats.Collected > 0) { wasAway = false; AudioGuide.Play("guide_12_retour_quai"); }
        }
        // Sécurité : s'il tombe à l'eau ou sous la carte, il revient dans son Socket.
        if (!IsHeld && transform.position.y < -1f && socket != null && socket.interactionManager != null)
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            PlaceAtRest();
            socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)grab);
            HUDMessage.Secondary("Le réservoir est revenu dans son emplacement", 2.5f);
        }
    }
}
