using System.Collections;
using UnityEngine;

namespace OceanExplorer.Module2
{
    // Réduit le coût processeur des animations : les animaux hors de l'écran ne sont plus animés.
    // Règle le Culling Mode de tous les Animators de la scène (poissons, tortues, crabes...)
    // une fois après le spawn du décor, sans avoir à modifier chaque prefab à la main.
    // Aucun Update : pas de coût pendant le jeu.
    public class M2_AnimatorCulling : MonoBehaviour
    {
        [Tooltip("Attendre que les spawners aient fini (secondes)")]
        public float delay = 2f;

        [Tooltip("0 = une seule fois. Sinon, repasse toutes les N secondes (pour les animaux créés plus tard).")]
        public float repeatEvery = 0f;

        [Tooltip("CullUpdateTransforms = hors écran, l'animation n'est plus calculée (sûr). CullCompletely = arrêt total.")]
        public AnimatorCullingMode mode = AnimatorCullingMode.CullUpdateTransforms;

        IEnumerator Start()
        {
            yield return new WaitForSeconds(delay);
            Apply();
            while (repeatEvery > 0f)
            {
                yield return new WaitForSeconds(repeatEvery);
                Apply();
            }
        }

        [ContextMenu("Apply Now")]
        public void Apply()
        {
            int changed = 0, total = 0;
            foreach (var a in FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                total++;
                // Ignorer les animators sans rendu (interface, objets invisibles) : le culling ne s'y applique pas
                if (a.GetComponentInChildren<Renderer>(true) == null) continue;
                if (a.cullingMode != mode)
                {
                    a.cullingMode = mode;
                    changed++;
                }
            }
            Debug.Log("[M2_AnimatorCulling] " + changed + " animator(s) réglé(s) sur " + total + " (" + mode + ").");
        }
    }
}