using UnityEngine;

namespace OceanExplorer.Module4
{
    // Mouette : vole en cercle autour d'un point, bat des ailes puis plane, et crie de temps en temps.
    // Simple transformation géométrique : pas de physique ni d'Animator (léger pour le Quest).
    public class M4_Seagull : MonoBehaviour
    {
        [Header("Cercle de vol")]
        public Vector3 center = new Vector3(0f, 12f, 20f);   // centre du cercle (monde)
        public float radius = 14f;
        public float speed = 6f;                // mètres par seconde (négatif = l'autre sens)
        [Range(0f, 360f)] public float startAngle;
        public float heightWave = 1.2f;         // monte et descend doucement
        public float bankAngle = 18f;           // inclinaison dans le virage

        [Header("Ailes")]
        public Transform leftWing;
        public Transform rightWing;
        public float flapSpeed = 9f;
        public float flapAngle = 32f;
        public float glideAngle = 6f;           // ailes un peu relevées quand elle plane

        [Header("Cri (son 3D)")]
        public AudioSource voice;
        public AudioClip cry;
        public Vector2 cryDelay = new Vector2(14f, 40f);

        float angle;
        float nextCry;

        void Start()
        {
            angle = startAngle * Mathf.Deg2Rad;
            nextCry = Time.time + Random.Range(cryDelay.x * 0.3f, cryDelay.y);
            Place(0f);
        }

        void Update()
        {
            angle += speed / Mathf.Max(radius, 0.1f) * Time.deltaTime;
            Place(Time.time);
            Flap(Time.time);

            if (voice != null && cry != null && Time.time >= nextCry)
            {
                voice.pitch = Random.Range(0.9f, 1.12f);
                voice.PlayOneShot(cry);
                nextCry = Time.time + Random.Range(cryDelay.x, cryDelay.y);
            }
        }

        // Position sur le cercle, regard vers l'avant, inclinaison vers l'intérieur du virage
        void Place(float t)
        {
            float side = Mathf.Sign(speed);
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            offset.y = Mathf.Sin(t * 0.35f + startAngle) * heightWave;
            Vector3 forward = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * side;

            transform.SetPositionAndRotation(center + offset,
                Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, bankAngle * side));
        }

        // Quelques battements, puis elle plane
        void Flap(float t)
        {
            float glide = Mathf.SmoothStep(0f, 1f, Mathf.Sin(t * 0.5f + startAngle) * 2f);
            float a = Mathf.Lerp(Mathf.Sin(t * flapSpeed + startAngle) * flapAngle, glideAngle, glide);
            if (leftWing != null) leftWing.localRotation = Quaternion.Euler(0f, 0f, -a);
            if (rightWing != null) rightWing.localRotation = Quaternion.Euler(0f, 0f, a);
        }

        // Affiche le cercle de vol dans la scène quand la mouette est sélectionnée
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 last = center + Vector3.right * radius;
            for (int i = 1; i <= 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Gizmos.DrawLine(last, p);
                last = p;
            }
        }
    }
}
