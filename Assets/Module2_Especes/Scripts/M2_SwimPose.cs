using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer.Module2
{
    // Animation de brasse douce des manettes (simulateur uniquement) :
    // dès que le joueur bouge (caméra, manettes, rotation, joysticks, touches du simulateur),
    // les manettes, la tablette et le scanner ondulent légèrement comme une nage.
    // À l'arrêt complet, tout revient à la pose stable de départ.
    // Désactivé automatiquement en casque (pas de simulateur dans la scène). À placer sur "Diver".
    public class M2_SwimPose : MonoBehaviour
    {
        [Header("Mouvement de nage (doux)")]
        [Tooltip("Brasses par seconde à pleine activité.")]
        public float swayRate = 1.0f;
        [Tooltip("Activité minimale (m/s) pour déclencher la nage.")]
        public float minMoveSpeed = 0.03f;
        [Tooltip("Activité (m/s) à partir de laquelle l'amplitude est maximale.")]
        public float fullSpeed = 0.5f;
        [Tooltip("Va-et-vient avant/arrière des manettes (mètres).")]
        public float swayForward = 0.03f;
        [Tooltip("Écartement latéral (mètres).")]
        public float swaySide = 0.012f;
        [Tooltip("Inclinaison de la main (degrés).")]
        public float swayPitch = 5f;
        [Tooltip("Part du mouvement appliquée à la tablette et au scanner (0 à 1) : plus petit = écran plus stable.")]
        public float toolFactor = 0.5f;
        [Tooltip("Degrés par seconde de rotation équivalents à 1 m/s de mouvement.")]
        public float degreesPerMeter = 300f;

        [Header("Cibles (auto-détectées si vides)")]
        public Transform leftVisual;            // "Left Controller Visual"
        public Transform rightVisual;           // "Right Controller Visual"
        public Transform tabletHolder;          // "Tablet_Holder"
        public Transform scanner;               // "Scanner"

        [Header("Mouvements surveillés (auto-détectés si vides)")]
        public Transform leftHand;              // "Left Controller"
        public Transform rightHand;             // "Right Controller"

        [Header("Casque")]
        [Tooltip("Si coché, l'animation n'existe que si le simulateur est présent (jamais en casque).")]
        public bool onlyInSimulator = true;

        // Un élément animé : sa pose de repos, son côté (-1 gauche, +1 droite) et sa part du mouvement
        class Limb
        {
            public Transform t;
            public float side;
            public float factor;
            public Vector3 basePos;
            public Quaternion baseRot;
            public bool animating;
        }

        readonly List<Limb> limbs = new List<Limb>();
        bool simulatorPresent;
        bool logged;
        float nextSearch;

        // Suivi du mouvement : caméra + deux manettes
        Vector3 lastHeadPos, lastLeftPos, lastRightPos;
        Quaternion lastHeadRot, lastLeftRot, lastRightRot;
        bool hasHead, hasLeft, hasRight;

        float activity;     // Activité lissée du joueur (m/s équivalents)
        float amp;          // Amplitude actuelle de l'animation (0 à 1)
        float phase;        // Phase du mouvement de brasse

        void Start()
        {
            // Le simulateur (XR Interaction Simulator / XR Device Simulator) est-il dans la scène ?
            foreach (var m in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m != null && m.GetType().Name.Contains("Simulator")) { simulatorPresent = true; break; }

            if (onlyInSimulator && !simulatorPresent) enabled = false;
        }

        // Cherche les objets à animer (réessaie car le simulateur crée les visuels après le démarrage)
        void FindTargets()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (leftVisual == null && t.name.Contains("Left") && t.name.Contains("Controller Visual")) leftVisual = t;
                if (rightVisual == null && t.name.Contains("Right") && t.name.Contains("Controller Visual")) rightVisual = t;
            }
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (tabletHolder == null && t.name == "Tablet_Holder") tabletHolder = t;
                if (scanner == null && t.name == "Scanner") scanner = t;
                if (leftHand == null && t.name == "Left Controller") leftHand = t;
                if (rightHand == null && t.name == "Right Controller") rightHand = t;
            }

            limbs.Clear();
            AddLimb(leftVisual, -1f, 1f);
            AddLimb(tabletHolder, -1f, toolFactor);
            AddLimb(rightVisual, 1f, 1f);
            AddLimb(scanner, 1f, toolFactor);

            if (!logged && limbs.Count > 0)
            {
                logged = true;
                Debug.Log("[SwimPose] éléments animés : " + string.Join(", ", limbs.ConvertAll(l => l.t.name)));
            }
        }

        void AddLimb(Transform t, float side, float factor)
        {
            if (t != null) limbs.Add(new Limb { t = t, side = side, factor = factor, basePos = t.localPosition, baseRot = t.localRotation });
        }

        // Activité d'un objet : le plus grand entre sa vitesse (m/s) et sa rotation (convertie en m/s)
        float Activity(Transform t, ref Vector3 lastPos, ref Quaternion lastRot, ref bool has, float dt)
        {
            if (t == null) return 0f;
            float linear = (t.position - lastPos).magnitude / dt;
            float angular = Quaternion.Angle(t.rotation, lastRot) / dt / Mathf.Max(1f, degreesPerMeter);
            bool had = has;
            lastPos = t.position; lastRot = t.rotation; has = true;
            return had ? Mathf.Max(linear, angular) : 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Cherche les cibles manquantes (toutes les secondes)
            bool missing = leftVisual == null || rightVisual == null || tabletHolder == null || scanner == null
                           || leftHand == null || rightHand == null;
            if ((missing || limbs.Count == 0) && Time.time >= nextSearch)
            {
                nextSearch = Time.time + 1f;
                FindTargets();
            }

            // Activité du joueur : caméra, manette gauche, manette droite (déplacement ou rotation)
            float raw = 0f;
            var cam = Camera.main;
            if (cam != null) raw = Mathf.Max(raw, Activity(cam.transform, ref lastHeadPos, ref lastHeadRot, ref hasHead, dt));
            raw = Mathf.Max(raw, Activity(leftHand, ref lastLeftPos, ref lastLeftRot, ref hasLeft, dt));
            raw = Mathf.Max(raw, Activity(rightHand, ref lastRightPos, ref lastRightRot, ref hasRight, dt));
            activity = Mathf.Lerp(activity, raw, 1f - Mathf.Exp(-6f * dt));

            // Amplitude : monte doucement quand on bouge, redescend à zéro à l'arrêt (pas pendant le quiz)
            bool moving = !M2_Quiz.Active && activity > minMoveSpeed;
            float target = moving ? Mathf.Clamp01(activity / fullSpeed) : 0f;
            amp = Mathf.MoveTowards(amp, target, dt * 2f);

            if (amp > 0.001f) phase += dt * swayRate * Mathf.Lerp(0.7f, 1.2f, amp) * Mathf.PI * 2f;

            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);

            foreach (var l in limbs)
            {
                if (l.t == null) continue;

                if (amp <= 0.001f)
                {
                    // Arrêt : retour exact à la pose stable
                    if (l.animating)
                    {
                        l.t.localPosition = l.basePos;
                        l.t.localRotation = l.baseRot;
                        l.animating = false;
                    }
                    else
                    {
                        // Au repos on suit la pose actuelle (tes réglages dans l'Inspector restent pris en compte)
                        l.basePos = l.t.localPosition;
                        l.baseRot = l.t.localRotation;
                    }
                    continue;
                }

                // Ondulation douce : avant/arrière, légère montée/descente, écartement et petite inclinaison
                l.animating = true;
                float k = amp * l.factor;
                Vector3 offset = new Vector3(l.side * swaySide * (1f - c) * 0.5f, -swayForward * 0.3f * c, swayForward * s) * k;
                l.t.localPosition = l.basePos + offset;
                l.t.localRotation = l.baseRot * Quaternion.Euler(swayPitch * s * k, 0f, 0f);
            }

            if (amp <= 0.001f) phase = 0f;
        }
    }
}