using System.Collections;
using OceanExplorer;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Script des 3 pieces de securite (Chapitre 6 : saisie, relachement).
// La piece doit etre ENFANT de PlayerBoat_Explorer : elle suit alors le bateau.
// 1) Journal : equivalent du GrabLogger du cours.
// 2) Arrimage : au repos, la piece est cinematique (elle ne glisse pas quand le bateau bouge).
// 3) Relachement : elle tombe normalement, puis revient a sa place SUR LE BATEAU
//    si elle n'est ni tenue ni rangee dans un socket.
// 4) Saisie avec la main : il faut s'approcher ; le rayon ne prend plus la piece de loin.
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class TrousseSecoursGrab : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
{
    [Header("Saisie avec la main")]
    [Tooltip("Coche : il faut approcher la main, la piece vient dans la main. Decoche : saisie de loin avec le rayon.")]
    public bool saisieAvecLaMain = true;
    [Tooltip("Casque : distance maximale entre la main et la piece (m).")]
    public float porteeCasque = 0.15f;
    [Tooltip("Clavier : on ne peut pas tendre le bras, la piece se prend donc depuis toute la cabine et vient dans la main (m).")]
    public float distanceClavier = 4f;
    [Tooltip("Clavier : distance maximale entre le joueur et le socket pour y poser la piece (m).")]
    public float porteePose = 1.6f;

    [Header("Journal")]
    public bool journal = true;

    [Header("Apres le relachement")]
    public bool restaurerPhysique = true;
    public bool retourAPlace = true;
    public float delaiRetour = 2f;

    [Header("Bateau en mouvement")]
    [Tooltip("Au-dessus de cette vitesse (noeuds), la piece suit la main sans retard (Instantaneous).")]
    public float vitesseSuiviDirect = 1f;

    XRGrabInteractable grab;
    Rigidbody rb;
    Transform parentDepart;
    Vector3 positionDepart;
    Quaternion rotationDepart;

    // Une piece cinematique a une masse infinie pour la physique : en contact avec la coque,
    // elle pousserait le bateau. On ignore donc le bateau tant que la piece est arrimee ou rangee.
    static readonly LayerMask CouchesBateau = 1 << 8 | 1 << 9;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();
        // Pose LOCALE : reste juste meme quand le bateau a navigue.
        parentDepart = transform.parent;
        positionDepart = transform.localPosition;
        rotationDepart = transform.localRotation;
        // La piece se place dans la main au lieu de flotter au bout du rayon
        if (saisieAvecLaMain) grab.farAttachMode = InteractableFarAttachMode.Near;
        Arrimer();
    }

    void OnEnable()
    {
        grab.selectFilters.Add(this);
        grab.hoverFilters.Add(this);
        grab.hoverEntered.AddListener(OnSurvolDebut);
        grab.selectEntered.AddListener(OnSaisie);
        grab.selectExited.AddListener(OnRelache);
    }

    void OnDisable()
    {
        grab.selectFilters.Remove(this);
        grab.hoverFilters.Remove(this);
        EteindreGuide();
        grab.hoverEntered.RemoveListener(OnSurvolDebut);
        grab.selectEntered.RemoveListener(OnSaisie);
        grab.selectExited.RemoveListener(OnRelache);
    }

    // ---- Filtres XRI : la main est-elle assez proche ? (les sockets ne sont pas concernes)
    public bool canProcess => isActiveAndEnabled && saisieAvecLaMain;
    public bool Process(IXRSelectInteractor i, IXRSelectInteractable o) => i is XRSocketInteractor || i.IsSelecting(o) || APortee(i.transform);
    public bool Process(IXRHoverInteractor i, IXRHoverInteractable o) => i is XRSocketInteractor || grab.isSelected || APortee(i.transform);

    bool APortee(Transform main)
    {
        if (UnityEngine.XR.XRSettings.isDeviceActive)
        {
            foreach (var c in grab.colliders)
                if (c != null && Vector3.Distance(c.ClosestPoint(main.position), main.position) <= porteeCasque) return true;
            return false;
        }
        var tete = Camera.main;
        if (tete == null) return true;
        Vector3 v = transform.position - tete.transform.position;
        v.y = 0f;
        return v.magnitude <= distanceClavier;
    }

    void OnSurvolDebut(HoverEnterEventArgs args)
    {
        if (grab.isSelected) return;
        var bateau = BoatController.Player;
        bool enRoute = bateau != null && bateau.SpeedKnots > vitesseSuiviDirect;
        grab.movementType = enRoute
            ? XRBaseInteractable.MovementType.Instantaneous
            : XRBaseInteractable.MovementType.VelocityTracking;
    }

    void OnSaisie(SelectEnterEventArgs args)
    {
        StopAllCoroutines();
        bool socket = args.interactorObject is XRSocketInteractor;
        rb.interpolation = socket ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        bool direct = socket || grab.movementType == XRBaseInteractable.MovementType.Instantaneous;
        rb.excludeLayers = direct ? CouchesBateau : (LayerMask)0;
        EteindreGuide();
        if (!socket && saisieAvecLaMain) StartCoroutine(Guider(args.interactorObject.transform));
        Log((socket ? "RANGE dans " : "SAISI par ") + args.interactorObject.transform.name);
    }

    void OnRelache(SelectExitEventArgs args)
    {
        Log("RELACHE par " + args.interactorObject.transform.name + ", vert il y a " + (Time.time - dernierVert).ToString("0.00") + " s");
        if (!(args.interactorObject is XRSocketInteractor)) { StopAllCoroutines(); EteindreGuide(); }
        if (restaurerPhysique)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.excludeLayers = 0;
        }
        AiderARanger(args);
        if (retourAPlace && gameObject.activeInHierarchy && !args.isCanceled)
            StartCoroutine(RetourSiPerdu());
    }

    // Carre vert au moment de lacher = piece rangee, a coup sur (elle ne tombe pas a cote du socket).
    // Sans casque, on ne peut pas baisser la main : viser le bon socket suffit.
    void AiderARanger(SelectExitEventArgs args)
    {
        if (args.isCanceled || args.interactorObject is XRSocketInteractor) return;
        Transform main = args.interactorObject.transform;
        foreach (var s in FindObjectsByType<XRSocketInteractor>())
        {
            if ((s.interactionLayers.value & grab.interactionLayers.value) == 0 || s.hasSelection) continue;
            Vector3 v = s.attachTransform.position - main.position;
            bool vise = saisieAvecLaMain
                ? PretAPoser(s, main) || Time.time - dernierVert < margeLacher
                : v.magnitude <= 3f && Vector3.Cross(main.forward, v).magnitude <= 0.25f && Vector3.Dot(main.forward, v) >= 0f;
            if (!vise) continue;
            transform.position = rb.position = s.attachTransform.position;
            rb.linearVelocity = Vector3.zero;
            grab.throwOnDetach = false;
            if (isActiveAndEnabled) StartCoroutine(Poser(s));
            return;
        }
        grab.throwOnDetach = true;
    }

    IEnumerator Poser(XRSocketInteractor s)
    {
        yield return null;      // laisse XRI finir le relachement
        if (grab.isSelected || s.hasSelection) yield break;
        rb.position = transform.position = s.attachTransform.position;
        grab.interactionManager.SelectEnter((IXRSelectInteractor)s, (IXRSelectInteractable)grab);
    }

    // ---- Guide : tant que la piece est en main, son carre grossit et rapetisse ; il devient vert quand on peut lacher
    Renderer repere;
    Material couleurRepere;
    Vector3 tailleRepere;
    float dernierVert = -10f;
    const float margeLacher = 0.5f;     // la main bouge un peu quand on lache : le vert reste valable un instant

    IEnumerator Guider(Transform main)
    {
        XRSocketInteractor cible = null;
        foreach (var s in FindObjectsByType<XRSocketInteractor>())
            if ((s.interactionLayers.value & grab.interactionLayers.value) != 0 && !s.hasSelection) cible = s;
        var t = cible != null ? cible.transform.Find("Repere") : null;
        if (t == null) yield break;
        repere = t.GetComponent<Renderer>();
        couleurRepere = repere.sharedMaterial;
        tailleRepere = t.localScale;
        var voyant = parentDepart != null ? parentDepart.Find("AssemblageOK") : null;
        Material vert = voyant != null ? voyant.GetComponent<Renderer>().sharedMaterial : couleurRepere;
        while (true)
        {
            bool pret = PretAPoser(cible, main);
            if (pret) dernierVert = Time.time;
            repere.sharedMaterial = pret ? vert : couleurRepere;
            float k = pret ? 1.2f : 1.1f + 0.1f * Mathf.Sin(Time.time * 6f);
            t.localScale = new Vector3(tailleRepere.x * k, tailleRepere.y, tailleRepere.z * k);
            yield return null;
        }
    }

    void EteindreGuide()
    {
        if (repere == null) return;
        repere.sharedMaterial = couleurRepere;
        repere.transform.localScale = tailleRepere;
        repere = null;
    }

    bool PretAPoser(XRSocketInteractor s, Transform main)
    {
        Vector3 but = s.attachTransform.position;
        if (UnityEngine.XR.XRSettings.isDeviceActive) return Vector3.Distance(transform.position, but) < 0.2f;
        var tete = Camera.main;
        if (tete == null) return false;
        Vector3 v = but - tete.transform.position;
        // Etre a cote du socket et regarder a peu pres vers lui : pas besoin de viser juste
        return new Vector2(v.x, v.z).magnitude <= porteePose && Vector3.Angle(main.forward, but - main.position) < 35f;
    }

    IEnumerator RetourSiPerdu()
    {
        yield return new WaitForSeconds(delaiRetour);
        if (grab.isSelected) yield break;
        Arrimer();
        Log("Retour a la place de depart");
    }

    void Arrimer()
    {
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.interpolation = RigidbodyInterpolation.None;
        rb.isKinematic = true;
        rb.excludeLayers = CouchesBateau;
        if (transform.parent != parentDepart) transform.SetParent(parentDepart);
        transform.localPosition = positionDepart;
        transform.localRotation = rotationDepart;
    }

    void Log(string message)
    {
        if (journal) Debug.Log("[" + name + "] " + message, this);
    }
}
