using UnityEngine;

namespace OceanExplorer
{
    /// <summary>AI traffic vessel cruising along a loop of waypoints (kinematic, collides with the player).</summary>
    [RequireComponent(typeof(FloatingBob))]
    public class TrafficBoat : MonoBehaviour
    {
        public Vector3[] route;
        public float speedKnots = 8f;
        public float turnRate = 12f;
        public float arriveRadius = 25f;
        public ParticleSystem wake;
        int index;
        float heading;
        FloatingBob bob;
        Rigidbody rb;

        void Start()
        {
            bob = GetComponent<FloatingBob>();
            rb = GetComponent<Rigidbody>();
            heading = transform.eulerAngles.y;
            if (route != null && route.Length > 0)
            {
                float best = float.MaxValue;
                for (int i = 0; i < route.Length; i++)
                {
                    float d = (route[i] - transform.position).sqrMagnitude;
                    if (d < best) { best = d; index = i; }
                }
            }
        }

        void Update()
        {
            if (route == null || route.Length == 0) return;
            Vector3 target = route[index];
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.magnitude < arriveRadius) index = (index + 1) % route.Length;
            float desired = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;

            // Simple collision avoidance with the player
            var player = BoatController.Player;
            float speed = speedKnots * 0.5144f;
            if (player != null)
            {
                Vector3 rel = player.transform.position - transform.position;
                rel.y = 0f;
                float ahead = Vector3.Dot(rel, Quaternion.Euler(0f, heading, 0f) * Vector3.forward);
                if (rel.magnitude < 70f && ahead > 0f)
                {
                    desired += 35f; // alter course to starboard (COLREG rule 14 style)
                    speed *= Mathf.Clamp01(rel.magnitude / 70f) * 0.6f + 0.4f;
                }
            }
            heading = Mathf.MoveTowardsAngle(heading, desired, turnRate * Time.deltaTime);
            Vector3 move = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * speed * Time.deltaTime;
            transform.position += move;
            bob.SetYaw(heading);
            if (wake != null)
            {
                var em = wake.emission;
                em.rateOverTime = speed * 4f;
            }
        }

        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[1024];
        static int nextPhase;
        int pinPhase = -1;
        float pinElapsed;

        void LateUpdate()
        {
            // Keep the wake foam on the moving wave surface
            if (wake == null) return;
            if (pinPhase < 0) pinPhase = 1 + nextPhase++ % (BoatEffects.PinInterval - 1); // player boat pins on phase 0
            pinElapsed += Time.deltaTime;
            if (Time.frameCount % BoatEffects.PinInterval != pinPhase) return;
            BoatEffects.PinToSurface(wake, ref buffer, 0.06f, pinElapsed);
            pinElapsed = 0f;
        }
    }
}
