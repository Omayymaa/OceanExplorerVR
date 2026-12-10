using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer.Module2
{
    // Déclenche une étape de M2_AudioGuide quand le joueur s'approche d'un point
    // ou entre dans une zone (Point_Herbier, Destination_Herbier, plaque de retour...).
    // - Utilise le guide existant : boutons X (couper) et Y (répéter) restent valables.
    // - Attend la fin de la voix en cours (ne la coupe jamais).
    // - Fonctionne aussi après une téléportation.
    // - Contrôle 4 fois par seconde seulement : coût négligeable.
    // Prérequis : M2_AudioGuide doit avoir la propriété IsPlaying (voir instructions).
    public class M2_GuideProximity : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public string label = "Point herbier";
            [Tooltip("Centre du déclencheur (Point_Herbier, Destination_Herbier...)")]
            public Transform target;
            [Tooltip("Rayon horizontal (m)")]
            public float radius = 5f;
            [Tooltip("Identifiant de l'étape dans M2_AudioGuide > Steps")]
            public string stepId;
            [Tooltip("Une seule fois par partie")]
            public bool playOnce = true;
            [Tooltip("Délai avant de jouer (s), utile juste après une téléportation")]
            public float delay = 0.5f;

            [HideInInspector] public bool inside;
            [HideInInspector] public bool played;
        }

        public List<Entry> entries = new List<Entry>();

        [Header("Réglages")]
        public float checkInterval = 0.25f;
        [Tooltip("Le joueur doit sortir de rayon x cette valeur avant un nouveau déclenchement")]
        public float exitMargin = 1.3f;

        Transform head;

        IEnumerator Start()
        {
            var wait = new WaitForSeconds(checkInterval);
            while (true)
            {
                Check();
                yield return wait;
            }
        }

        void Check()
        {
            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (head == null) return;

            foreach (var e in entries)
            {
                if (e == null || e.target == null) continue;

                Vector3 d = head.position - e.target.position;
                d.y = 0f; // distance horizontale seulement
                float sq = d.sqrMagnitude;
                float r = e.radius;

                if (!e.inside && sq < r * r)
                {
                    e.inside = true;
                    if (!string.IsNullOrEmpty(e.stepId) && !(e.playOnce && e.played))
                        StartCoroutine(PlayWhenFree(e));
                }
                else if (e.inside && sq > (r * exitMargin) * (r * exitMargin))
                {
                    e.inside = false;
                }
            }
        }

        IEnumerator PlayWhenFree(Entry e)
        {
            if (e.delay > 0f) yield return new WaitForSeconds(e.delay);

            // attendre la fin de la voix en cours, sans la couper
            while (M2_AudioGuide.Instance != null && M2_AudioGuide.Instance.IsPlaying)
            {
                yield return new WaitForSeconds(0.5f);
                if (!e.inside) yield break; // le joueur est parti : on annule
            }
            if (!e.inside || M2_AudioGuide.Instance == null) yield break;

            M2_AudioGuide.Instance.Play(e.stepId);
            e.played = true;
        }

        [ContextMenu("Reset Played")]
        public void ResetPlayed()
        {
            foreach (var e in entries) { e.played = false; e.inside = false; }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.9f);
            foreach (var e in entries)
                if (e != null && e.target != null)
                    Gizmos.DrawWireSphere(e.target.position, e.radius);
        }
    }
}