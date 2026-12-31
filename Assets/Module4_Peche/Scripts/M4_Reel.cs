using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Moulinet : mesure les cercles que fait la main gauche près de la canne et fait tourner la manivelle.
    // Au simulateur (sans casque) : maintenir la touche F remplace le geste.
    // (Pas la touche R : le XR Interaction Simulator l'utilise déjà pour remettre les manettes à zéro.)
    public class M4_Reel : MonoBehaviour
    {
        [Header("Pièces")]
        public Transform leftHand;              // Left Controller
        public Transform crank;                 // Manivelle (tourne autour de son axe X)
        public Transform spool;                 // Bobine (tourne autour de son axe Z)

        [Header("Geste : cercles avec la main gauche")]
        public float engageDistance = 0.45f;    // la main doit être à moins de 45 cm du moulinet
        public float minHandSpeed = 0.10f;      // m/s : en dessous, la main est considérée immobile
        public float maxTurns = 3.5f;           // tours par seconde maximum

        [Header("Test sans casque")]
        public Key testKey = Key.F;             // maintenir = mouliner
        public float testTurns = 1.3f;          // vitesse avec la touche (tours par seconde)
        public float testHold = 0.3f;           // appuyer plusieurs fois de suite marche aussi bien que maintenir

        // Vitesse actuelle, en tours par seconde (toujours positive)
        public float TurnsPerSecond { get; private set; }

        // Remontée automatique de la ligne (sans poisson) : la manivelle tourne toute seule
        [HideInInspector] public float autoTurns;

        Vector3 lastPos;
        Vector2 smoothVel;
        bool hasLast;
        float signedTurns;
        float crankAngle;
        float keyTimer;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float target = Mathf.Abs(HandTurns(dt));

            Keyboard kb = Keyboard.current;
            keyTimer = kb != null && kb[testKey].isPressed ? testHold : keyTimer - dt;
            if (keyTimer > 0f) target = Mathf.Max(target, testTurns);

            TurnsPerSecond = Mathf.MoveTowards(TurnsPerSecond, Mathf.Min(target, maxTurns), 6f * dt);
            if (TurnsPerSecond < 0.05f && target < 0.05f) TurnsPerSecond = 0f;

            // Transformations : la manivelle et la bobine tournent
            crankAngle = Mathf.Repeat(crankAngle + Mathf.Max(TurnsPerSecond, autoTurns) * 360f * dt, 360f);
            if (crank != null) crank.localRotation = Quaternion.Euler(crankAngle, 0f, 0f);
            if (spool != null) spool.localRotation = Quaternion.Euler(0f, 0f, crankAngle * 2f);
        }

        // Quand la main fait un cercle, la direction de son mouvement tourne de 360°.
        // On mesure cette rotation : le cercle peut donc être petit, grand, ou un peu à côté du moulinet.
        float HandTurns(float dt)
        {
            float raw = 0f;
            bool near = leftHand != null && leftHand.gameObject.activeInHierarchy &&
                        Vector3.Distance(leftHand.position, transform.position) < engageDistance;
            if (near)
            {
                // Position de la main vue depuis la canne : plan du cercle = avant / haut
                Vector3 p = Quaternion.Inverse(transform.rotation) * (leftHand.position - transform.position);
                if (hasLast)
                {
                    Vector2 vel = new Vector2(p.z - lastPos.z, p.y - lastPos.y) / dt;
                    Vector2 previous = smoothVel;
                    smoothVel = Vector2.Lerp(smoothVel, vel, 1f - Mathf.Exp(-25f * dt));

                    if (previous.magnitude > minHandSpeed && smoothVel.magnitude > minHandSpeed)
                    {
                        float a = Vector2.SignedAngle(previous, smoothVel);
                        if (Mathf.Abs(a) < 80f) raw = a / 360f / dt;   // un demi-tour brusque n'est pas un cercle
                    }
                }
                lastPos = p;
                hasLast = true;
            }
            else
            {
                hasLast = false;
                smoothVel = Vector2.zero;
            }

            // Lissage AVEC le signe : un simple va-et-vient de la main s'annule
            signedTurns = Mathf.Lerp(signedTurns, raw, 1f - Mathf.Exp(-6f * dt));
            return signedTurns;
        }
    }
}
