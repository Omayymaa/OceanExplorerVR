using OceanExplorer.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module2
{
    // Nage avec les mains : on bouge les manettes pour "pousser l'eau".
    // Par défaut, le plongeur avance dans le sens opposé au mouvement de la main (vraie brasse),
    // puis glisse (inertie de l'eau). Immobile : il s'arrête et reste stable.
    // Aucun clavier requis : tout se fait avec les manettes. À placer sur l'objet "Diver".
    public class M2_HandSwim : MonoBehaviour
    {
        [Header("Mains (auto-détectées si vides)")]
        public Transform leftHand;
        public Transform rightHand;

        [Header("Nage")]
        [Tooltip("Force de la poussée : plus grand = plus puissant.")]
        public float strokePower = 2.5f;
        [Tooltip("Vitesse minimale de la main (m/s) pour compter comme une brasse. Monte à 0.15 en vrai casque pour ignorer les tremblements.")]
        public float minHandSpeed = 0.08f;
        [Tooltip("Vitesse maximale du plongeur (m/s).")]
        public float maxSpeed = 2.5f;
        [Tooltip("Résistance de l'eau : plus c'est grand, plus on s'arrête vite.")]
        public float drag = 1.5f;

        [Header("Grip")]
        [Tooltip("Si coché, il faut serrer le grip de la manette pour nager.")]
        public bool needGrip = false;
        [Tooltip("Seuil du grip (0 à 1) pour considérer la main comme fermée.")]
        public float gripThreshold = 0.5f;

        [Header("Test simulateur")]
        [Tooltip("Si coché, le plongeur va dans le MÊME sens que la main (Z = avancer). Décoche pour la vraie brasse.")]
        public bool followHand = false;

        [Header("Limites")]
        [Tooltip("Empêche de traverser le sol et les rochers.")]
        public bool collide = true;
        public float collisionRadius = 0.3f;     // Rayon de la "bulle" du plongeur (mètres)
        public float maxRise = 10f;              // Hauteur maximale au-dessus du point de départ (mètres)
        public float maxDive = 10f;              // Profondeur maximale sous le point de départ (mètres)

        [Header("Zone de nage (limites du monde)")]
        [Tooltip("Si coché, le plongeur ne peut pas sortir de la zone du récif.")]
        public bool limitArea = true;
        [Tooltip("Coin minimum de la zone (X, Z), en mètres du monde.")]
        public Vector2 areaMinXZ = new Vector2(14f, 14f);
        [Tooltip("Coin maximum de la zone (X, Z), en mètres du monde.")]
        public Vector2 areaMaxXZ = new Vector2(86f, 86f);

        // Vitesse actuelle (lecture seule, utile pour d'autres scripts : bulles, sons...)
        public Vector3 Velocity => velocity;

        InputAction leftGrip, rightGrip;         // Grips des deux manettes
        Vector3 velocity;                        // Vitesse du plongeur (monde)
        Vector3 prevLeft, prevRight;             // Position précédente des mains (repère du Diver)
        bool wasLeft, wasRight;                  // Main active à l'image précédente
        float startY;                            // Hauteur de départ
        Transform head;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            // Grip : axe (0 à 1) + bouton en secours, pour fonctionner aussi avec le simulateur
            leftGrip = new InputAction("SwimLeftGrip", InputActionType.Value);
            leftGrip.AddBinding("<XRController>{LeftHand}/grip");
            leftGrip.AddBinding("<XRController>{LeftHand}/gripPressed");

            rightGrip = new InputAction("SwimRightGrip", InputActionType.Value);
            rightGrip.AddBinding("<XRController>{RightHand}/grip");
            rightGrip.AddBinding("<XRController>{RightHand}/gripPressed");
        }

        void OnEnable() { leftGrip.Enable(); rightGrip.Enable(); }
        void OnDisable() { leftGrip.Disable(); rightGrip.Disable(); }

        void Start()
        {
            startY = transform.position.y;

            // Retrouve les manettes sous le Diver
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (leftHand == null && t.name == "Left Controller") leftHand = t;
                if (rightHand == null && t.name == "Right Controller") rightHand = t;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (head == null && Camera.main != null) head = Camera.main.transform;

            // Pendant le quiz, on ne nage pas : on glisse jusqu'à l'arrêt
            bool blocked = M2_Quiz.Active;

            // Poussée des deux mains
            Vector3 push = Vector3.zero;
            int hands = 0;
            hands += Stroke(leftHand, leftGrip, ref prevLeft, ref wasLeft, dt, blocked, ref push);
            hands += Stroke(rightHand, rightGrip, ref prevRight, ref wasRight, dt, blocked, ref push);

            if (hands > 0)
            {
                // Moyenne des mains, un peu plus de puissance avec les deux mains
                Vector3 target = push / hands * (hands == 2 ? 1.3f : 1f);
                velocity = Vector3.Lerp(velocity, target, 1f - Mathf.Exp(-12f * dt));   // Accélération douce
            }
            else
            {
                velocity *= Mathf.Exp(-(blocked ? 4f : drag) * dt);                      // Glisse puis s'arrête
                if (velocity.sqrMagnitude < 0.0004f) velocity = Vector3.zero;            // Immobile = stable, sans dérive
            }

            velocity = Vector3.ClampMagnitude(velocity, maxSpeed);

            // Déplacement avec collisions
            Vector3 step = velocity * dt;
            if (collide) step = AvoidObstacles(step);
            transform.position += step;

            // Limites haut / bas
            Vector3 p = transform.position;
            float clamped = Mathf.Clamp(p.y, startY - maxDive, startY + maxRise);
            if (!Mathf.Approximately(clamped, p.y))
            {
                p.y = clamped;
                transform.position = p;
                velocity.y = 0f;
            }

            // Limites horizontales : on reste dans la zone du récif (on glisse le long du bord)
            if (limitArea)
            {
                p = transform.position;
                float cx = Mathf.Clamp(p.x, areaMinXZ.x, areaMaxXZ.x);
                float cz = Mathf.Clamp(p.z, areaMinXZ.y, areaMaxXZ.y);
                if (!Mathf.Approximately(cx, p.x)) { p.x = cx; velocity.x = 0f; }
                if (!Mathf.Approximately(cz, p.z)) { p.z = cz; velocity.z = 0f; }
                transform.position = p;
            }
        }

        // Calcule la poussée d'une main (renvoie 1 si la main nage cette image, sinon 0)
        int Stroke(Transform hand, InputAction grip, ref Vector3 prev, ref bool was, float dt, bool blocked, ref Vector3 sum)
        {
            if (hand == null) return 0;

            // La main est "active" : toujours, ou seulement grip serré si needGrip est coché
            bool active = !blocked && (!needGrip || grip.ReadValue<float>() > gripThreshold);
            Vector3 local = transform.InverseTransformPoint(hand.position);   // Position de la main dans le repère du Diver
            int result = 0;

            if (active && was)
            {
                // Vitesse de la main (monde)
                Vector3 handVelocity = transform.TransformVector(local - prev) / dt;
                if (handVelocity.magnitude >= minHandSpeed)
                {
                    // Vraie brasse : l'eau pousse le plongeur dans le sens opposé à la main
                    sum += (followHand ? handVelocity : -handVelocity) * strokePower;
                    result = 1;
                }
            }

            prev = local;
            was = active;
            return result;
        }

        // Empêche de traverser le sol et les rochers : glisse le long de la surface touchée
        Vector3 AvoidObstacles(Vector3 step)
        {
            if (step.sqrMagnitude < 1e-8f) return step;

            Vector3 origin = head != null ? head.position : transform.position + Vector3.up * 1.5f;
            Vector3 dir = step.normalized;
            float dist = step.magnitude + 0.05f;

            int count = Physics.SphereCastNonAlloc(origin, collisionRadius, dir, hits, dist, ~0, QueryTriggerInteraction.Ignore);

            // Obstacle le plus proche (on ignore le plongeur lui-même et les animaux)
            float nearest = float.MaxValue;
            RaycastHit best = default;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance <= 0.001f) continue;                               // Déjà à l'intérieur : on ne bloque pas
                if (h.collider.transform.IsChildOf(transform)) continue;          // Notre propre rig
                if (h.collider.GetComponentInParent<SpeciesData>() != null) continue;   // Poissons et crabes : on passe à travers
                if (h.distance < nearest) { nearest = h.distance; best = h; }
            }

            if (nearest < float.MaxValue && Vector3.Dot(step, best.normal) < 0f)
            {
                velocity = Vector3.ProjectOnPlane(velocity, best.normal);          // Glisse le long de la surface
                step = Vector3.ProjectOnPlane(step, best.normal);
            }
            return step;
        }
    }
}