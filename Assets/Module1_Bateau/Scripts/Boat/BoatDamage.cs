using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Handles the player boat collisions: hull damage, impact sound, spray, camera shake and
    /// grounding (continuous contact with the seabed / beach).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BoatDamage : MonoBehaviour
    {
        public float minImpactSpeed = 0.8f;
        public float damagePerMs = 6f;
        public float severeThreshold = 4.5f;
        public float groundingDamagePerSecond = 1.5f;
        public ParticleSystem impactSpray;

        [Tooltip("La coque ne descend jamais plus bas : un choc fait perdre des points, mais la mission continue.")]
        public float coqueMinimum = 25f;

        public float Hull { get; private set; } = 100f;
        public bool Grounded { get; private set; }
        public bool Sunk => Hull <= 0f;

        float lastImpactTime = -10f;
        float groundContactTimer;

        public void Repair() => Hull = 100f;

        // gérer une nouvelle collision
        void OnCollisionEnter(Collision c)
        {
            // Un petit objet tenu ou lache dans la cabine n'abime pas la coque
            if (c.collider.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() != null) return;
            float speed = c.relativeVelocity.magnitude;
            var obstacle = c.collider.GetComponentInParent<Obstacle>();
            float hardness = obstacle != null ? obstacle.hardness : (c.collider is TerrainCollider ? 1.1f : 0.8f);
            Vector3 point = c.contactCount > 0 ? c.GetContact(0).point : transform.position;

            // Frotter le quai en partant ou en arrivant est normal : ni degat, ni point perdu, ni alerte
            float seuil = Mathf.Max(minImpactSpeed, 2.5f);
            if (speed < seuil || Time.time - lastImpactTime < 0.35f)
            {
                if (speed > 0.3f) BoatAudio.Instance?.PlayScrape(point, speed);
                return;
            }
            lastImpactTime = Time.time;

            float damage = Mathf.Max(0f, speed - seuil) * damagePerMs * hardness;
            Hull = Mathf.Max(Mathf.Min(coqueMinimum, Hull), Hull - damage);
            string name = obstacle != null ? obstacle.displayName : (c.collider is TerrainCollider ? "le rivage" : c.collider.name);
            var info = new ImpactInfo
            {
                relativeSpeed = speed,
                damage = damage,
                point = point,
                other = c.collider.gameObject,
                otherName = name,
                severe = speed >= severeThreshold,
            };

            BoatAudio.Instance?.PlayImpact(point, speed);
            CameraRig.Instance?.Shake(Mathf.Clamp01(speed / 8f));
            if (impactSpray != null)
            {
                impactSpray.transform.position = point;
                impactSpray.Emit(Mathf.RoundToInt(Mathf.Clamp(speed * 12f, 10f, 80f)));
            }
            SimEvents.RaiseImpact(info);
            SimEvents.Notify($"Collision avec {name} ! Coque -{damage:0}%", new Color(1f, 0.45f, 0.35f));
        }

        // cette méthode est appelée tant que le contact physique persiste.
        void OnCollisionStay(Collision c)
        {
            if (!(c.collider is TerrainCollider) && c.collider.GetComponentInParent<Obstacle>() == null) return;
            groundContactTimer = 0.25f;
            var rb = GetComponent<Rigidbody>();
            float speed = rb.linearVelocity.magnitude;
            if (speed > 0.4f) Hull = Mathf.Max(Mathf.Min(coqueMinimum, Hull), Hull - groundingDamagePerSecond * speed * 0.3f * Time.fixedDeltaTime);
        }

        //  Détermine si le bateau est toujours considéré comme échoué et Déclenche une notification lorsqu'un nouvel échouage est détecté.
        void Update()
        {
            groundContactTimer -= Time.deltaTime;
            bool g = groundContactTimer > 0f;
            if (g && !Grounded) SimEvents.Notify("Échouage ! La coque frotte le fond.", new Color(1f, 0.6f, 0.3f));
            Grounded = g;
        }
    }
}
