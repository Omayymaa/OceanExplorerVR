using UnityEngine;
using UnityEngine.AI;

namespace OceanExplorer.Module4
{
    // Comportement des poissons avec l'AI Navigation :
    // 1. sont attirés par l'hameçon SI l'appât leur plaît  2. nagent au hasard
    [RequireComponent(typeof(NavMeshAgent))]
    public class M4_FishAI : MonoBehaviour
    {
        public float wanderRadius = 15f;
        public float detectRadius = 8f;    // distance à laquelle il sent l'appât
        public float biteDistance = 1.2f;

        NavMeshAgent agent;
        M4_FishSpecies species;            // espèce + appâts préférés
        float baseSpeed;
        float thinkTimer;
        bool caught;
        Vector3 baseScale;                 // taille dans l'eau

        M4_Hook judgedHook;                // dernier hameçon déjà "jugé" par ce poisson
        bool interested;                   // l'appât de cet hameçon lui plaît-il ?
        static float lastHintTime = -10f;  // pour ne pas répéter le message trop souvent

        void Start()
        {
            agent = GetComponent<NavMeshAgent>();
            species = GetComponent<M4_FishSpecies>();
            baseScale = transform.localScale;
            baseSpeed = Random.Range(2f, 4f);
            agent.speed = baseSpeed;
            thinkTimer = Random.Range(0f, 0.25f);   // les poissons ne réfléchissent pas tous à la même image
            Wander();
        }

        void Update()
        {
            if (caught) return;

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;
            thinkTimer = 0.25f;
            agent.speed = baseSpeed;

            // 1. Être attiré par l'hameçon
            M4_Hook hook = M4_Hook.Current;
            if (hook != null && hook.CanBite)
            {
                float d = FlatDistance(hook.transform.position);
                if (d < detectRadius)
                {
                    // Le poisson décide une seule fois par lancer s'il aime l'appât
                    if (judgedHook != hook)
                    {
                        judgedHook = hook;
                        interested = DecideInterest(hook);
                    }

                    if (interested)
                    {
                        if (d < biteDistance) Bite(hook);
                        else GoTo(hook.transform.position);
                        return;
                    }
                }
            }

            // 2. Nager au hasard
            if (!agent.pathPending && agent.remainingDistance < 0.5f) Wander();
        }

        // Plus l'attraction est forte (0 à 1), plus le poisson a de chances de venir
        bool DecideInterest(M4_Hook hook)
        {
            float attraction = species != null ? species.GetAttraction(hook.currentBait) : 1f;
            bool yes = Random.value < attraction;

            if (!yes && species != null && Time.time - lastHintTime > 4f)
            {
                lastHintTime = Time.time;
                M4_PecheManager.Instance.ShowMessage(
                    species.speciesName + " ignore l'appât (" + hook.currentBait + ")... essaie un autre appât !");
            }
            return yes;
        }

        void Wander()
        {
            GoTo(transform.position + Random.insideUnitSphere * wanderRadius);
        }

        void GoTo(Vector3 target)
        {
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, wanderRadius, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }

        void Bite(M4_Hook hook)
        {
            caught = true;
            agent.enabled = false;

            // Le poisson devient enfant de l'hameçon et remonte avec lui
            transform.SetParent(hook.transform, true);
            transform.position = hook.transform.position + Vector3.down * 0.5f;

            hook.AttachFish(this);
        }

        // Le poisson s'échappe de l'hameçon et s'enfuit
        public void Release(Vector3 from)
        {
            transform.SetParent(null, true);
            transform.rotation = Quaternion.identity;
            transform.localScale = baseScale;   // le combat réduit sa taille : il la retrouve
            caught = false;
            agent.enabled = true;

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                agent.Warp(hit.position);

            Vector3 away = transform.position - from; away.y = 0f;
            agent.speed = baseSpeed * 2f;
            GoTo(transform.position + away.normalized * 8f);
            thinkTimer = 2f;   // il ne revient pas tout de suite
        }

        // Distance horizontale (les poissons nagent au fond, l'hameçon est plus haut)
        float FlatDistance(Vector3 p)
        {
            Vector3 a = transform.position; a.y = 0f;
            p.y = 0f;
            return Vector3.Distance(a, p);
        }
    }
}