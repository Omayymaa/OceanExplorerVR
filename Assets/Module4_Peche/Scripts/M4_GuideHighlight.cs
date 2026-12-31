using UnityEngine;

namespace OceanExplorer.Module4
{
    // Ce que le joueur doit regarder maintenant (choisi par Ali, dans M4_GuideNPC)
    public enum M4_GuideTarget { Rien, Boite, Canne, Regle, Vivier, Mer, Carnet }

    [System.Serializable]
    public class M4_GlowSpot
    {
        public M4_GuideTarget target;
        public GameObject glow;             // objet « Brillance » posé sur le modèle (désactivé dans la scène)
    }

    // Guidage : UN SEUL objet brille à la fois. Ce script ne décide rien : il montre ce qu'Ali demande,
    // donc la lumière et la voix changent ensemble.
    public class M4_GuideHighlight : MonoBehaviour
    {
        public M4_GuideNPC guide;
        public M4_GlowSpot[] spots;
        public float fadeTime = 0.4f;       // l'ancien s'éteint, puis le nouveau s'allume

        public M4_GuideTarget Shown { get; private set; }

        static readonly int Level = Shader.PropertyToID("_M4_Brillance");
        float level;

        void Start() { Show(M4_GuideTarget.Rien); }

        void OnDisable() { Shader.SetGlobalFloat(Level, 0f); }

        void Update()
        {
            if (guide == null) return;

            bool same = guide.Target == Shown;
            level = Mathf.MoveTowards(level, same && Shown != M4_GuideTarget.Rien ? 1f : 0f, Time.deltaTime / fadeTime);
            if (!same && level <= 0f) Show(guide.Target);

            Shader.SetGlobalFloat(Level, Mathf.SmoothStep(0f, 1f, level));
        }

        void Show(M4_GuideTarget target)
        {
            Shown = target;
            foreach (M4_GlowSpot s in spots)
                if (s.glow != null) s.glow.SetActive(s.target == target);
        }
    }
}
