using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Étape 3 (2/2) : approche automatique du bateau vers un déchet CONFIRMÉ (gâchette droite, voir BoatTargetArc).
/// - Le bateau tourne d'abord vers le déchet, puis avance de façon fluide, ralentit et s'arrête
///   quand le déchet est à "stopDistance" mètres de la fixation du skimmer (ANC_SkimmerMount, à l'avant).
/// - Annulée tout de suite si : moteur coupé / joueur descendu, joystick droit bougé (pilotage manuel), ou déchet disparu.
/// - Utilise le Rigidbody et les réglages de BoatController (puissance, vitesse max, limites de la mer).
/// </summary>
public class BoatAutoApproach : MonoBehaviour
{
    public static BoatAutoApproach Instance;

    [Header("Arrêt")]
    [Tooltip("Distance (m) entre la fixation du skimmer (avant du bateau) et le déchet quand le bateau s'arrête.")]
    public float stopDistance = 3f;

    [Header("Mouvement")]
    [Range(0.2f, 1f)] public float cruiseSpeedRatio = 0.9f;   // part de maxSpeed utilisée en croisière
    public float slowDownDistance = 12f;                        // début du ralentissement
    public float turnFirstAngle = 50f;                         // au-delà, on tourne avant d'avancer
    public float turnFullAngle = 35f;                          // angle d'erreur pour virer à pleine vitesse
    public float maxTurnRate = 45f;                            // degrés par seconde
    public float acceleration = 6f;                          // m/s² (changement de vitesse)

    [Header("Annulation (joystick droit)")]
    public InputActionProperty stick = new InputActionProperty(
        new InputAction("Annuler approche", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}"));
    [Range(0.1f, 0.9f)] public float cancelDeadZone = 0.2f;

    public WasteItem Target { get; private set; }

    Rigidbody rb;
    BoatController boat;
    Transform skimmerMount;
    float nextLog;
    bool stickReleased;

    void Awake() { Instance = this; }
    void OnEnable() { if (stick.action != null) stick.action.Enable(); }
    void OnDisable() { if (stick.action != null) stick.action.Disable(); Target = null; }

    void Start()
    {
        boat = BoatController.Instance;
        if (boat != null)
        {
            rb = boat.GetComponent<Rigidbody>();
            skimmerMount = FindDeep(boat.transform, "ANC_SkimmerMount");
        }
        if (skimmerMount == null && boat != null) skimmerMount = boat.transform;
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

    /// <summary>Appelé UNIQUEMENT à la confirmation par la gâchette.</summary>
    public void GoTo(WasteItem w)
    {
        if (w == null || !BoatController.Driving) return;
        Target = w;
        stickReleased = false;   // on attend que le joystick soit relâché avant de pouvoir annuler
        HUDMessage.ShowTimed("Cap confirmé : " + w.displayName + "\nLe bateau s'approche (joystick droit = reprendre la main)", 3f);
        Debug.Log("[BoatAutoApproach] Cap confirmé sur " + w.displayName);
    }

    public void Cancel(string reason)
    {
        if (Target == null) return;
        Target = null;
        Debug.Log("[BoatAutoApproach] Annulée : " + reason);
        HUDMessage.ShowTimed(reason, 2.5f);
    }

    void Update()
    {
        if (Target == null) return;

        if (!BoatController.Driving) { Cancel("Moteur coupé : approche annulée"); return; }
        if (Target.sorted || !Target.gameObject.activeInHierarchy) { Cancel("Déchet disparu : approche annulée"); return; }

        Vector2 s = stick.action != null ? stick.action.ReadValue<Vector2>() : Vector2.zero;
        Vector2 s2 = BoatStickInput.Read();
        if (s2.sqrMagnitude > s.sqrMagnitude) s = s2;
        if (s.magnitude <= cancelDeadZone) stickReleased = true;
        else if (stickReleased) Cancel("Pilotage manuel : approche annulée");
    }

    void FixedUpdate()
    {
        if (Target == null || rb == null || boat == null) return;
        if (!BoatController.Driving) return;

        Vector3 toT = Target.transform.position - rb.position;
        toT.y = 0f;

        Vector3 mountPos = skimmerMount != null ? skimmerMount.position : rb.position;
        Vector3 mountToT = Target.transform.position - mountPos;
        mountToT.y = 0f;
        float distMount = mountToT.magnitude;

        // Arrivé : le déchet est à portée du skimmer.
        if (distMount <= stopDistance)
        {
            Debug.Log("[BoatAutoApproach] Arrivé : déchet à portée du skimmer");
            HUDMessage.ShowTimed("Déchet à portée du skimmer", 3f);
            Target = null;
            return;
        }

        // Rotation : on pointe l'avant du bateau vers le déchet, avec une vitesse de virage limitée (fluide).
        Vector3 fwd = boat.transform.forward;   // orientation réelle du BATEAU (pas celle de cet objet)
        fwd.y = 0f;
        float err = Vector3.SignedAngle(fwd, toT, Vector3.up);          // -180..180, positif = tourner à droite
        float rate = Mathf.Clamp(err / turnFullAngle, -1f, 1f) * maxTurnRate;   // degrés par seconde
        rb.angularVelocity = new Vector3(0f, rate * Mathf.Deg2Rad, 0f);   // vitesse de rotation donnée directement à la physique

        // Avance : seulement si on est à peu près dans la bonne direction, vitesse décroissante près de la cible.
        float align = Mathf.Abs(err) > turnFirstAngle ? 0f : Mathf.Cos(err * Mathf.Deg2Rad);
        float remaining = Mathf.Max(0f, distMount - stopDistance);
        float speedRatio = Mathf.Clamp01(remaining / slowDownDistance);
        float desired = boat.maxSpeed * cruiseSpeedRatio * Mathf.Max(0.15f, speedRatio) * align;

        Vector3 v = rb.linearVelocity;
        Vector3 horiz = new Vector3(v.x, 0f, v.z);
        Vector3 wanted = fwd.normalized * desired;
        horiz = Vector3.MoveTowards(horiz, wanted, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(horiz.x, v.y, horiz.z);

        if (Time.time >= nextLog)
        {
            nextLog = Time.time + 2f;
            Debug.Log("[BoatAutoApproach] distance=" + distMount.ToString("F1") + " m, angle=" + err.ToString("F0") +
                      "°, tourne à "+rate.ToString("F0")+"°/s, vitesse RÉELLE=" + rb.linearVelocity.magnitude.ToString("F2") + " m/s, verrou=" + (boat.GetComponent<BoatBoarding>() != null && boat.GetComponent<BoatBoarding>().lockBoatWhileDocked) + ", kinematic=" + rb.isKinematic + ", vitesse voulue=" + desired.ToString("F1") + " m/s");
        }
    }
}
