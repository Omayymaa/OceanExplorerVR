using UnityEngine;

namespace OceanExplorer.Module4
{
    // Cache la canne quand le joueur est près du carnet ET le regarde (pour lire tranquillement),
    // et la fait réapparaître quand il s'éloigne ou regarde ailleurs. À mettre sur le Carnet (le pupitre).
    public class M4_RodHider : MonoBehaviour
    {
        public Transform player;            // Main Camera
        public GameObject rodVisual;        // Canne_VR (le modèle de la canne)
        public M4_FishingRod rod;           // le script de la canne (sur Boat)

        [Header("Distances (en mètres, au sol)")]
        public float hideDistance = 1.0f;   // plus près : la canne disparaît
        public float showDistance = 1.3f;   // plus loin : elle revient (un peu plus loin pour éviter le clignotement)

        [Header("Regard")]
        public float lookAngle = 50f;       // la canne ne disparaît que si on REGARDE le livre (angle max en degrés)

        Renderer[] rends;
        bool hidden;

        void Start()
        {
            if (player == null && Camera.main != null) player = Camera.main.transform;
            if (rodVisual != null) rends = rodVisual.GetComponentsInChildren<Renderer>(true);
        }

        void Update()
        {
            if (player == null || rodVisual == null) return;

            Vector3 a = player.position;    a.y = 0f;
            Vector3 b = transform.position; b.y = 0f;
            float d = Vector3.Distance(a, b);

            // Est-ce que le joueur regarde vers le livre ?
            Vector3 fwd = player.forward; fwd.y = 0f;
            bool looking = fwd.sqrMagnitude > 0.001f && Vector3.Angle(fwd, b - a) < lookAngle;

            // On ne cache pas la canne pendant qu'une ligne est lancée
            bool lineOut = rod != null && rod.HasLine;

            if (!hidden && d < hideDistance && looking && !lineOut) SetHidden(true);
            else if (hidden && (d > showDistance || !looking || lineOut)) SetHidden(false);
        }

        void SetHidden(bool h)
        {
            hidden = h;
            if (rends != null)
                foreach (Renderer r in rends) r.enabled = !h;
            if (rod != null) rod.rodHidden = h;
        }
    }
}