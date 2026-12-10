using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace OceanExplorer.Module2
{
    // Exécuté UNE SEULE FOIS après le spawn du décor :
    // 1) ajoute un NavMeshObstacle (Carve) aux gros objets du décor et aux objets protégés
    //    -> les tortues (NavMeshAgent) les contournent au lieu de les traverser ;
    // 2) règle l'évitement entre tortues (priorités différentes, avoidance activé).
    // Aucun Update : pas de coût pendant le jeu.
    public class M2_NavSetup : MonoBehaviour
    {
        [Header("Parents du décor aléatoire (rochers, coraux...)")]
        public List<Transform> decorRoots = new List<Transform>();

        [Header("Objets à toujours protéger (ex. Huitre_Perle)")]
        public List<Transform> protectedObjects = new List<Transform>();

        [Header("Réglages obstacles")]
        [Tooltip("Ignorer les objets plus petits que ça (algues, petits coraux)")]
        public float minSize = 0.6f;
        [Tooltip("Marge ajoutée autour de chaque obstacle (m)")]
        public float margin = 0.3f;

        [Header("Réglages tortues")]
        public bool setupAgents = true;
        public int minPriority = 30;
        public int maxPriority = 70;

        [Header("Timing")]
        public float delay = 1.5f;

        IEnumerator Start()
        {
            yield return new WaitForSeconds(delay);
            Setup();
        }

        [ContextMenu("Setup Now")]
        public void Setup()
        {
            int obstacles = 0, agents = 0;

            foreach (var root in decorRoots)
            {
                if (root == null) continue;
                foreach (Transform c in root)
                {
                    if (!c.gameObject.activeInHierarchy) continue;
                    if (AddObstacle(c, true)) obstacles++;
                }
            }

            foreach (var p in protectedObjects)
            {
                if (p != null && p.gameObject.activeInHierarchy && AddObstacle(p, false)) obstacles++;
            }

            if (setupAgents)
            {
                foreach (var a in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
                {
                    a.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
                    a.avoidancePriority = Random.Range(minPriority, maxPriority + 1);
                    agents++;
                }
            }

            Debug.Log($"[M2_NavSetup] {obstacles} obstacle(s) ajouté(s), {agents} tortue(s)/agent(s) réglé(s).");
        }

        bool AddObstacle(Transform t, bool useSizeFilter)
        {
            if (t.GetComponent<NavMeshObstacle>() != null) return false;
            if (t.GetComponentInChildren<NavMeshAgent>() != null) return false; // ne pas bloquer un animal

            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            float horizontal = Mathf.Max(b.size.x, b.size.z);
            if (useSizeFilter && horizontal < minSize) return false;

            var o = t.gameObject.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box;
            // centre et taille en espace local de l'objet
            o.center = t.InverseTransformPoint(b.center);
            Vector3 s = b.size + new Vector3(margin * 2f, 0f, margin * 2f);
            Vector3 ls = t.lossyScale;
            o.size = new Vector3(
                s.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
                s.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
                s.z / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
            o.carving = true;
            o.carveOnlyStationary = true;
            return true;
        }
    }
}