using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Étape 4 (option B) : le skimmer, outil fixé à l'avant du bateau (ANC_SkimmerMount).
/// - Cours "Grab" : XRGrabInteractable. G avec la manette GAUCHE (Maj+G dans le simulateur) = prendre, G encore = lâcher (mode Toggle des interacteurs).
/// - Tenu en main : il suffit de PASSER le filet du skimmer sur un déchet flottant, sans bouton.
///   Le déchet glisse dans le filet, de l'eau s'en égoutte, le son de succès joue, le réservoir du skimmer se remplit.
/// - Les déchets ramassés sont désactivés et mémorisés dans 'contents' (pour le réservoir à l'étape 5).
/// - Lâché : le skimmer revient tout seul à sa fixation à l'avant du bateau.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class SkimmerTool : MonoBehaviour
{
    public static SkimmerTool Instance;

    [Header("Ramassage")]
    public int capacity = 6;
    [Tooltip("Rayon (m) du filet : un déchet à moins de cette distance (à l'horizontale) du filet est ramassé.")]
    public float netRadius = 0.7f;
    [Tooltip("Distance (m) entre l'extrémité de l'outil et le centre du filet, le long de la tige.")]
    public float netInset = 0.45f;
    public float seaLevel = 0.15f;
    [Tooltip("Hauteur max (m) au-dessus de l'eau à laquelle le filet ramasse : il faut baisser le skimmer vers l'eau.")]
    public float maxNetHeight = 1.0f;

    [Header("Prise en main")]
    [Tooltip("Décalage (m) du point de prise le long de la tige, vers le filet : plus grand = la main tient la tige plus près du filet.")]
    public float gripShift = 0f;
    [Tooltip("Décalage fin (m) dans le repère de la manette : X = droite, Y = haut, Z = avant. 0 = la main est sur l'axe de la tige, au centre de la poignée.")]
    public Vector3 gripAdjust = Vector3.zero;
    [Tooltip("Distance (m) entre la fixation (bout côté bateau) et l'endroit de la tige qui se colle à la manette.")]
    public float gripFromBase = 0.6f;

    public readonly List<WasteItem> contents = new List<WasteItem>();
    public int Count { get { return contents.Count; } }
    public bool IsFull { get { return contents.Count >= capacity; } }
    public bool IsHeld { get { return holder != null; } }

    XRGrabInteractable grab;
    IXRSelectInteractor holder;
    Transform homeParent;
    Vector3 homePos;
    Quaternion homeRot;
    Vector3 homeScale;
    Collider[] ownColliders;
    BoxCollider box;
    Transform netAnchor;   // ANC_NetCenter du modèle : centre du filet
    Rigidbody rb;
    float nextFullMsg;
    float nextDiagLog;   // diagnostic temporaire (à retirer)

    void DiagLog(string tag)
    {
        int rendOn = 0, rendAll = 0;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) { rendAll++; if (r.enabled && r.gameObject.activeInHierarchy) rendOn++; }
        int trig = 0;
        foreach (Collider c in ownColliders) if (c != null && c.isTrigger) trig++;
        Debug.Log("[SkimmerDiag] " + tag
            + " | pos=" + transform.position.ToString("F2")
            + " | parent=" + (transform.parent != null ? transform.parent.name : "AUCUN")
            + " | actif=" + gameObject.activeInHierarchy
            + " | scale=" + transform.lossyScale.ToString("F2")
            + " | rb=" + (rb != null ? ("kin=" + rb.isKinematic + " grav=" + rb.useGravity + " v=" + rb.linearVelocity.magnitude.ToString("F2")) : "AUCUN")
            + " | colliders=" + ownColliders.Length + " (triggers=" + trig + ")"
            + " | renderers actifs=" + rendOn + "/" + rendAll
            + " | movement=" + (grab != null ? grab.movementType.ToString() : "?")
            + " | main=" + (holder != null ? ((Component)holder).name : "aucune"));
    }
    bool emptying;

    Transform ring;
    Material ringMat;
    ParticleSystem drips;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake()
    {
        Instance = this;
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();
        ownColliders = GetComponentsInChildren<Collider>();
        box = GetComponent<BoxCollider>();
        homeParent = transform.parent;
        homePos = transform.localPosition;
        homeRot = transform.localRotation;
        homeScale = transform.localScale;
        MakeAttachPoint();
    }

    /// <summary>Comme la pince : un point de prise sur la tige. En saisissant, la tige se colle à la manette, le filet vers l'avant.</summary>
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

    void MakeAttachPoint()
    {
        // Le modèle contient ses propres points d'ancrage : prise en main (ANC_Grip) et centre du filet (ANC_NetCenter).
        netAnchor = FindDeep(transform, "ANC_NetCenter");
        Transform gripAnchor = FindDeep(transform, "ANC_Grip");
        // Pris à distance avec le rayon : le skimmer vient se coller à la manette (au lieu de rester à l'endroit touché par le rayon).
        if (grab != null) grab.farAttachMode = InteractableFarAttachMode.Near;

        if (netAnchor != null && grab != null)
        {
            // ANC_Grip est posé sur le montant du support, PAS sur la poignée : on prend le centre de la pièce "Handle",
            // qui est sur l'axe de la tige, et on oriente la manette de ce point vers le centre du filet.
            Transform handle = FindDeep(transform, "Handle");
            Renderer hr = handle != null ? handle.GetComponentInChildren<Renderer>() : null;
            Vector3 gripWorld = hr != null ? hr.bounds.center : (gripAnchor != null ? gripAnchor.position : transform.position);

            Vector3 toNetLocal = transform.InverseTransformDirection((netAnchor.position - gripWorld).normalized);
            Vector3 upLocal = transform.InverseTransformDirection(Vector3.up);
            if (Mathf.Abs(Vector3.Dot(toNetLocal, upLocal)) > 0.95f) upLocal = Vector3.forward;

            GameObject gripPoint = new GameObject("AttachPoint (skimmer)");
            gripPoint.transform.SetParent(transform, false);
            gripPoint.transform.localRotation = Quaternion.LookRotation(toNetLocal, upLocal);
            gripPoint.transform.localPosition = transform.InverseTransformPoint(gripWorld) + toNetLocal * gripShift;
            gripPoint.transform.localPosition += gripPoint.transform.localRotation * gripAdjust;
            grab.attachTransform = gripPoint.transform;
            grab.useDynamicAttach = false;
            Debug.Log("[SkimmerTool] Prise en main au centre de la poignée (" + (hr != null ? "Handle trouvé" : "Handle introuvable, ANC_Grip utilisé") + "), filet sur ANC_NetCenter");
            return;
        }

        if (box == null || grab == null) return;
        Vector3 s = box.size;
        int axis = 0;
        if (s.y > s[axis]) axis = 1;
        if (s.z > s[axis]) axis = 2;
        float side = box.center[axis] >= 0f ? 1f : -1f;
        Vector3 dirLocal = Vector3.zero;
        dirLocal[axis] = side;                                    // direction fixation -> filet

        Vector3 grip = box.center;
        grip[axis] = box.center[axis] - side * s[axis] * 0.5f + side * Mathf.Min(gripFromBase, s[axis] * 0.5f);

        Vector3 upRef = Mathf.Abs(Vector3.Dot(dirLocal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
        GameObject ap = new GameObject("AttachPoint (skimmer)");
        ap.transform.SetParent(transform, false);
        ap.transform.localPosition = grip;
        ap.transform.localRotation = Quaternion.LookRotation(dirLocal, upRef);

        grab.attachTransform = ap.transform;
        grab.useDynamicAttach = false;
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(OnSelectEntered);
        grab.selectExited.AddListener(OnSelectExited);
        grab.hoverEntered.AddListener(OnHoverDiag);   // DIAGNOSTIC TEMPORAIRE
        grab.hoverExited.AddListener(OnHoverExitDiag);
    }

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnSelectEntered);
        grab.selectExited.RemoveListener(OnSelectExited);
        grab.hoverEntered.RemoveListener(OnHoverDiag);
        grab.hoverExited.RemoveListener(OnHoverExitDiag);
    }

    void Start()
    {
        // Le skimmer (Rigidbody enfant du bateau) ne doit jamais pousser la coque : on ignore toutes les collisions entre eux.
        BoatController boatCtl = BoatController.Instance != null ? BoatController.Instance : GetComponentInParent<BoatController>();
        if (boatCtl != null)
        {
            foreach (Collider bc in boatCtl.GetComponentsInChildren<Collider>(true))
            {
                if (bc == null) continue;
                foreach (Collider oc in ownColliders)
                    if (oc != null && oc != bc) Physics.IgnoreCollision(oc, bc, true);
            }
        }

        // Petit anneau sous le filet : vert quand un déchet est dans le filet, blanc sinon.
        GameObject d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        d.name = "Repère filet skimmer";
        Destroy(d.GetComponent<Collider>());
        ringMat = new Material(Shader.Find("Sprites/Default"));
        Renderer r = d.GetComponent<Renderer>();
        r.sharedMaterial = ringMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        d.transform.localScale = new Vector3(netRadius * 2f, 0.01f, netRadius * 2f);
        ring = d.transform;
        ring.gameObject.SetActive(false);

        MakeDrips();
    }

    void OnDestroy()
    {
        if (ring != null) Destroy(ring.gameObject);
        if (drips != null) Destroy(drips.gameObject);
    }

    static Texture2D softDropTex;

    // Texture douce (disque a bord fondu) : etiree par le mode Stretch, elle donne un filet d'eau / une goutte allongee.
    static Texture2D SoftDropTexture()
    {
        if (softDropTex != null) return softDropTex;
        const int n = 32;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f - n * 0.5f) / (n * 0.5f);
                float dy = (y + 0.5f - n * 0.5f) / (n * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        softDropTex = t;
        return t;
    }

    void MakeDrips()
    {
        GameObject g = new GameObject("Gouttes skimmer");
        drips = g.AddComponent<ParticleSystem>();
        drips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = drips.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.9f, 1f, 0.85f), new Color(0.55f, 0.8f, 0.95f, 0.7f));
        main.gravityModifier = 1f;    // vraie gravite : les gouttes tombent, elles ne flottent plus
        main.maxParticles = 300;

        var em = drips.emission;
        em.enabled = false;               // on emet a la main (Emit) : rafale a la prise, puis gouttes qui s'egouttent

        // Nappe plate sous le filet, qui emet vers le BAS (le filet egoutte, il n'explose pas en sphere).
        var sh = drips.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(0.30f, 0.01f, 0.30f);
        sh.rotation = new Vector3(90f, 0f, 0f);

        // Les gouttes rapetissent en tombant.
        var sol = drips.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(1f, 0.3f)));

        // Elles s'eclaircissent et disparaissent doucement.
        var col = drips.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var rend = g.GetComponent<ParticleSystemRenderer>();
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = SoftDropTexture();
        rend.material = m;
        rend.renderMode = ParticleSystemRenderMode.Stretch;   // goutte allongee dans le sens de la chute
        rend.lengthScale = 3.5f;
        rend.velocityScale = 0.06f;
        rend.cameraVelocityScale = 0f;
    }

    void OnHoverDiag(HoverEnterEventArgs args)
    {
        Debug.Log("[SkimmerTool] SURVOL par " + args.interactorObject.transform.name + " (main " + args.interactorObject.handedness + ")");
    }

    void OnHoverExitDiag(HoverExitEventArgs args)
    {
        Debug.Log("[SkimmerTool] Survol terminé (main " + args.interactorObject.handedness + ")");
    }

    void OnSelectEntered(SelectEnterEventArgs args)
    {
        // Seule la main GAUCHE tient le skimmer (la droite garde l'arc de visée).
        if (args.interactorObject.handedness != InteractorHandedness.Left)
        {
            Debug.Log("[SkimmerTool] Le skimmer se tient à la main GAUCHE : prise refusée.");
            HUDMessage.Secondary("Le skimmer se tient à la main gauche\n(la main droite garde l'arc de visée)", 2.5f);
            grab.interactionManager.SelectExit(args.interactorObject, grab);
            return;
        }
        holder = args.interactorObject;
        SetOwnTrigger(true);   // tenu : ses colliders ne poussent plus le bateau
        Debug.Log("[SkimmerTool] Skimmer pris en main gauche");
        DiagLog("PRIS");
        HUDMessage.ShowTimed("Skimmer en main : passe le filet sur un déchet flottant pour le ramasser", 3f);
    }

    void OnSelectExited(SelectExitEventArgs args)
    {
        if (holder == null || args.interactorObject != holder) return;
        DiagLog("LÂCHÉ (avant retour)");
        holder = null;
        SetOwnTrigger(false);
        ReturnHome();
        DiagLog("LÂCHÉ (après retour)");
        Debug.Log("[SkimmerTool] Skimmer lâché : retour à l'avant du bateau");
    }

    void ReturnHome()
    {
        transform.SetParent(homeParent, false);
        transform.localPosition = homePos;
        transform.localRotation = homeRot;
        transform.localScale = homeScale;
        if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        if (ring != null) ring.gameObject.SetActive(false);
    }

    void SetOwnTrigger(bool on)
    {
        foreach (Collider c in ownColliders) if (c != null) c.isTrigger = on;
    }

    /// <summary>Centre du filet : à l'extrémité de l'outil (bout le plus long du collider, loin de la fixation), un peu en retrait.</summary>
    public Vector3 NetPosition
    {
        get
        {
            if (netAnchor != null) return netAnchor.position;
            if (box == null) return transform.position;
            Vector3 s = box.size;
            int axis = 0;
            if (s.y > s[axis]) axis = 1;
            if (s.z > s[axis]) axis = 2;

            Vector3 dirLocal = Vector3.zero;
            float side = box.center[axis] >= 0f ? 1f : -1f;   // bout éloigné de l'origine de l'outil
            dirLocal[axis] = side;

            Vector3 tipLocal = box.center + dirLocal * (s[axis] * 0.5f);
            Vector3 tip = transform.TransformPoint(tipLocal);
            Vector3 dirWorld = transform.TransformDirection(dirLocal).normalized;
            return tip - dirWorld * netInset;
        }
    }

    WasteItem NearestInNet(Vector3 net)
    {
        if (net.y > seaLevel + maxNetHeight) return null;     // filet trop haut au-dessus de l'eau
        WasteItem best = null;
        float bestD = netRadius;
        foreach (WasteItem w in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
        {
            if (w == null || !w.inSea || w.sorted || !w.gameObject.activeInHierarchy) continue;
            Vector3 d = w.transform.position - net;
            d.y = 0f;
            float m = d.magnitude;
            if (m <= bestD) { bestD = m; best = w; }
        }
        return best;
    }

    void Update()
    {
        if (holder == null)
        {
            if (ring != null && ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
            return;
        }

        if (Time.time >= nextDiagLog) { nextDiagLog = Time.time + 1f; DiagLog("TENU"); }

        Vector3 net = NetPosition;
        WasteItem near = NearestInNet(net);

        ring.gameObject.SetActive(true);
        ring.position = new Vector3(net.x, seaLevel + 0.04f, net.z);
        ringMat.color = near != null ? new Color(0.1f, 1f, 0.3f, 0.5f) : new Color(1f, 1f, 1f, 0.25f);

        // Filet au-dessus de l'ouverture du réservoir : on vide le skimmer dedans.
        if (!emptying && contents.Count > 0 && ReservoirTank.Instance != null &&
            Vector3.Distance(net, ReservoirTank.Instance.OpeningPosition) <= ReservoirTank.Instance.openingRadius)
        {
            StartCoroutine(EmptyIntoTank());
            return;
        }
        if (emptying) return;

        if (near == null) return;

        ReservoirTank tank = ReservoirTank.Instance;
        bool full = tank != null ? tank.IsFull : IsFull;
        if (full)
        {
            if (Time.time >= nextFullMsg)
            {
                nextFullMsg = Time.time + 2.5f;
                if (tank != null)
                    HUDMessage.ShowTimed("Réservoir du bateau plein (" + MarineStats.Collected + "/" + MarineStats.Capacity + ")\nRamène-le au quai pour le vider", 2.5f);
                else
                    HUDMessage.Secondary("Réservoir du skimmer plein (" + Count + "/" + capacity + ")", 2.5f);
            }
            return;
        }

        StartCoroutine(Collect(near));
    }

    void LateUpdate()
    {
        if (drips != null && holder != null) drips.transform.position = NetPosition;
    }

    IEnumerator Collect(WasteItem w)
    {
        AudioGuide.Play("guide_10_premier_flottant", () => QuizPanel.Trigger("Q5"));
        w.sorted = true;                 // plus sélectionnable (arc, ramassage)
        // Le déchet va directement dans le réservoir du bateau (sinon, repli : réservoir propre du skimmer).
        ReservoirTank tank = ReservoirTank.Instance;
        if (tank != null && tank.TryAdd(w))
        {
            Debug.Log("[SkimmerTool] Ramassé : " + w.displayName + " -> réservoir (" + MarineStats.Collected + "/" + MarineStats.Capacity + ")");
            HUDMessage.Secondary(w.displayName + " ramassé\nRéservoir " + MarineStats.Collected + " / " + MarineStats.Capacity, 2.5f);
        }
        else
        {
            contents.Add(w);
            Debug.Log("[SkimmerTool] Ramassé : " + w.displayName + " (" + Count + "/" + capacity + ")");
            HUDMessage.Secondary("Skimmer : " + w.displayName + " ramassé\nSkimmer " + Count + "/" + capacity, 2.5f);
        }
        SoundFX.Correct();

        FloatBob bob = w.GetComponent<FloatBob>();
        if (bob != null) bob.enabled = false;
        foreach (Collider c in w.GetComponentsInChildren<Collider>()) c.enabled = false;

        // Gouttes d'eau : une rafale à la prise, puis l'eau s'égoutte du filet pendant ~1,5 s.
        StartCoroutine(Drip());

        // Le déchet glisse dans le filet en rétrécissant.
        Transform t = w.transform;
        Vector3 from = t.position;
        Vector3 scale0 = t.localScale;
        float k = 0f;
        while (k < 1f && t != null)
        {
            k += Time.deltaTime / 0.35f;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
            t.position = Vector3.Lerp(from, NetPosition, e);
            t.localScale = Vector3.Lerp(scale0, scale0 * 0.35f, e);
            yield return null;
        }

        if (w != null)
        {
            w.gameObject.SetActive(false);   // retiré de la mer ; gardé en mémoire pour le réservoir (étape 5)
            t.localScale = scale0;
        }
    }

    IEnumerator EmptyIntoTank()
    {
        emptying = true;
        ReservoirTank tank = ReservoirTank.Instance;
        int moved = 0;
        while (contents.Count > 0 && tank != null && holder != null &&
               Vector3.Distance(NetPosition, tank.OpeningPosition) <= tank.openingRadius * 1.4f)
        {
            if (tank.IsFull)
            {
                HUDMessage.ShowTimed("Réservoir du bateau plein (" + MarineStats.Collected + "/" + MarineStats.Capacity + ")\nRamène-le au quai pour le vider", 3f);
                break;
            }
            WasteItem w = contents[contents.Count - 1];
            contents.RemoveAt(contents.Count - 1);
            if (!tank.TryAdd(w)) { contents.Add(w); break; }
            moved++;
            SoundFX.Correct();
            if (drips != null) { drips.transform.position = NetPosition; drips.Emit(12); }
            HUDMessage.Secondary("Réservoir " + MarineStats.Collected + " / " + MarineStats.Capacity + "\nSkimmer : " + contents.Count + "/" + capacity, 1.5f);
            yield return new WaitForSeconds(0.3f);
        }
        if (moved > 0) Debug.Log("[SkimmerTool] Vidé " + moved + " déchet(s) dans le réservoir (" + MarineStats.Collected + "/" + MarineStats.Capacity + ")");
        emptying = false;
    }

    IEnumerator Drip()
    {
        if (drips == null) yield break;
        drips.transform.position = NetPosition;
        drips.Emit(25);
        float end = Time.time + 1.5f;
        while (Time.time < end)
        {
            drips.transform.position = NetPosition;
            drips.Emit(2);
            yield return new WaitForSeconds(0.06f);
        }
    }
}
