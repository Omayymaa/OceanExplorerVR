using UnityEngine;
using UnityEngine.AI;

// Routine d'un NPC assis : Sitting Idle -> Stand Up -> marche (NavMeshAgent) jusqu'a l'objet
// -> s'arrete devant -> se tourne vers l'objet -> PickingUp -> Idle.
// Utilise uniquement les animations deja presentes dans NPC_Animator (Sitting Idle, Stand Up,
// Walking/Idle via le parametre Speed, PickingUp via le bool PickingUp).
[RequireComponent(typeof(Animator))]
public class NPCFetchRoutine : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Delai en secondes avant de se lever")]
    public float sitDuration = 10f;
    [Tooltip("Duree de l'animation Stand Up (secondes) avant de commencer a marcher")]
    public float standUpDuration = 4.8f;
    [Tooltip("Duree de l'animation PickingUp (secondes) avant de repasser en Idle")]
    public float pickUpDuration = 5.3f;

    [Header("Objet a ramasser")]
    public Transform target;
    [Tooltip("Distance d'arret du NavMeshAgent devant l'objet (m)")]
    public float standDistance = 0.8f;
    [Tooltip("Distance finale NPC-objet pour se baisser (m) : derniers pas hors NavMesh, en ligne droite")]
    public float pickUpDistance = 0.5f;
    public float approachSpeed = 0.8f;

    [Header("Deplacement")]
    public float walkSpeed = 1.5f;
    [Tooltip("Valeur du parametre Speed de l'Animator quand l'agent marche a walkSpeed")]
    public float walkAnimSpeed = 3.5f;
    public float arriveDistance = 0.15f;
    public float turnSpeed = 180f;

    [Header("Objet tenu apres le ramassage")]
    public bool carryTarget = true;
    [Tooltip("Secondes apres le debut de PickingUp avant que l'objet suive la main")]
    public float grabTime = 2.4f;
    [Tooltip("Reglage fin (monde) : l'anse de l'objet est placee automatiquement dans la main droite")]
    public Vector3 handOffset = Vector3.zero;

    enum State { Sitting, StandingUp, Walking, Facing, Approaching, PickingUp, Done }

    Animator animator;
    NavMeshAgent agent;
    State state = State.Sitting;
    float timer;
    bool grabbed;
    Transform carried;
    Vector3 gripLocal; // point d'accroche (haut/centre de l'objet) par rapport a son pivot
    Transform hand;
    Quaternion targetRotation;

    void Awake()
    {
        animator = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
        if (agent == null)
        {
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f;
            agent.height = 1f;
        }
        agent.enabled = false; // ne pas deplacer le NPC assis
        if (target != null) targetRotation = target.rotation;
    }

    void Update()
    {
        timer += Time.deltaTime;
        switch (state)
        {
            case State.Sitting:
                if (timer >= sitDuration)
                {
                    animator.SetBool("Sitting", false);
                    timer = 0f;
                    state = State.StandingUp;
                }
                break;

            case State.StandingUp:
                if (timer >= standUpDuration) StartWalking();
                break;

            case State.Walking:
                UpdateWalking();
                break;

            case State.Facing:
                if (FaceTarget()) StartApproach();
                break;

            case State.Approaching:
                UpdateApproach();
                break;

            case State.PickingUp:
                // le bool n'est maintenu que le temps de declencher la transition
                if (timer > 0.3f) animator.SetBool("PickingUp", false);
                if (timer >= pickUpDuration)
                {
                    animator.SetBool("PickingUp", false);
                    animator.SetFloat("Speed", 0f);
                    state = State.Done;
                }
                break;
        }
    }

    [Header("Pieds / sol")]
    [Tooltip("Recale la hauteur du NPC sur le sable a chaque frame (le NavMesh n'est pas a hauteur constante)")]
    public bool snapToGround = true;
    [Tooltip("Hauteur au-dessus du sol (m)")]
    public float groundClearance = 0.01f;
    public float groundSmoothing = 25f;

    // Le NavMesh flotte au-dessus du sable a une hauteur variable : on recale la hauteur
    // de l'objet racine sur la surface sous ses pieds (surface la plus haute sous root+0.35 m).
    float snappedY = float.NaN;

    void SnapToGround()
    {
        Vector3 pos = transform.position;
        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 0.35f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.transform.IsChildOf(transform)) continue;
            if (target != null && h.transform.IsChildOf(target)) continue;
            float wanted = h.point.y + groundClearance;
            if (float.IsNaN(snappedY)) snappedY = wanted;
            snappedY = Mathf.Lerp(snappedY, wanted, 1f - Mathf.Exp(-groundSmoothing * Time.deltaTime));
            pos.y = snappedY; // l'agent reecrit la hauteur du NavMesh a chaque frame : on garde notre propre valeur lissee
            transform.position = pos;
            return;
        }
    }

    void LateUpdate()
    {
        if (snapToGround && state >= State.Walking) SnapToGround();
        if (!carryTarget || target == null) return;
        if (state == State.PickingUp && !grabbed && timer >= grabTime) Grab();
        if (grabbed && carried != null && hand != null)
        {
            carried.position = hand.position - gripLocal + handOffset;
            carried.rotation = targetRotation;
        }
    }

    // Attention : l'objet doit avoir "Batching Static" decoche, sinon il ne bouge pas a l'execution.
    void Grab()
    {
        grabbed = true;
        carried = target;
        Renderer[] rs = target.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            gripLocal = new Vector3(b.center.x - target.position.x, b.max.y - target.position.y, b.center.z - target.position.z);
        }
    }

    void StartWalking()
    {
        if (target == null)
        {
            state = State.Done;
            return;
        }

        NavMeshHit hit;
        if (!NavMesh.SamplePosition(transform.position, out hit, 3f, NavMesh.AllAreas))
        {
            Debug.LogWarning("[NPCFetchRoutine] Aucun NavMesh proche du NPC : bake la NavMesh.");
            state = State.Done;
            return;
        }

        agent.enabled = true;
        agent.Warp(hit.position);
        agent.speed = walkSpeed;
        agent.stoppingDistance = arriveDistance;
        agent.updateRotation = true;
        agent.angularSpeed = turnSpeed;

        // point d'arret : a standDistance de l'objet, du cote d'ou le NPC arrive
        Vector3 from = hit.position - target.position;
        from.y = 0f;
        Vector3 desired = target.position + (from.sqrMagnitude > 0.0001f ? from.normalized : Vector3.forward) * standDistance;
        NavMeshHit stop;
        Vector3 dest = NavMesh.SamplePosition(desired, out stop, 2.5f, NavMesh.AllAreas) ? stop.position : desired;
        agent.SetDestination(dest);
        timer = 0f;
        state = State.Walking;
    }

    void UpdateWalking()
    {
        if (agent.pathPending) return;

        float speedRatio = walkSpeed > 0f ? agent.velocity.magnitude / walkSpeed : 0f;
        animator.SetFloat("Speed", speedRatio * walkAnimSpeed);

        if (agent.pathStatus == NavMeshPathStatus.PathInvalid ||
            agent.pathStatus == NavMeshPathStatus.PathPartial && agent.remainingDistance <= agent.stoppingDistance + 0.05f ||
            agent.remainingDistance <= agent.stoppingDistance)
        {
            agent.ResetPath();
            agent.updateRotation = false;
            animator.SetFloat("Speed", 0f);
            state = State.Facing;
        }
    }

    // Tourne vers l'objet ; renvoie true quand l'orientation est atteinte
    bool FaceTarget()
    {
        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return true;
        Quaternion want = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
        return Quaternion.Angle(transform.rotation, want) < 3f;
    }

    void StartApproach()
    {
        if (agent != null) agent.enabled = false;
        state = State.Approaching;
    }

    // Derniers pas en ligne droite (le NavMesh s'arrete autour de l'objet)
    void UpdateApproach()
    {
        Vector3 flat = target.position - transform.position;
        flat.y = 0f;
        float dist = flat.magnitude;
        if (dist <= pickUpDistance + 0.02f)
        {
            animator.SetFloat("Speed", 0f);
            StartPickUp();
            return;
        }
        animator.SetFloat("Speed", walkSpeed > 0f ? approachSpeed / walkSpeed * walkAnimSpeed : 0f);
        transform.position += flat.normalized * Mathf.Min(approachSpeed * Time.deltaTime, dist - pickUpDistance);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.deltaTime);
    }

    void StartPickUp()
    {
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        animator.SetBool("PickingUp", true);
        timer = 0f;
        state = State.PickingUp;
    }
}
