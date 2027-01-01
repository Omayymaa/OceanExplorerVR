using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanExplorer.Common
{
    /// <summary>
    /// Portail : quand le joueur (la caméra VR) entre dans la zone,
    /// on charge la scène du module correspondant.
    /// À mettre sur un objet "Portail_ModuleX" dans le hub, et sur un
    /// portail "Retour" dans chaque module (sceneName = scène du hub).
    /// Aucun collider ni Rigidbody nécessaire : on mesure la distance.
    /// </summary>
    public class SceneLoaderPortal : MonoBehaviour
    {
        [Header("Destination")]
        [Tooltip("Nom exact de la scène (doit être dans File > Build Profiles > Scene List)")]
        public string sceneName = "Module2_Test";

        [Header("Déclenchement")]
        [Tooltip("Distance (m) entre la tête du joueur et le portail")]
        public float triggerRadius = 1.5f;

        [Tooltip("Temps (s) à rester dans la zone avant de changer de scène")]
        public float holdTime = 1.0f;

        float timer;        // temps passé dans la zone
        bool loading;       // évite de charger deux fois

        void Update()
        {
            if (loading) return;

            // La caméra principale = la tête du joueur dans le XR Origin
            Camera cam = Camera.main;
            if (cam == null) return;

            float d = Vector3.Distance(cam.transform.position, transform.position);

            if (d <= triggerRadius) timer += Time.deltaTime;   // dans la zone
            else timer = 0f;                                   // sorti : on remet à zéro

            if (timer >= holdTime)
            {
                loading = true;
                SceneManager.LoadScene(sceneName);             // change de module
            }
        }

        // Cercle visible dans l'éditeur pour régler la taille de la zone
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, triggerRadius);
        }
    }
}