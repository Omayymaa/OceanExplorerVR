using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer.Module2
{
    // Version légère : s'exécute UNE SEULE FOIS après le spawn du décor.
    // Désactive les objets du décor aléatoire situés dans les zones protégées
    // (huître/perle, Point_Herbier, point de départ du plongeur...).
    // Aucun Update : aucun coût pendant le jeu.
    public class M2_ClearZoneOnce : MonoBehaviour
    {
        [System.Serializable]
        public class Zone
        {
            public Transform target;      // centre de la zone (ex. Huitre_Perle)
            public float radius = 2.5f;   // rayon horizontal (XZ)
        }

        [Header("Parents des objets aléatoires (là où les spawners créent leurs enfants)")]
        public List<Transform> decorRoots = new List<Transform>();

        [Header("Zones à garder libres")]
        public List<Zone> zones = new List<Zone>();

        [Header("Réglages")]
        [Tooltip("Attendre que les spawners aient fini (secondes)")]
        public float delay = 1.0f;
        [Tooltip("Ne jamais désactiver ces objets")]
        public List<Transform> ignore = new List<Transform>();

        IEnumerator Start()
        {
            yield return new WaitForSeconds(delay);
            Clear();
        }

        [ContextMenu("Clear Now")]
        public void Clear()
        {
            int removed = 0;
            foreach (var root in decorRoots)
            {
                if (root == null) continue;
                // copie de la liste car on modifie l'état des enfants
                var children = new List<Transform>();
                foreach (Transform c in root) children.Add(c);

                foreach (var c in children)
                {
                    if (!c.gameObject.activeSelf || IsIgnored(c)) continue;
                    if (InAnyZone(c.position))
                    {
                        c.gameObject.SetActive(false);
                        removed++;
                    }
                }
            }
            Debug.Log($"[M2_ClearZoneOnce] {removed} objet(s) du décor retiré(s) des zones protégées.");
        }

        bool InAnyZone(Vector3 p)
        {
            foreach (var z in zones)
            {
                if (z.target == null) continue;
                Vector3 d = p - z.target.position;
                d.y = 0f; // distance horizontale
                if (d.sqrMagnitude < z.radius * z.radius) return true;
            }
            return false;
        }

        bool IsIgnored(Transform t)
        {
            foreach (var i in ignore)
                if (i != null && (t == i || t.IsChildOf(i) || i.IsChildOf(t))) return true;
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.8f);
            foreach (var z in zones)
                if (z.target != null) Gizmos.DrawWireSphere(z.target.position, z.radius);
        }
    }
}