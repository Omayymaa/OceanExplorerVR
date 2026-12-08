using UnityEngine;

namespace OceanExplorer.Module4
{
    // Le bateau tangue doucement sur l'eau (transformations géométriques)
    public class M4_BoatBob : MonoBehaviour
    {
        public float heightAmplitude = 0.05f;   // monte et descend
        public float pitchAmplitude = 1.2f;     // bascule avant / arrière (degrés)
        public float rollAmplitude = 1.5f;      // bascule gauche / droite (degrés)

        Vector3 startPos;

        void Start() { startPos = transform.position; }

        void Update()
        {
            float t = Time.time;
            transform.position = startPos + Vector3.up * Mathf.Sin(t * 1.1f) * heightAmplitude;
            transform.rotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * pitchAmplitude, 0f, Mathf.Sin(t * 0.7f) * rollAmplitude);
        }
    }
}
