using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Embarquement / débarquement du bateau avec les contrôleurs XR (simulés ou réels).
/// - On saisit une poignée (XRSimpleInteractable) -> on monte / on descend.
/// - Secours : bouton secondaire de la main droite pendant qu'on vise une poignée.
/// Aucune touche clavier lue ici.
/// </summary>
public class BoatBoarding : MonoBehaviour
{
    [Header("Points")]
    [Tooltip("Où se place la tête du joueur à bord (enfant du Bateau).")]
    public Transform seatAnchor;
    [Tooltip("Où se place la tête du joueur en descendant (QuaiSortie).")]
    public Transform exitPoint;
    [Tooltip("Distance max (horizontale) entre le siège et la sortie pour pouvoir descendre.")]
    public float exitRadius = 8f;

    [Header("Poignées")]
    public List<XRSimpleInteractable> handles = new List<XRSimpleInteractable>();

    [Header("Bouton de secours (contrôleur droit)")]
    public InputActionProperty fallbackButton = new InputActionProperty(
        new InputAction("Embarquer (secours)", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}"));

    [Header("Référence XR (auto si vide)")]
    public XROrigin rig;

    [Header("Bateau")]
    [Tooltip("Garde le bateau immobile (position et rotation) tant qu'on ne le pilote pas. À décocher quand le moteur sera branché.")]
    public bool lockBoatWhileDocked = true;

    public bool IsAboard { get; private set; }

    CharacterController cc;
    GameObject locomotion;
    Rigidbody boatRb;

    void OnEnable()
    {
        if (fallbackButton.action != null) fallbackButton.action.Enable();
        foreach (var h in handles) if (h != null) h.selectEntered.AddListener(OnHandleSelected);
    }

    void OnDisable()
    {
        if (fallbackButton.action != null) fallbackButton.action.Disable();
        foreach (var h in handles) if (h != null) h.selectEntered.RemoveListener(OnHandleSelected);
    }

    void Start()
    {
        boatRb = GetComponent<Rigidbody>();
        if (rig == null) rig = FindAnyObjectByType<XROrigin>();
        if (rig == null) { Debug.LogWarning("[BoatBoarding] Aucun XROrigin trouvé."); return; }
        cc = rig.GetComponent<CharacterController>();
        // DIAGNOSTIC TEMPORAIRE : où sont les poignées et sont-elles détectables ?
        foreach (var h in handles)
        {
            if (h == null) continue;
            // Zone de saisie plus généreuse (au lancement seulement, la scène n'est pas modifiée) : plus facile à viser à la main.
            foreach (var bc in h.GetComponentsInChildren<BoxCollider>(true))
                bc.size = new Vector3(Mathf.Max(bc.size.x, 1.2f), Mathf.Max(bc.size.y, 1.2f), Mathf.Max(bc.size.z, 1.2f));
            var cols = h.GetComponentsInChildren<Collider>(true);
            string info = "";
            foreach (var c in cols) info += " [" + c.GetType().Name + " trigger=" + c.isTrigger + " enabled=" + c.enabled + " centre monde=" + c.bounds.center.ToString("F2") + " taille=" + c.bounds.size.ToString("F2") + "]";
            Debug.Log("[BoatBoarding] Poignée \"" + h.name + "\" layer=" + LayerMask.LayerToName(h.gameObject.layer) + " actif=" + h.gameObject.activeInHierarchy + " colliders(" + h.colliders.Count + ")" + info);
            var hh = h;
            hh.hoverEntered.AddListener(e => Debug.Log("[BoatBoarding] SURVOL poignée " + hh.name + " par " + e.interactorObject.transform.name));
        }
        var loco = rig.transform.Find("Locomotion");
        if (loco != null) locomotion = loco.gameObject;
    }

    void FixedUpdate()
    {
        // Bateau amarré : rien ne doit le pousser ni le faire tourner (joueur, physique...).
        if (!lockBoatWhileDocked || boatRb == null) return;
        // On n'écrit que si nécessaire : réécrire à chaque pas fait vibrer le bateau.
        // L'interpolation + la réécriture de rb.position par BoatController (recalage à limitZ) fait osciller l'affichage.
        if (boatRb.interpolation != RigidbodyInterpolation.None) boatRb.interpolation = RigidbodyInterpolation.None;
        if (boatRb.constraints != RigidbodyConstraints.FreezeAll) boatRb.constraints = RigidbodyConstraints.FreezeAll;
        if (boatRb.linearVelocity != Vector3.zero) boatRb.linearVelocity = Vector3.zero;
        if (boatRb.angularVelocity != Vector3.zero) boatRb.angularVelocity = Vector3.zero;
    }

    void OnHandleSelected(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        Debug.Log("[BoatBoarding] Poignée saisie");
        Toggle();
        // Un seul clic suffit : on relâche la poignée tout de suite (sinon elle reste collée à la main en mode Toggle).
        if (args.manager != null)
            args.manager.SelectExit(args.interactorObject, args.interactableObject);
    }

    void Update()
    {
        var a = fallbackButton.action;
        if (a == null || !a.WasPressedThisFrame()) return;
        // Si on vise (ou tient) la barre de démarrage, le bouton de secours lui est réservé.
        if (IsAboard && BoatStartBar.IsHovered) return;
        // À bord : le bouton de secours suffit pour descendre (pas besoin de viser une poignée).
        if (IsAboard) { Debug.Log("[BoatBoarding] Bouton secours (à bord) -> descendre"); Toggle(); return; }
        foreach (var h in handles)
            if (h != null && h.isHovered) { Debug.Log("[BoatBoarding] Bouton secours + survol"); Toggle(); return; }
    }

    public void Toggle()
    {
        if (rig == null || seatAnchor == null) return;
        if (IsAboard) Unboard(); else Board();
    }

    void Board()
    {
        if (cc != null) cc.enabled = false;
        if (locomotion != null) locomotion.SetActive(false);
        SetTeleportRays(false);

        var t = rig.transform;
        t.SetParent(seatAnchor, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        rig.MatchOriginUpCameraForward(seatAnchor.up, seatAnchor.forward);

        // Décale horizontalement pour que la caméra soit exactement sur l'ancre.
        Vector3 d = seatAnchor.position - rig.Camera.transform.position;
        d.y = 0f;
        t.position += d;

        IsAboard = true;
        Debug.Log("[BoatBoarding] A BORD. XR Origin parent = " + rig.transform.parent.name);
        AudioGuide.Play("guide_07_a_bord");
        HUDMessage.ShowTimed("À bord", 1.5f);
    }

    // À bord, le joystick pilote le bateau : on coupe le rayon de téléportation XRI (arc rouge) qui s'activait en poussant le joystick.
    readonly System.Collections.Generic.List<MonoBehaviour> inputManagers = new System.Collections.Generic.List<MonoBehaviour>();
    readonly System.Collections.Generic.List<GameObject> teleportRays = new System.Collections.Generic.List<GameObject>();

    void SetTeleportRays(bool enable)
    {
        if (!enable)
        {
            inputManagers.Clear();
            teleportRays.Clear();
            if (rig != null)
            {
                foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Name == "ControllerInputActionManager") inputManagers.Add(mb);
                foreach (var r in rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true))
                    if (r.name.Contains("Teleport")) teleportRays.Add(r.gameObject);
            }
            foreach (var m in inputManagers) if (m != null) m.enabled = false;
            foreach (var g in teleportRays) if (g != null) g.SetActive(false);
            Debug.Log("[BoatBoarding] Rayon de téléportation coupé à bord (" + teleportRays.Count + " rayon(s), " + inputManagers.Count + " manager(s))");
        }
        else
        {
            foreach (var m in inputManagers) if (m != null) m.enabled = true;
            inputManagers.Clear();
            teleportRays.Clear();
        }
    }

    void Unboard()
    {
        if (exitPoint != null)
        {
            Vector3 a = seatAnchor.position, b = exitPoint.position;
            a.y = b.y = 0f;
            if (Vector3.Distance(a, b) > exitRadius)
            {
                HUDMessage.Secondary("Ramène le bateau au quai pour descendre", 2.5f);
                return;
            }
        }

        var t = rig.transform;
        t.SetParent(null, true);
        t.rotation = Quaternion.Euler(0f, t.eulerAngles.y, 0f);

        if (exitPoint != null)
        {
            Vector3 d = exitPoint.position - rig.Camera.transform.position;
            d.y = 0f;
            t.position += d;
            t.position = new Vector3(t.position.x, exitPoint.position.y, t.position.z);
        }

        if (locomotion != null) locomotion.SetActive(true);
        SetTeleportRays(true);
        if (cc != null) cc.enabled = true;

        IsAboard = false;
        Debug.Log("[BoatBoarding] DESCENDU");
        HUDMessage.ShowTimed("Tu es descendu", 1.5f);
    }

#if UNITY_EDITOR
    [ContextMenu("Configurer automatiquement (poignées + références)")]
    void AutoSetup()
    {
        Undo.RecordObject(this, "BoatBoarding AutoSetup");
        if (seatAnchor == null) { var s = transform.Find("SeatAnchor"); if (s != null) seatAnchor = s; }
        if (exitPoint == null) { var q = GameObject.Find("QuaiSortie"); if (q != null) exitPoint = q.transform; }

        handles.RemoveAll(h => h == null);
        if (handles.Count == 0)
        {
            handles.Add(CreateHandle("BoardingHandle_L", new Vector3(-0.5f, 1.2f, -2.3f)));
            handles.Add(CreateHandle("BoardingHandle_R", new Vector3(0.5f, 1.2f, -2.3f)));
        }
        EditorUtility.SetDirty(this);
    }

    XRSimpleInteractable CreateHandle(string n, Vector3 localPos)
    {
        var go = new GameObject(n);
        Undo.RegisterCreatedObjectUndo(go, "Create " + n);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var col = go.AddComponent<CapsuleCollider>();
        col.direction = 0; // barre horizontale (axe X)
        col.radius = 0.05f;
        col.height = 0.4f;
        col.isTrigger = false; // nécessaire pour le rayon lointain
        return go.AddComponent<XRSimpleInteractable>();
    }
#endif
}
