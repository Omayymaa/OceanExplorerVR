using UnityEngine;
using UnityEngine.AI;

// Routine de Dryce : assis (Sitting Idle), apres un delai fixe il se leve (Stand Up),
// puis marche (NavMeshAgent) jusqu'au point d'arret devant Remy, s'arrete, regarde Remy
// et repasse en Idle. Le parametre Speed de NPC_Animator pilote Idle/Walking.
[RequireComponent(typeof(Animator))]
public class DryceRoutine : MonoBehaviour
{
    [Header("Timing")]
    [Tooltip("Delai en secondes avant de se lever")]
    public float sitDuration = 25f;
    [Tooltip("Duree de l'animation Stand Up (secondes) avant de commencer a marcher")]
    public float standUpDuration = 4.8f;

    [Header("Deplacement")]
    public Transform stopPoint;
    [Tooltip("Objet a regarder une fois arrive (Remy)")]
    public Transform lookAtTarget;
    public float walkSpeed = 1.5f;
    [Tooltip("Valeur du parametre Speed de l'Animator quand l'agent marche a walkSpeed")]
    public float walkAnimSpeed = 3.5f;
    public float arriveDistance = 0.15f;
    public float turnSpeed = 180f;

    enum State { Sitting, StandingUp, Walking, Arrived }

    Animator animator;
    NavMeshAgent agent;
    State state = State.Sitting;
    float timer;

    void Awake()
    {
        animator = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false; // ne pas deplacer l'NPC assis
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
                if (timer >= standUpDuration)
                {
                    StartWalking();
                }
                break;

            case State.Walking:
                UpdateWalking();
                break;

            case State.Arrived:
                FaceTarget();
                break;
        }
    }

    void StartWalking()
    {
        if (agent == null || stopPoint == null)
        {
            state = State.Arrived;
            return;
        }

        NavMeshHit hit;
        if (!NavMesh.SamplePosition(transform.position, out hit, 3f, NavMesh.AllAreas))
        {
            Debug.LogWarning("[DryceRoutine] Aucun NavMesh proche de Dryce : bake la NavMesh.");
            state = State.Arrived;
            return;
        }

        agent.enabled = true;
        agent.Warp(hit.position);
        agent.speed = walkSpeed;
        agent.stoppingDistance = arriveDistance;
        agent.updateRotation = true;
        agent.angularSpeed = turnSpeed;
        agent.SetDestination(stopPoint.position);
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
            animator.SetFloat("Speed", 0f);
            state = State.Arrived;
        }
    }

    void FaceTarget()
    {
        if (lookAtTarget == null) return;
        Vector3 dir = lookAtTarget.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
    }
}
