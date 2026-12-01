using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Agent 1 — the driver (pilote). Holds the wheel, reaches for the control being used,
    /// repeats the supervisor's orders and, in demonstration mode, drives the boat by itself
    /// by executing the supervisor's orders (engine, telegraph, steering towards the objective).
    /// </summary>
    public class DriverAgent : MonoBehaviour
    {
        public static DriverAgent Instance { get; private set; }

        public HumanoidRig rig;
        [Tooltip("Animator of the character (Driver.controller). Found in the children when empty.")]
        public Animator animator;
        public BoatController boat;
        public SteeringWheel wheel;
        public ThrottleLever lever;
        public Transform engineButton, hornButton, lightsButton, autopilotButton, emergencyButton, telegraphPanel;
        public Transform supervisorHead;
        public Transform lookAhead;
        public Transform[] dashboardGlances;

        [Header("Demo mode (AI driver)")]
        public float reactionDelay = 1.2f;
        public float avoidDistance = 70f;
        public LayerMask obstacleMask = 1;

        public bool DemoMode { get; private set; }

        Transform reachTarget;
        float reachTimer;
        float reachWeight;
        float glanceTimer;
        Transform glance;
        float aiDelay;
        int aiStepIndex = -1;
        float aiActionCooldown;
        float hornTimer;

        static readonly int TalkingParam = Animator.StringToHash("Talking");

        /// <summary>True when the Animator plays the body (Mixamo clips); otherwise the pose is fully scripted.</summary>
        bool Animated => animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;

        void Awake()
        {
            Instance = this;
            if (animator == null && rig != null) animator = rig.GetComponentInChildren<Animator>();
        }

        void OnEnable()
        {
            if (boat != null) boat.ControlUsed += OnControlUsed;
        }

        void OnDisable()
        {
            if (boat != null) boat.ControlUsed -= OnControlUsed;
            if (Instance == this) Instance = null;
        }

        void OnControlUsed(BoatControl c)
        {
            Transform t = null;
            switch (c)
            {
                case BoatControl.Engine: t = engineButton; break;
                case BoatControl.Throttle: t = lever != null ? lever.handle : null; break;
                case BoatControl.Horn: t = hornButton; break;
                case BoatControl.Lights: t = lightsButton; break;
                case BoatControl.Autopilot: t = autopilotButton; break;
                case BoatControl.Emergency: t = emergencyButton; break;
            }
            if (t == null) return;
            reachTarget = t;
            reachTimer = c == BoatControl.Throttle ? 1.4f : 0.9f;
        }

        public void ToggleDemoMode()
        {
            DemoMode = !DemoMode;
            aiStepIndex = -1;
            if (DemoMode)
            {
                VoiceSystem.Instance?.Say("sup_demo_on", 2);
                SimEvents.Notify("Mode démonstration : le pilote IA exécute les ordres du superviseur", new Color(0.4f, 0.75f, 1f));
            }
            else
            {
                VoiceSystem.Instance?.Say("drv_demo_off", 2);
                SimEvents.Notify("Mode démonstration désactivé : vous avez les commandes");
            }
        }

        // ------------------------------------------------------------------ animation
        // With the Animator: the "Driving" clip gives the body and breathing, the "Talk" layer (head + neck)
        // the talking head. This method then places the hands and the gaze on top of the animated pose.
        void LateUpdate()
        {
            if (rig == null) return;
            bool animated = Animated;
            float t = Time.time;

            if (!animated)
            {
                // Scripted fallback: rest pose + breathing
                rig.ResetPose();
                HumanoidRig.Rotate(rig.spine, rig.transform.right, Mathf.Sin(t * 1.6f) * 1.2f);
            }
            // Slight body sway with the boat motion
            if (boat != null)
            {
                float roll = Mathf.DeltaAngle(0f, boat.transform.eulerAngles.z);
                HumanoidRig.Rotate(rig.chest, boat.transform.forward, -roll * 0.35f);
            }

            // Hands
            reachTimer -= Time.deltaTime;
            reachWeight = Mathf.MoveTowards(reachWeight, reachTimer > 0f && reachTarget != null ? 1f : 0f, Time.deltaTime * 4f);
            if (wheel != null)
            {
                Vector3 pole = rig.hips.position - rig.transform.forward * 0.3f;
                if (wheel.leftGrip != null)
                    rig.SolveArm(true, wheel.leftGrip.position, pole - rig.transform.right * 0.6f, 1f);
                if (wheel.rightGrip != null)
                {
                    Vector3 target = wheel.rightGrip.position;
                    if (reachTarget != null && reachWeight > 0f)
                        target = Vector3.Lerp(target, reachTarget.position + reachTarget.up * 0.03f, Mathf.SmoothStep(0f, 1f, reachWeight));
                    rig.SolveArm(false, target, pole + rig.transform.right * 0.6f, 1f);
                }
            }

            // Head: listens to the supervisor, watches ahead, glances at the instruments
            var voice = VoiceSystem.Instance;
            bool supervisorTalking = voice != null && voice.IsSpeaking(Speaker.Supervisor);
            bool selfTalking = voice != null && voice.IsSpeaking(Speaker.Driver);
            glanceTimer -= Time.deltaTime;
            if (glanceTimer <= 0f)
            {
                glanceTimer = Random.Range(2.5f, 6f);
                glance = dashboardGlances != null && dashboardGlances.Length > 0 && Random.value < 0.45f
                    ? dashboardGlances[Random.Range(0, dashboardGlances.Length)]
                    : null;
            }
            Vector3 look = lookAhead != null ? lookAhead.position : rig.head.position + rig.transform.forward * 10f;
            if (glance != null && glanceTimer > 1.3f) look = glance.position;
            if (reachTarget != null && reachWeight > 0.5f) look = reachTarget.position;
            if (supervisorTalking && supervisorHead != null) look = Vector3.Lerp(look, supervisorHead.position, 0.55f);
            // Softer gaze while the Talk layer moves the head, so the talking motion stays visible
            rig.LookAt(look, animated && selfTalking ? 0.5f : 0.9f, 80f);

            if (animated) animator.SetBool(TalkingParam, selfTalking);
            else if (selfTalking)
            {
                float amp = voice.GetAmplitude(Speaker.Driver);
                rig.OpenJaw(amp * 14f);
                HumanoidRig.Rotate(rig.head, rig.transform.right, Mathf.Sin(t * 7f) * amp * 3f);
            }
        }

        // ------------------------------------------------------------------ AI driver
        void Update()
        {
            if (!DemoMode || boat == null) return;
            if (GameManager.Instance != null && !GameManager.Instance.AcceptsDrivingInput) return;
            var mission = MissionManager.Instance;
            var step = mission != null && mission.Running ? mission.Current : null;

            if (mission != null && mission.CurrentIndex != aiStepIndex)
            {
                aiStepIndex = mission.CurrentIndex;
                aiDelay = reactionDelay;
            }
            // Let the supervisor finish the order before reacting
            var voice = VoiceSystem.Instance;
            if (voice != null && voice.IsSpeaking(Speaker.Supervisor)) aiDelay = Mathf.Max(aiDelay, 0.4f);
            aiDelay -= Time.deltaTime;
            aiActionCooldown -= Time.deltaTime;
            hornTimer -= Time.deltaTime;
            if (hornTimer <= 0f && boat.HornOn) boat.SetHorn(false);

            if (step == null)
            {
                CruiseAvoid(null);
                return;
            }
            if (aiDelay > 0f) { CruiseAvoid(mission.TargetPosition); return; }

            switch (step.type)
            {
                case StepType.EngineOn:
                    if (Mathf.Abs(boat.Throttle) > 0.05f) Act(() => DashButton.Execute(DashAction.TelegraphStop));
                    else if (!boat.EngineOn && !boat.EngineStarting) Act(() => DashButton.Execute(DashAction.EngineToggle));
                    break;
                case StepType.LightsOn:
                    if (!boat.LightsOn) Act(() => DashButton.Execute(DashAction.Lights));
                    break;
                case StepType.Horn:
                    if (!boat.HornOn && aiActionCooldown <= 0f)
                    {
                        boat.SetHorn(true);
                        DashButton.FlashButton(DashAction.Horn);
                        hornTimer = 1.2f;
                        aiActionCooldown = 3f;
                    }
                    break;
                case StepType.Telegraph:
                    if (boat.TelegraphSetting != step.telegraph) Act(() => boat.SetTelegraph(step.telegraph));
                    break;
                case StepType.Heading:
                    SteerTowardsHeading(step.value);
                    break;
                case StepType.TurnStarboard:
                    SteerTowardsHeading(mission.StepStartHeading + step.value + 12f);
                    break;
                case StepType.TurnPort:
                    SteerTowardsHeading(mission.StepStartHeading - step.value - 12f);
                    break;
                case StepType.WheelCentered:
                    if (Mathf.Abs(boat.Steer) > 0.05f) Act(() => DashButton.Execute(DashAction.SteerCenter));
                    break;
                case StepType.ReachCheckpoint:
                case StepType.Docked:
                    if (!boat.EngineOn && !boat.EngineStarting) { Act(() => DashButton.Execute(DashAction.EngineToggle)); break; }
                    DriveTo(mission.TargetPosition, step);
                    break;
            }
        }

        void Act(System.Action action)
        {
            if (aiActionCooldown > 0f) return;
            action();
            aiActionCooldown = 1.2f;
        }

        void SteerTowardsHeading(float heading)
        {
            float error = Mathf.DeltaAngle(boat.HeadingDeg, heading);
            float cmd = Mathf.Clamp(error * 0.03f - boat.YawRateDeg * 0.05f, -1f, 1f);
            boat.SetSteer(Mathf.MoveTowards(boat.Steer, cmd, Time.deltaTime * 1.5f), false);
        }

        void DriveTo(Vector3? target, MissionStep step)
        {
            if (target == null) { CruiseAvoid(null); return; }
            Vector3 to = target.Value - boat.transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            bearing += AvoidanceOffset();
            bool atBerth = step.type != StepType.Docked && NavigationZone.All.Exists(z => z.type == ZoneType.Dock && z.PlayerInside);
            if (atBerth) bearing = boat.HeadingDeg; // clear the pier first
            SteerTowardsHeading(bearing);

            if (step.type == StepType.Docked)
            {
                Telegraph t = dist > 90f ? Telegraph.Slow : (boat.SpeedKnots > 2.2f ? Telegraph.Stop : Telegraph.Slow);
                if (dist < 14f) t = boat.ForwardKnots > 0.8f ? Telegraph.Astern : Telegraph.Stop;
                if (boat.TelegraphSetting != t && aiActionCooldown <= 0f) { boat.SetTelegraph(t); aiActionCooldown = 1f; }
                return;
            }

            // Respect the zone speed limits on the way
            float limit = 0f;
            foreach (var z in NavigationZone.All)
                if (z.PlayerInside && z.speedLimitKnots > 0f) limit = limit <= 0f ? z.speedLimitKnots : Mathf.Min(limit, z.speedLimitKnots);
            if (limit > 0f && boat.SpeedKnots > limit && (int)boat.TelegraphSetting > (int)Telegraph.Slow && aiActionCooldown <= 0f)
            {
                boat.SetTelegraph(Telegraph.Slow);
                aiActionCooldown = 2f;
            }
            if (boat.TelegraphSetting == Telegraph.Stop && aiActionCooldown <= 0f)
            {
                boat.SetTelegraph(Telegraph.Slow);
                aiActionCooldown = 1.5f;
            }
        }

        void CruiseAvoid(Vector3? target)
        {
            float offset = AvoidanceOffset();
            if (Mathf.Abs(offset) > 0.1f) SteerTowardsHeading(boat.HeadingDeg + offset);
            else if (target == null) boat.SetSteer(Mathf.MoveTowards(boat.Steer, 0f, Time.deltaTime), false);
        }

        float AvoidanceOffset()
        {
            float range = Mathf.Lerp(25f, avoidDistance, Mathf.Clamp01(boat.SpeedKnots / 25f));
            Vector3 origin = boat.transform.position + Vector3.up * 0.6f + boat.transform.forward * 5.5f;
            Vector3 fwd = Vector3.ProjectOnPlane(boat.transform.forward, Vector3.up).normalized;
            float left = Probe(origin, Quaternion.Euler(0f, -22f, 0f) * fwd, range);
            float centre = Probe(origin, fwd, range);
            float right = Probe(origin, Quaternion.Euler(0f, 22f, 0f) * fwd, range);
            if (centre >= range && left >= range && right >= range) return 0f;
            float urgency = 1f - Mathf.Min(centre, Mathf.Min(left, right)) / range;
            return (left < right ? 1f : -1f) * Mathf.Lerp(20f, 75f, urgency);
        }

        float Probe(Vector3 origin, Vector3 dir, float range)
        {
            if (Physics.SphereCast(origin, 2.5f, dir, out var hit, range, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.rigidbody != null && hit.rigidbody == boat.Body) return range;
                return hit.distance;
            }
            return range;
        }
    }
}
