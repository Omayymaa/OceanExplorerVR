using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    public enum StepType { EngineOn, LightsOn, Telegraph, TurnStarboard, TurnPort, WheelCentered, Heading, ReachCheckpoint, Horn, Docked, Condition }

    [Serializable]
    public class MissionStep
    {
        public string title;
        public string objective;
        public StepType type;
        public Telegraph telegraph;
        public string checkpointId;
        [Tooltip("Pour StepType.Condition : nom de la condition verifiee (lieu du joueur, socket rempli...)")] public string conditionId;
        public float value;
        [Tooltip("Supervisor order (voice line id)")] public string orderLine;
        [Tooltip("Driver read-back (voice line id)")] public string ackLine;
        [Tooltip("Line played when the step is done")] public string doneLine;
        public float remindAfter = 35f;
    }

    /// <summary>
    /// Scripted navigation exercise: the supervisor gives an order, the driver repeats it (closed-loop
    /// communication), the player executes it with the dashboard, the condition is checked, then the
    /// next order comes. Tracks score, penalties, reminders and failure.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        /// <summary>Conditions fournies par les scripts XR (joueur a bord, socket rempli...). Absente = etape validee.</summary>
        public static readonly Dictionary<string, Func<bool>> Conditions = new Dictionary<string, Func<bool>>();

        public string missionName = "Patrouille du phare";
        public BoatController boat;
        public BoatDamage damage;
        public List<MissionStep> steps = new List<MissionStep>();

        public bool Running { get; private set; }
        public bool Completed { get; private set; }
        public bool Failed { get; private set; }
        public int CurrentIndex { get; private set; } = -1;
        public MissionStep Current => Running && CurrentIndex >= 0 && CurrentIndex < steps.Count ? steps[CurrentIndex] : null;
        public float Elapsed { get; private set; }
        public int Penalties { get; private set; }
        public int Collisions { get; private set; }
        public int FinalScore { get; private set; }
        public float StepStartHeading { get; private set; }
        public int Score => Mathf.Max(0, 1000 - Penalties);

        public event Action<MissionStep, int> StepStarted;
        public event Action<MissionStep, int> StepCompleted;
        public event Action<bool> Finished;

        readonly Dictionary<string, Checkpoint> checkpoints = new Dictionary<string, Checkpoint>();
        NavigationZone dockZone;
        bool checkpointHit;
        bool hornUsed;
        float remindTimer;
        float minDistance;
        float dernierProgres;
        Vector3 dernierBut;
        float engineOffTimer;
        float groundTimer;
        float stepTime;

        void Awake()
        {
            Instance = this;
            // Le parcours est défini dans le code : la liste sérialisée dans la scène (ancienne version) est ignorée.
            steps = DefaultSteps();
            gameObject.AddComponent<GuideObjectif>();   // fleche au-dessus de l'objectif
            if (boat != null) boat.gameObject.AddComponent<AideConduite>();   // virage plus facile, port, obstacles
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            foreach (var c in FindObjectsByType<Checkpoint>()) checkpoints[c.checkpointId] = c;
            foreach (var z in NavigationZone.All)
                if (z.type == ZoneType.Dock) dockZone = z;
            SimEvents.CheckpointReached += OnCheckpoint;
            SimEvents.Penalty += OnPenalty;
            SimEvents.Impact += OnImpact;
            if (boat != null) boat.HornChanged += on => { if (on) hornUsed = true; };
        }

        void OnDisable()
        {
            SimEvents.CheckpointReached -= OnCheckpoint;
            SimEvents.Penalty -= OnPenalty;
            SimEvents.Impact -= OnImpact;
        }

        public static List<MissionStep> DefaultSteps() => new List<MissionStep>
        {
            // Preparation : le superviseur guide le joueur du ponton jusqu'au poste de pilotage
            Ordre("Monte à bord", "Vise le tapis bleu du bateau. Pousse le stick droit en avant (touche I), puis relâche", "a_bord", "sup_monte"),
            Ordre("Entre dans la cabine", "Marche jusqu'à la porte : stick gauche, ou touches Z Q S D", "en_cabine", "sup_cabine", "sup_intro"),
            Ordre("Range la trousse de secours", "Approche-toi de la banquette, prends-la, puis lâche-la quand le carré rouge devient vert", "Socket_Trousse", "sup_trousse"),
            Ordre("Pose la radio sur sa base", "Approche-toi de la banquette, prends-la, puis lâche-la quand le carré orange devient vert", "Socket_Radio", "sup_radio"),
            Ordre("Mets la clé dans le contact", "Prends-la, va au tableau de bord et lâche-la quand le carré bleu devient vert", "Socket_Cle", "sup_cle"),
            // Navigation
            new MissionStep { title = "Démarre le moteur", objective = "Devant le volant : appuie sur A, ou touche E", type = StepType.EngineOn, orderLine = "sup_start_engine", ackLine = "drv_ack", doneLine = "drv_engine", remindAfter = 25f },
            new MissionStep { title = "Sors du port", objective = "Suis la flèche. Avance et tourne : stick gauche, ou touches Z Q S D", type = StepType.ReachCheckpoint, checkpointId = "cp_harbour_gate", orderLine = "sup_exit_harbour", ackLine = "drv_ack", doneLine = "sup_checkpoint", remindAfter = 40f },
            new MissionStep { title = "Avance en mer", objective = "Suis la flèche", type = StepType.ReachCheckpoint, checkpointId = "cp_large", orderLine = "sup_large", ackLine = "drv_ack", doneLine = "sup_good", remindAfter = 45f },
            new MissionStep { title = "Rentre au port", objective = "Fais demi-tour et suis la flèche", type = StepType.ReachCheckpoint, checkpointId = "cp_harbour_gate", orderLine = "sup_return", ackLine = "drv_ack", remindAfter = 50f },
            new MissionStep { title = "Arrête-toi au quai", objective = "Suis la flèche, puis STOP : bouton B, ou touche B", type = StepType.Docked, orderLine = "sup_dock", ackLine = "drv_ack", doneLine = "drv_docked", remindAfter = 45f },
        };

        static MissionStep Ordre(string titre, string objectif, string condition, string voix, string fin = null) =>
            new MissionStep { title = titre, objective = objectif, type = StepType.Condition, conditionId = condition, orderLine = voix, doneLine = fin, remindAfter = 40f };

        public Checkpoint CurrentCheckpoint
        {
            get
            {
                var s = Current;
                if (s == null || string.IsNullOrEmpty(s.checkpointId)) return null;
                checkpoints.TryGetValue(s.checkpointId, out var c);
                return c;
            }
        }

        public Vector3? TargetPosition
        {
            get
            {
                var s = Current;
                if (s == null) return null;
                if (s.type == StepType.ReachCheckpoint && CurrentCheckpoint != null) return GuideObjectif.PointSuivant(boat, CurrentCheckpoint.transform.position);
                if (s.type == StepType.Docked && dockZone != null) return GuideObjectif.PointSuivant(boat, dockZone.transform.position);
                return null;
            }
        }

        public string TargetName
        {
            get
            {
                var s = Current;
                if (s == null) return "";
                if (s.type == StepType.ReachCheckpoint && CurrentCheckpoint != null) return CurrentCheckpoint.displayName;
                if (s.type == StepType.Docked && dockZone != null) return dockZone.displayName;
                return "";
            }
        }

        /// <summary>Waypoints of the remaining route (for the chart plotter).</summary>
        /// <summary>Same as <see cref="RouteFrom(int)"/> but fills a reused list (no allocation per frame).</summary>
        public void RouteFrom(int index, List<Vector3> result)
        {
            result.Clear();
            for (int i = Mathf.Max(0, index); i < steps.Count; i++)
            {
                var s = steps[i];
                if (s.type == StepType.ReachCheckpoint && checkpoints.TryGetValue(s.checkpointId ?? "", out var c)) result.Add(c.transform.position);
                else if (s.type == StepType.Docked && dockZone != null) result.Add(dockZone.transform.position);
            }
        }

        public IEnumerable<Vector3> RouteFrom(int index)
        {
            for (int i = Mathf.Max(0, index); i < steps.Count; i++)
            {
                var s = steps[i];
                if (s.type == StepType.ReachCheckpoint && checkpoints.TryGetValue(s.checkpointId ?? "", out var c)) yield return c.transform.position;
                else if (s.type == StepType.Docked && dockZone != null) yield return dockZone.transform.position;
            }
        }

        public void BeginMission()
        {
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Running = true;
            Completed = false;
            Failed = false;
            Elapsed = 0f;
            Penalties = 0;
            Collisions = 0;
            CurrentIndex = -1;
            var voice = VoiceSystem.Instance;
            // Si le joueur part du ponton, le mot de bienvenue est dit a son arrivee dans la cabine
            if (steps.Count == 0 || steps[0].type != StepType.Condition)
            {
                voice?.Say("sup_intro", 3);
                voice?.Say("drv_ready", 2, false, 0.2f);
            }
            for (int i = 0; i < steps.Count; i++)
            {
                // Le superviseur finit sa phrase avant de donner l'ordre suivant : voix et tablette restent ensemble
                yield return WaitForVoice(20f);
                if (Failed) yield break;
                // Deja fait en avance (objet range pendant que le superviseur parlait) : pas d'ordre inutile
                if (AlreadyDone(steps[i])) { CurrentIndex = i; StepCompleted?.Invoke(steps[i], i); continue; }
                StartStep(i);
                // Small grace period so the order is heard before the check
                yield return new WaitForSeconds(0.3f);
                while (!IsDone(steps[i]))
                {
                    if (Failed) yield break;
                    Supervise(steps[i]);
                    yield return null;
                }
                voice?.Cancel(steps[i].orderLine, steps[i].ackLine, "sup_repeat", "sup_wrong_way", "sup_engine_off");
                StepCompleted?.Invoke(steps[i], i);
                if (!string.IsNullOrEmpty(steps[i].doneLine)) voice?.Say(steps[i].doneLine, 2);
                BoatAudio.Instance?.PlayUi(ProceduralAudio.Chime(), 0.4f);
                yield return new WaitForSeconds(0.8f);
            }
            yield return WaitForVoice(10f);
            if (!Failed) Finish(true);
        }

        static IEnumerator WaitForVoice(float max)
        {
            var voice = VoiceSystem.Instance;
            for (float t = 0f; voice != null && voice.Busy && t < max; t += Time.deltaTime) yield return null;
        }

        bool AlreadyDone(MissionStep s) => (s.type == StepType.Condition || s.type == StepType.EngineOn) && IsDone(s);

        void StartStep(int i)
        {
            CurrentIndex = i;
            var s = steps[i];
            StepStartHeading = boat != null ? boat.HeadingDeg : 0f;
            checkpointHit = false;
            hornUsed = false;
            remindTimer = s.remindAfter;
            minDistance = float.MaxValue;
            dernierProgres = float.MaxValue;
            stepTime = 0f;
            var voice = VoiceSystem.Instance;
            if (voice != null)
            {
                voice.Say(s.orderLine, 3);
                if (!string.IsNullOrEmpty(s.ackLine)) voice.Say(s.ackLine, 3, false, 0.1f);
            }
            StepStarted?.Invoke(s, i);
        }

        bool IsDone(MissionStep s)
        {
            if (boat == null) return true;
            switch (s.type)
            {
                case StepType.EngineOn: return boat.EngineOn;
                case StepType.LightsOn: return boat.LightsOn;
                case StepType.Telegraph: return boat.TelegraphSetting == s.telegraph;
                case StepType.TurnStarboard: return Mathf.DeltaAngle(StepStartHeading, boat.HeadingDeg) >= s.value;
                case StepType.TurnPort: return Mathf.DeltaAngle(StepStartHeading, boat.HeadingDeg) <= -s.value;
                case StepType.WheelCentered: return Mathf.Abs(boat.Steer) < 0.08f;
                case StepType.Heading: return Mathf.Abs(Mathf.DeltaAngle(boat.HeadingDeg, s.value)) < 12f;
                case StepType.ReachCheckpoint: return checkpointHit;
                case StepType.Horn: return hornUsed;
                case StepType.Condition: return !Conditions.TryGetValue(s.conditionId ?? "", out var remplie) || remplie();
                case StepType.Docked:
                    return dockZone != null && dockZone.PlayerInside && boat.SpeedKnots < 2.5f && boat.TelegraphSetting == Telegraph.Stop;
            }
            return true;
        }

        void Supervise(MissionStep s)
        {
            var voice = VoiceSystem.Instance;
            if (voice == null) return;
            if (!voice.Busy) remindTimer -= Time.deltaTime;
            if (remindTimer <= 0f)
            {
                remindTimer = s.remindAfter * 1.3f;
                voice.Say(s.orderLine, 2);
            }

            bool needsEngine = s.type == StepType.ReachCheckpoint || s.type == StepType.Docked || s.type == StepType.Telegraph ||
                               s.type == StepType.TurnPort || s.type == StepType.TurnStarboard;
            engineOffTimer = needsEngine && !boat.EngineOn && !boat.EngineStarting ? engineOffTimer + Time.deltaTime : 0f;
            if (engineOffTimer > 8f) voice.Say("sup_engine_off", 3, false, 0f, 40f);

            var target = TargetPosition;
            if (target.HasValue)
            {
                Vector3 d = target.Value - boat.transform.position;
                d.y = 0f;
                float dist = d.magnitude;
                // La fleche vient de changer de place : on recommence la comparaison
                if (target.Value != dernierBut) { dernierBut = target.Value; minDistance = dernierProgres = float.MaxValue; }
                // Le temps de faire demi-tour apres un nouvel ordre, avant de dire "tu t'eloignes"
                stepTime += Time.deltaTime;
                // Le joueur avance vers l'objectif : inutile de lui repeter l'ordre
                if (dist < dernierProgres - 5f) { dernierProgres = dist; remindTimer = Mathf.Max(remindTimer, s.remindAfter); }
                minDistance = stepTime < 25f ? dist : Mathf.Min(minDistance, dist);
                if (dist > minDistance + 40f && boat.SpeedKnots > 2f)
                {
                    if (voice.Say("sup_wrong_way", 2, false, 0f, 60f)) minDistance = dist;
                }
            }
        }

        void Update()
        {
            if (!Running) return;
            Elapsed += Time.deltaTime;
            if (damage != null)
            {
                if (damage.Grounded)
                {
                    groundTimer += Time.deltaTime;
                    if (groundTimer > 1f) { groundTimer = 0f; Penalties += 3; }
                }
                if (damage.Sunk && !Failed) Finish(false);
            }
        }

        void OnCheckpoint(Checkpoint c)
        {
            var s = Current;
            if (s != null && s.type == StepType.ReachCheckpoint && c.checkpointId == s.checkpointId) checkpointHit = true;
        }

        void OnPenalty(int p)
        {
            if (Running) Penalties += p;
        }

        void OnImpact(ImpactInfo info)
        {
            if (!Running) return;
            Collisions++;
            Penalties += Mathf.RoundToInt(15f + info.damage * 3f);
        }

        void Finish(bool success)
        {
            if (!Running) return;
            Running = false;
            Completed = success;
            Failed = !success;
            int timeBonus = success ? Mathf.Max(0, Mathf.RoundToInt((900f - Elapsed) * 0.3f)) : 0;
            FinalScore = success ? Score + timeBonus : 0;
            var voice = VoiceSystem.Instance;
            voice?.Say(success ? "sup_complete" : "sup_failed", 5, true);
            if (boat != null && damage != null && damage.Sunk) boat.EmergencyStop();
            Finished?.Invoke(success);
        }

        public string Grade
        {
            get
            {
                int s = FinalScore;
                if (s >= 1100) return "A+";
                if (s >= 950) return "A";
                if (s >= 800) return "B";
                if (s >= 600) return "C";
                return "D";
            }
        }
    }
}
