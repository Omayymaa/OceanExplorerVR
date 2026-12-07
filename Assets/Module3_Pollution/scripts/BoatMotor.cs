using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pilotage du bateau avec le joystick droit, une fois le moteur démarré par le levier (BoatStartBar).
/// - Moteur coupé (ou joueur descendu) : le bateau est verrouillé (BoatBoarding.lockBoatWhileDocked), comme avant.
/// - Moteur démarré + joueur à bord : on déverrouille le Rigidbody et on applique les forces.
///   Joystick avant/arrière = avancer/reculer, gauche/droite = tourner.
/// Utilise les réglages de BoatController (enginePower, reversePower, turnPower). Le calcul de vitesse max,
/// de limites de zone et d'adhérence latérale reste fait par BoatController.FixedUpdate.
/// À mettre sur l'objet Bateau (racine).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BoatMotor : MonoBehaviour
{
    [Header("Entrée (contrôleur droit)")]
    public InputActionProperty stick = new InputActionProperty(
        new InputAction("Pilotage bateau", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}"));
    [Range(0f, 0.5f)] public float deadZone = 0.15f;

    [Header("Arrêt")]
    [Tooltip("Sous cette vitesse (m/s), un bateau moteur coupé se verrouille de nouveau.")]
    public float lockBelowSpeed = 0.2f;

    Rigidbody rb;
    BoatController boat;
    BoatBoarding boarding;
    BoatStartBar bar;
    bool unlocked;
    float nextLog;
    bool lastStickActive;

    void OnEnable() { if (stick.action != null) stick.action.Enable(); }
    void OnDisable()
    {
        if (stick.action != null) stick.action.Disable();
        BoatController.Driving = false;
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        boat = GetComponent<BoatController>();
        boarding = GetComponent<BoatBoarding>();
        bar = GetComponentInChildren<BoatStartBar>(true);

        if (boat == null) Debug.LogWarning("[BoatMotor] BoatController introuvable sur le bateau.");
        if (boarding == null) Debug.LogWarning("[BoatMotor] BoatBoarding introuvable sur le bateau.");
        if (bar == null) Debug.LogWarning("[BoatMotor] BoatStartBar (levier) introuvable dans les enfants du bateau.");
    }

    bool WantsToDrive
    {
        get { return bar != null && boarding != null && bar.EngineOn && boarding.IsAboard; }
    }

    void Update()
    {
        if (boarding == null) return;

        BoatController.Driving = WantsToDrive;

        if (WantsToDrive && !unlocked)
        {
            unlocked = true;
            boarding.lockBoatWhileDocked = false;
            rb.constraints = RigidbodyConstraints.FreezePositionY
                           | RigidbodyConstraints.FreezeRotationX
                           | RigidbodyConstraints.FreezeRotationZ;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            Debug.Log("[BoatMotor] Bateau déverrouillé : on peut piloter");
        }
        else if (!WantsToDrive && unlocked && rb.linearVelocity.magnitude < lockBelowSpeed)
        {
            unlocked = false;
            boarding.lockBoatWhileDocked = true;      // BoatBoarding refige le bateau à sa position
            Debug.Log("[BoatMotor] Bateau verrouillé (moteur coupé ou joueur descendu)");
        }
    }

    float nextColLog;
    // DIAGNOSTIC TEMPORAIRE : dit quel objet touche (et peut bloquer) le bateau.
    void OnCollisionStay(Collision c)
    {
        if (!unlocked || Time.time < nextColLog) return;
        nextColLog = Time.time + 2f;
        Debug.Log("[BoatMotor] CONTACT avec \"" + c.collider.name + "\" (objet " + c.collider.transform.root.name + "/" + c.collider.gameObject.name + ", " + c.contactCount + " points)");
    }

    void FixedUpdate()
    {
        if (!unlocked || !WantsToDrive || boat == null) return;
        if (BoatAutoApproach.Instance != null && BoatAutoApproach.Instance.Target != null) return;   // approche auto : le joystick ne pousse plus le bateau

        // Joystick : l'ancienne action (manette droite) OU la lecture tolérante (droite/gauche, Primary/Secondary) ; la plus forte gagne.
        Vector2 s = stick.action != null ? stick.action.ReadValue<Vector2>() : Vector2.zero;
        Vector2 s2 = BoatStickInput.Read();
        if (s2.sqrMagnitude > s.sqrMagnitude) s = s2;

        bool stickActive = s.magnitude > deadZone;
        if (stickActive != lastStickActive)
        {
            lastStickActive = stickActive;
            Debug.Log("[BoatMotor] Joystick " + (stickActive ? "ACTIF" : "relâché") + " (" + s.x.ToString("F2") + ", " + s.y.ToString("F2") + ")");
        }

        if (Time.time >= nextLog)
        {
            nextLog = Time.time + 2f;
            Debug.Log("[BoatMotor] joystick=(" + s.x.ToString("F2") + ", " + s.y.ToString("F2") + "), vitesse=" +
                      rb.linearVelocity.magnitude.ToString("F2") + " m/s, kinematic=" + rb.isKinematic + ", contraintes=" + rb.constraints + ", pos=" + rb.position.ToString("F1") + ", avant=" + transform.forward.ToString("F2") + ", sleeping=" + rb.IsSleeping());
        }

        float v = Mathf.Abs(s.y) > deadZone ? s.y : 0f;
        float h = Mathf.Abs(s.x) > deadZone ? s.x : 0f;

        if (v > 0f) rb.AddForce(transform.forward * v * boat.enginePower);
        else if (v < 0f) rb.AddForce(transform.forward * v * boat.reversePower);

        float fs = Vector3.Dot(rb.linearVelocity, transform.forward);
        float turnFactor = Mathf.Clamp(fs / 3f, -1f, 1f);
        if (Mathf.Abs(turnFactor) < 0.35f) turnFactor = 0.35f;
        rb.AddTorque(Vector3.up * h * boat.turnPower * turnFactor);
    }
}
