using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// TEMPORAIRE (Étape 1 - décision 3) : sert uniquement à tester que le joueur suit le bateau
/// et que la descente est refusée quand le bateau est loin du quai.
/// À retirer quand le vrai moteur existera.
/// À bord, bouton principal du contrôleur droit (touche 1 du simulateur) :
///  - 1er appui : le bateau avance tout droit de "distance" mètres puis s'arrête ;
///  - 2e appui  : il revient à sa position de départ.
/// Aucune touche clavier lue ici.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BoatTestMover : MonoBehaviour
{
    public float distance = 10f;
    public float speed = 1.5f;

    public InputActionProperty moveButton = new InputActionProperty(
        new InputAction("Déplacer bateau (test)", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}"));

    enum State { Home, MovingOut, Far, MovingBack }
    State state = State.Home;

    Rigidbody rb;
    BoatBoarding boarding;
    BoatController bc;
    float homeZ, farZ;

    void OnEnable()  { if (moveButton.action != null) moveButton.action.Enable(); }
    void OnDisable() { if (moveButton.action != null) moveButton.action.Disable(); }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        boarding = GetComponent<BoatBoarding>();
        bc = GetComponent<BoatController>();
        if (boarding == null) Debug.LogWarning("[BoatTestMover] BoatBoarding introuvable sur Bateau.");
    }

    void Update()
    {
        var a = moveButton.action;
        if (a == null || !a.WasPressedThisFrame()) return;
        if (boarding == null || !boarding.IsAboard) { Debug.Log("[BoatTestMover] Monte à bord d'abord."); return; }

        if (state == State.Home) Begin(State.MovingOut);
        else if (state == State.Far) Begin(State.MovingBack);
    }

    void Begin(State s)
    {
        if (s == State.MovingOut)
        {
            // Le bateau est recalé à limitZ.x par BoatController : on part de la vraie position.
            homeZ = Mathf.Max(rb.position.z, bc != null ? bc.limitZ.x : rb.position.z);
            farZ = homeZ + distance;
        }
        state = s;
        boarding.lockBoatWhileDocked = false;   // on débloque le bateau
        rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        Debug.Log("[BoatTestMover] " + (s == State.MovingOut ? "Le bateau avance..." : "Le bateau revient..."));
    }

    void FixedUpdate()
    {
        if (state != State.MovingOut && state != State.MovingBack) return;

        float dir = state == State.MovingOut ? 1f : -1f;
        rb.linearVelocity = new Vector3(0f, 0f, dir * speed);

        bool arrived = state == State.MovingOut ? rb.position.z >= farZ : rb.position.z <= homeZ + 0.02f;
        if (!arrived) return;

        rb.linearVelocity = Vector3.zero;
        boarding.lockBoatWhileDocked = true;    // on reverrouille (BoatBoarding re-gèle le bateau)
        state = state == State.MovingOut ? State.Far : State.Home;
        Debug.Log("[BoatTestMover] Arrêté à z=" + rb.position.z.ToString("F2") + (state == State.Far ? " (loin du quai)" : " (retour)"));
    }
}
