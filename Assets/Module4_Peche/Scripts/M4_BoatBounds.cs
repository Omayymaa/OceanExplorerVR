using UnityEngine;

namespace OceanExplorer.Module4
{
    // Garde le joueur (XR Origin) sur le pont du bateau
    public class M4_BoatBounds : MonoBehaviour
    {
        [Header("Limites sur le pont (position locale dans Boat)")]
        public float minX = -0.6f;   // gauche
        public float maxX = 0.6f;    // droite
        public float minZ = -1.5f;   // arrière
        public float maxZ = 1.3f;    // avant

        void LateUpdate()
        {
            Vector3 p = transform.localPosition;
            p.x = Mathf.Clamp(p.x, minX, maxX);
            p.z = Mathf.Clamp(p.z, minZ, maxZ);
            transform.localPosition = p;
        }
    }
}