using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Barre de démarrage du moteur (levier à charnière).
/// - On saisit la barre (grip) et on la pousse vers l'AVANT du bateau : au-delà du seuil elle se verrouille en "marche".
/// - On la repousse vers l'arrière pour couper.
/// - Secours : bouton secondaire droit pendant qu'on vise la barre = marche / arrêt.
/// À mettre sur l'objet Motor_StartBar (son pivot est la charnière, axe X local).
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class BoatStartBar : MonoBehaviour
{
    [Header("Levier")]
    [Tooltip("Angle (degrés vers l'avant) à partir duquel la barre se verrouille en marche.")]
    public float onAngle = 30f;
    [Tooltip("Angle maximum vers l'avant.")]
    public float maxForward = 40f;
    [Tooltip("Angle maximum vers l'arrière.")]
    public float maxBackward = 10f;

    [Header("Secours (contrôleur droit)")]
    public InputActionProperty fallbackButton = new InputActionProperty(
        new InputAction("Moteur marche/arrêt (secours)", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}"));

    [Header("Événement")]
    public UnityEvent<bool> onEngineChanged;

    public bool EngineOn { get; private set; }

    /// <summary>Vrai si le contrôleur vise ou tient la barre (sert à empêcher que le bouton secondaire fasse descendre).</summary>
    public static bool IsHovered { get; private set; }

    XRSimpleInteractable interactable;
    Transform boatRoot;
    Quaternion restLocalRot;
    float fwdSign = 1f;          // +1 ou -1 : sens de rotation (autour de X local) qui pousse la barre vers l'avant
    float angle;                 // angle actuel vers l'avant (degrés)
    IXRSelectInteractor holder;
    float grabAngleLever, grabAngleHand;

    void Awake() { interactable = GetComponent<XRSimpleInteractable>(); }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(OnSelectEntered);
        interactable.selectExited.AddListener(OnSelectExited);
        if (fallbackButton.action != null) fallbackButton.action.Enable();
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnSelectEntered);
        interactable.selectExited.RemoveListener(OnSelectExited);
        if (fallbackButton.action != null) fallbackButton.action.Disable();
        IsHovered = false;
    }

    void Start()
    {
        restLocalRot = transform.localRotation;
        var boarding = GetComponentInParent<BoatBoarding>();
        boatRoot = boarding != null ? boarding.transform : transform.root;

        // Dans le repère du parent, le "devant" du bateau est -Z ou +Z selon l'orientation du modèle.
        Vector3 fwdLocal = transform.parent != null ? transform.parent.InverseTransformDirection(boatRoot.forward) : boatRoot.forward;
        // Une rotation positive autour de X fait basculer le haut de la barre (+Y) vers +Z.
        fwdSign = fwdLocal.z >= 0f ? 1f : -1f;
        ApplyAngle(0f);
    }

    void Update()
    {
        IsHovered = interactable.isHovered || holder != null;

        if (holder != null)
        {
            // Position de la main dans le repère du parent, dans le plan perpendiculaire à la charnière (axe X)
            Transform attach = holder.GetAttachTransform(interactable);
            Vector3 p = transform.parent != null ? transform.parent.InverseTransformPoint(attach.position) : attach.position;
            Vector3 v = p - transform.localPosition;
            float handAngle = Mathf.Atan2(v.z, v.y) * Mathf.Rad2Deg * fwdSign;   // positif = vers l'avant
            float target = grabAngleLever + Mathf.DeltaAngle(grabAngleHand, handAngle);
            ApplyAngle(Mathf.Clamp(target, -maxBackward, maxForward));

            // Relâchement automatique (la manette est en mode Toggle) :
            // moteur éteint -> on pousse la barre vers l'avant = marche ; moteur allumé -> on la ramène = arrêt.
            bool done = engineWasOn ? angle <= onAngle * 0.1f : angle >= onAngle * 0.9f;
            if (done && interactable.interactionManager != null)
                interactable.interactionManager.SelectExit(holder as IXRSelectInteractor, interactable);
            return;
        }

        var a = fallbackButton.action;
        if (a != null && a.WasPressedThisFrame() && interactable.isHovered)
        {
            Debug.Log("[BoatStartBar] Bouton secours + survol");
            SetEngine(!EngineOn);
            ApplyAngle(EngineOn ? onAngle : 0f);
        }
    }

    bool engineWasOn;

    void OnSelectEntered(SelectEnterEventArgs args)
    {
        holder = args.interactorObject;
        engineWasOn = EngineOn;
        Transform attach = holder.GetAttachTransform(interactable);
        Vector3 p = transform.parent != null ? transform.parent.InverseTransformPoint(attach.position) : attach.position;
        Vector3 v = p - transform.localPosition;
        grabAngleHand = Mathf.Atan2(v.z, v.y) * Mathf.Rad2Deg * fwdSign;
        grabAngleLever = angle;
        Debug.Log("[BoatStartBar] Barre saisie");
    }

    void OnSelectExited(SelectExitEventArgs args)
    {
        if (holder == null) return;
        holder = null;
        bool on = angle >= onAngle * 0.8f;          // relâchée assez loin vers l'avant -> marche
        SetEngine(on);
        ApplyAngle(on ? onAngle : 0f);              // elle se verrouille (ou revient au repos)
    }

    void SetEngine(bool on)
    {
        if (EngineOn == on) return;
        EngineOn = on;
        Debug.Log(on ? "[BoatStartBar] Moteur démarré" : "[BoatStartBar] Moteur coupé");
        onEngineChanged?.Invoke(on);
    }

    void ApplyAngle(float forwardAngle)
    {
        angle = forwardAngle;
        transform.localRotation = restLocalRot * Quaternion.Euler(forwardAngle * fwdSign, 0f, 0f);
    }
}
// (recompile)
