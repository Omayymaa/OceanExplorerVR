using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Agent 2 — the supervisor (capitaine). Stands next to the driver, holds the grab rail,
    /// looks at the driver while giving orders, points at the objective and keeps watch:
    /// obstacles ahead, shallow water, traffic, speed limits, collisions.
    /// The scripted orders come from MissionManager; this class adds the situational warnings.
    /// </summary>
    public class SupervisorAgent : MonoBehaviour
    {
        public static SupervisorAgent Instance { get; private set; }

        public HumanoidRig rig;
        [Tooltip("Animator of the character (Captain.controller). Found in the children when empty.")]
        public Animator animator;
        public BoatController boat;
        public BoatDamage damage;
        public Transform driverHead;
        public Transform grabRail;
        public Transform lookAhead;
        public LayerMask obstacleMask = 1;

        Vector3? pointTarget;
        float pointTimer;
        float pointWeight;
        float watchTimer;
        float scanPhase;

        static readonly int TalkingParam = Animator.StringToHash("Talking");
        static readonly int PointParam = Animator.StringToHash("Point");

        /// <summary>True when the Animator plays the body (Mixamo clips); otherwise the pose is fully scripted.</summary>
        bool Animated => animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;

        void Awake()
        {
            Instance = this;
            if (animator == null && rig != null) animator = rig.GetComponentInChildren<Animator>();
        }

        void OnEnable()
        {
            SimEvents.Impact += OnImpact;
            SimEvents.ZoneEntered += OnZoneEntered;
        }

        void OnDisable()
        {
            SimEvents.Impact -= OnImpact;
            SimEvents.ZoneEntered -= OnZoneEntered;
            if (Instance == this) Instance = null;
        }

        static bool MissionActive => GameManager.Instance == null || GameManager.Instance.AcceptsDrivingInput;

        public void PointAt(Vector3 world, float seconds = 3f)
        {
            // New gesture only (not when the current one is just refreshed)
            if (pointTimer <= 0f && Animated) animator.SetTrigger(PointParam);
            pointTarget = world;
            pointTimer = seconds;
        }

        void OnImpact(ImpactInfo info)
        {
            var v = VoiceSystem.Instance;
            if (v == null || !MissionActive) return;
            if (damage != null && damage.Sunk) return;
            if (v.Say(info.severe ? "sup_collision_severe" : "sup_collision", 5, true, 0f, 6f))
                v.Say("drv_sorry", 4, false, 0.2f, 10f);
        }

        void OnZoneEntered(NavigationZone z)
        {
            var v = VoiceSystem.Instance;
            if (v == null || !MissionActive) return;
            if (z.type == ZoneType.Harbour && boat != null && boat.SpeedKnots > z.speedLimitKnots)
                v.Say("sup_speed_limit", 3, false, 0f, 30f);
        }

        void Update()
        {
            if (boat == null || !MissionActive) return;
            watchTimer -= Time.deltaTime;
            if (watchTimer > 0f) return;
            watchTimer = 0.5f;
            var v = VoiceSystem.Instance;
            if (v == null) return;
            float kn = boat.SpeedKnots;

            // Obstacle straight ahead
            float range = 18f + kn * 3.2f;
            Vector3 origin = boat.transform.position + Vector3.up * 0.8f + boat.transform.forward * 5.5f;
            Vector3 fwd = Vector3.ProjectOnPlane(boat.transform.forward, Vector3.up).normalized;
            if (kn > 3f && Physics.SphereCast(origin, 2f, fwd, out var hit, range, obstacleMask, QueryTriggerInteraction.Ignore)
                && (hit.rigidbody == null || hit.rigidbody != boat.Body))
            {
                if (v.Say("sup_obstacle", 4, true, 0f, 10f)) PointAt(hit.point, 3f);
            }

            // Shallow water (depth sounder)
            if (boat.DepthUnderBoat < 3.2f && kn > 2f && !(damage != null && damage.Grounded))
            {
                if (v.Say("sup_shallow", 3, false, 0f, 25f)) v.Say("drv_shallow", 2, false, 0.2f, 25f);
            }

            if (damage != null && damage.Grounded) v.Say("sup_grounded", 4, true, 0f, 15f);

            // Speeding inside a regulated zone
            foreach (var z in NavigationZone.All)
            {
                if (z.PlayerInside && z.OverSpeed && z.OverSpeedTime > 2f)
                {
                    v.Say("sup_too_fast", 3, false, 0f, 15f);
                    break;
                }
            }

            // Traffic: closest vessel approaching within 150 m
            foreach (var t in RadarTarget.All)
            {
                if (t == null || t.kind != RadarTargetKind.Vessel) continue;
                Vector3 rel = t.transform.position - boat.transform.position;
                rel.y = 0f;
                if (rel.magnitude < 150f && Vector3.Dot(rel.normalized, fwd) > 0.3f)
                {
                    if (v.Say("sup_traffic", 2, false, 0f, 60f))
                    {
                        PointAt(t.transform.position, 3f);
                        v.Say("drv_traffic", 1, false, 0.2f, 60f);
                    }
                    break;
                }
            }
        }

        // With the Animator: "Idle" gives the body and breathing, the "Talk" layer (head + neck) the talking head,
        // the "Gesture" layer (right arm, trigger Point) the pointing gesture. This method then adds the balance,
        // the hand on the grab rail, the exact pointing direction and the gaze on top of the animated pose.
        void LateUpdate()
        {
            if (rig == null) return;
            bool animated = Animated;
            float t = Time.time;
            if (!animated) rig.ResetPose();

            // Balance: counter the boat roll / pitch (+ breathing when scripted)
            if (boat != null)
            {
                float roll = Mathf.DeltaAngle(0f, boat.transform.eulerAngles.z);
                float pitch = Mathf.DeltaAngle(0f, boat.transform.eulerAngles.x);
                var root = rig.transform;
                HumanoidRig.Rotate(rig.spine, boat.transform.right, -pitch * 0.5f);
                HumanoidRig.Rotate(rig.spine, boat.transform.forward, -roll * 0.6f);
                if (!animated) HumanoidRig.Rotate(rig.chest, root.right, Mathf.Sin(t * 1.5f) * 1.2f);
            }

            // Pointing with the right arm
            var mission = MissionManager.Instance;
            var voice = VoiceSystem.Instance;
            bool talking = voice != null && voice.IsSpeaking(Speaker.Supervisor);
            pointTimer -= Time.deltaTime;
            if (talking && pointTimer <= 0f && mission != null && mission.TargetPosition.HasValue && voice.Current != null && voice.Current.id.StartsWith("sup_") &&
                mission.Current != null && mission.Current.orderLine == voice.Current.id)
                PointAt(mission.TargetPosition.Value, 2.5f);
            pointWeight = Mathf.MoveTowards(pointWeight, pointTimer > 0f && pointTarget.HasValue ? 1f : 0f, Time.deltaTime * 3f);
            if (pointWeight > 0f && pointTarget.HasValue)
            {
                Vector3 shoulder = rig.rightUpperArm.position;
                Vector3 dir = (pointTarget.Value - shoulder).normalized;
                Vector3 hand = shoulder + dir * 0.58f + Vector3.up * 0.02f;
                Vector3 rest = rig.rightHand.position;
                rig.SolveArm(false, Vector3.Lerp(rest, hand, Mathf.SmoothStep(0f, 1f, pointWeight)), shoulder + Vector3.down * 0.5f + rig.transform.right * 0.3f, 1f);
            }
            else if (!animated)
            {
                // Relaxed hand on the hip (scripted fallback; the Idle clip has its own arm pose)
                Vector3 hip = rig.hips.position + rig.transform.right * 0.21f + rig.transform.forward * 0.02f + Vector3.up * 0.06f;
                rig.SolveArm(false, hip, rig.rightUpperArm.position + rig.transform.right * 0.5f - rig.transform.forward * 0.3f, 0.85f);
            }

            // Head: driver while talking, target while pointing, otherwise scans the horizon
            Vector3 look;
            if (talking && driverHead != null && pointWeight < 0.5f) look = driverHead.position;
            else if (pointWeight > 0.3f && pointTarget.HasValue) look = pointTarget.Value;
            else
            {
                scanPhase += Time.deltaTime * 0.25f;
                Vector3 baseLook = lookAhead != null ? lookAhead.position : rig.head.position + rig.transform.forward * 20f;
                look = baseLook + rig.transform.right * Mathf.Sin(scanPhase) * 14f;
            }
            // Softer gaze while the Talk layer moves the head, so the talking motion stays visible
            rig.LookAt(look, animated && talking ? 0.55f : 0.95f, 85f);

            if (animated) animator.SetBool(TalkingParam, talking);
            else if (talking)
            {
                float amp = voice.GetAmplitude(Speaker.Supervisor);
                rig.OpenJaw(amp * 15f);
                HumanoidRig.Rotate(rig.head, rig.transform.right, Mathf.Sin(t * 6f) * amp * 3.5f);
                HumanoidRig.Rotate(rig.head, rig.transform.up, Mathf.Sin(t * 2.3f) * amp * 3f);
            }
        }
    }
}
