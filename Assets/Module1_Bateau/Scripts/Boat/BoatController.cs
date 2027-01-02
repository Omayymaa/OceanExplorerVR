using System;
using UnityEngine;

namespace OceanExplorer
{
    public enum Telegraph { Astern = 0, Stop = 1, Slow = 2, Half = 3, Full = 4 }

    public enum BoatControl { Engine, Throttle, Wheel, Horn, Lights, Autopilot, Emergency }

    /// <summary>
    /// Motor boat dynamics: engine (rpm, gearbox, fuel), vectored stern-drive thrust, steering wheel
    /// with hydraulic lag, hull drag (forward/lateral), banking in turns, planing attitude and autopilot.
    /// Every control action of the dashboard ends up here.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(-50)]
    public class BoatController : MonoBehaviour
    {
        public static BoatController Player { get; private set; }

        public static readonly float[] TelegraphValues = { -0.4f, 0f, 0.2f, 0.55f, 1f };
        public static readonly string[] TelegraphNames = { "MACHINE ARRIÈRE", "STOP", "EN AVANT LENTE", "EN AVANT DEMI", "EN AVANT TOUTE" };
        public static readonly string[] TelegraphShort = { "AR", "STOP", "LENTE", "DEMI", "TOUTE" };

        public bool isPlayer = true;

        [Header("Engine")]
        public float idleRpm = 750f;
        public float maxRpm = 4200f;
        public float rpmResponse = 1500f;
        public float maxThrust = 17000f;
        public float reverseThrustFactor = 0.5f;
        public float startDuration = 1.4f;
        public Vector3 propellerLocal = new Vector3(0f, -0.55f, -4.6f);
        public float fuelCapacity = 400f;
        [Tooltip("Speeds up fuel consumption so it is visible during a short session.")]
        public float fuelTimeScale = 10f;

        [Header("Steering")]
        public float maxDriveAngle = 30f;
        public float wheelTurnRate = 0.9f;
        public float rudderRate = 55f;
        public float rudderYawCoef = 4000f;
        public bool autoCenterWheel = false;

        [Header("Hydrodynamics")]
        public float forwardDragQuad = 68f;
        public float forwardDragLinear = 300f;
        public float reverseDragFactor = 2.2f;
        public float lateralDragQuad = 1600f;
        public float lateralDragLinear = 4000f;
        [Tooltip("Longitudinal position of the centre of lateral resistance. Aft of the centre of mass = directionally stable.")]
        public float lateralCenterOffset = -0.9f;
        public float yawDamping = 18f;
        public float bankFactor = 0.5f;
        public float planingPitch = 12f;
        public float planingLift = 0.12f;
        public Vector3 centerOfMass = new Vector3(0f, -0.2f, -0.3f);
        public Vector3 inertia = new Vector3(52000f, 56000f, 9000f);

        [Header("Sensors")]
        public LayerMask groundMask = 1;

        // --------------------------------------------------------------- state
        public bool EngineOn { get; private set; }
        public bool EngineStarting { get; private set; }
        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public float RudderAngle { get; private set; }
        public float Rpm { get; private set; }
        public float RpmNormalized => Mathf.Clamp01((Rpm - idleRpm) / (maxRpm - idleRpm));
        public float Fuel01 { get; private set; } = 0.92f;
        public float EngineTemp { get; private set; } = 18f;
        public float Load { get; private set; }
        public bool LightsOn { get; private set; }
        public bool HornOn { get; private set; }
        public bool Autopilot { get; private set; }
        public float AutopilotHeading { get; private set; }
        public bool ControlsLocked { get; set; }
        /// <summary>Si non vide, le moteur refuse de demarrer et affiche ce message (materiel non range).</summary>
        public string StartBlockReason { get; set; }
        public float DepthUnderBoat { get; private set; } = 99f;
        public bool PropellerInWater { get; private set; } = true;

        public float ForwardSpeed { get; private set; }
        public float SpeedKnots => rb != null ? rb.linearVelocity.magnitude * 1.94384f : 0f;
        public float ForwardKnots => ForwardSpeed * 1.94384f;
        public float HeadingDeg
        {
            get
            {
                Vector3 f = transform.forward;
                float h = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                return h < 0f ? h + 360f : h;
            }
        }
        public float CourseOverGround
        {
            get
            {
                if (rb == null) return HeadingDeg;
                Vector3 v = rb.linearVelocity;
                if (new Vector2(v.x, v.z).magnitude < 0.3f) return HeadingDeg;
                float h = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                return h < 0f ? h + 360f : h;
            }
        }
        public float YawRateDeg => rb != null ? rb.angularVelocity.y * Mathf.Rad2Deg : 0f;
        public Rigidbody Body => rb;

        public Telegraph TelegraphSetting
        {
            get
            {
                int best = 1;
                float bestD = float.MaxValue;
                for (int i = 0; i < TelegraphValues.Length; i++)
                {
                    float d = Mathf.Abs(TelegraphValues[i] - Throttle);
                    if (d < bestD) { bestD = d; best = i; }
                }
                return (Telegraph)best;
            }
        }

        // --------------------------------------------------------------- events
        public event Action EngineStarted;
        public event Action EngineStopped;
        public event Action<Telegraph> TelegraphChanged;
        public event Action<bool> HornChanged;
        public event Action<bool> LightsChanged;
        public event Action<bool> AutopilotChanged;
        public event Action<BoatControl> ControlUsed;
        public event Action<string> Refused;

        Rigidbody rb;
        Buoyancy buoyancy;
        float startTimer;
        float steerInput;
        bool centering;
        float sensorTimer;
        Telegraph lastTelegraph = Telegraph.Stop;

        //Initialisation du bateau
        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            buoyancy = GetComponent<Buoyancy>();
            if (isPlayer) Player = this;
            rb.centerOfMass = centerOfMass;
            rb.inertiaTensor = inertia;
            rb.inertiaTensorRotation = Quaternion.identity;
            rb.maxAngularVelocity = 3f;
            AutopilotHeading = HeadingDeg;
        }

        void OnDestroy()
        {
            if (Player == this) Player = null;
        }

        // ------- verification avant de commencer demarrer la navigation 
        public void ToggleEngine()
        {
            if (EngineOn || EngineStarting) StopEngine();
            else StartEngine();
        }
        // Gestion du moteur
        public void StartEngine()
        {
            if (ControlsLocked || EngineOn || EngineStarting) return;
            ControlUsed?.Invoke(BoatControl.Engine);
            if (Fuel01 <= 0f) { Refused?.Invoke("Réservoir vide !"); return; }
            if (!string.IsNullOrEmpty(StartBlockReason)) { Refused?.Invoke(StartBlockReason); return; }
            if (Mathf.Abs(Throttle) > 0.05f)
            {
                Refused?.Invoke("Mets d'abord le levier sur STOP : bouton B, ou touche B");
                return;
            }
            EngineStarting = true;
            startTimer = startDuration;
        }
        // Gestion du moteur
        public void StopEngine()
        {
            if (!EngineOn && !EngineStarting) return;
            ControlUsed?.Invoke(BoatControl.Engine);
            EngineOn = false;
            EngineStarting = false;
            if (Autopilot) SetAutopilot(false);
            EngineStopped?.Invoke();
        }

        // Contrôle de l'accélération ou ralentir a traver telegraphe 
        public void SetThrottle(float value)
        {
            if (ControlsLocked) return;
            Throttle = Mathf.Clamp(value, -1f, 1f);
            ControlUsed?.Invoke(BoatControl.Throttle);
            var t = TelegraphSetting;
            if (t != lastTelegraph)
            {
                lastTelegraph = t;
                TelegraphChanged?.Invoke(t);
            }
        }

        public void SetTelegraph(Telegraph t) => SetThrottle(TelegraphValues[(int)t]);

        public void StepTelegraph(int dir)
        {
            int i = Mathf.Clamp((int)TelegraphSetting + dir, 0, TelegraphValues.Length - 1);
            SetTelegraph((Telegraph)i);
        }

        /// <summary>Continuous wheel input (-1..1) applied this frame (keyboard / hold buttons).</summary>
        public void SteerInput(float axis)
        {
            if (ControlsLocked) return;
            if (Mathf.Abs(axis) > 0.01f)
            {
                steerInput = Mathf.Clamp(axis, -1f, 1f);
                centering = false;
                if (Autopilot) SetAutopilot(false);
            }
        }
        // Contrôle de la direction (volant)
        public void SetSteer(float value, bool userInput = true)
        {
            if (ControlsLocked && userInput) return;
            Steer = Mathf.Clamp(value, -1f, 1f);
            centering = false;
            if (userInput)
            {
                ControlUsed?.Invoke(BoatControl.Wheel);
                if (Autopilot) SetAutopilot(false);
            }
        }
        // barre au centre volant position centre
        public void CenterWheel()
        {
            if (ControlsLocked) return;
            centering = true;
            ControlUsed?.Invoke(BoatControl.Wheel);
            if (Autopilot) SetAutopilot(false);
        }
        // utiliser le klaxon
        public void SetHorn(bool on)
        {
            if (ControlsLocked && on) return;
            if (HornOn == on) return;
            HornOn = on;
            if (on) ControlUsed?.Invoke(BoatControl.Horn);
            HornChanged?.Invoke(on);
        }
        // alllumer les lumieres 
        public void ToggleLights()
        {
            if (ControlsLocked) return;
            LightsOn = !LightsOn;
            ControlUsed?.Invoke(BoatControl.Lights);
            LightsChanged?.Invoke(LightsOn);
        }

        public void ToggleAutopilot() => SetAutopilot(!Autopilot, true);

        // Pilote automatique
        public void SetAutopilot(bool on, bool fromUser = false)
        {
            if (fromUser && ControlsLocked) return;
            if (on && !EngineOn)
            {
                Refused?.Invoke("Pilote automatique indisponible : moteur arrêté.");
                return;
            }
            if (Autopilot == on) return;
            Autopilot = on;
            AutopilotHeading = HeadingDeg;
            if (fromUser) ControlUsed?.Invoke(BoatControl.Autopilot);
            AutopilotChanged?.Invoke(on);
        }

        public void SetAutopilotHeading(float heading) => AutopilotHeading = Mathf.Repeat(heading, 360f);

        public void EmergencyStop()
        {
            if (ControlsLocked) return;
            ControlUsed?.Invoke(BoatControl.Emergency);
            Throttle = 0f;
            lastTelegraph = Telegraph.Stop;
            TelegraphChanged?.Invoke(Telegraph.Stop);
            StopEngine();
        }

        public void Refuel() => Fuel01 = 1f;

        // --Mise à jour des commandes et du moteur--
        void Update()
        {
           // Récupérer le temps écoulé
            float dt = Time.deltaTime;

            // Gérer la direction du volant
            if (Mathf.Abs(steerInput) > 0.01f)
            {
                Steer = Mathf.Clamp(Steer + steerInput * wheelTurnRate * dt, -1f, 1f);
                ControlUsed?.Invoke(BoatControl.Wheel);
            }
            // Recentrer automatiquement le volant
            else if (centering || autoCenterWheel)
            {
                Steer = Mathf.MoveTowards(Steer, 0f, wheelTurnRate * 1.5f * dt);
                if (Mathf.Abs(Steer) < 0.001f) centering = false;
            }
            steerInput = 0f;

            if (Autopilot) RunAutopilot();
            //Calculer l'angle du gouvernail
            RudderAngle = Mathf.MoveTowards(RudderAngle, Steer * maxDriveAngle, rudderRate * dt);

            // Gérer le démarrage du moteur
            if (EngineStarting)
            {
                startTimer -= dt;
                if (startTimer <= 0f)
                {
                    EngineStarting = false;
                    EngineOn = true;
                    EngineStarted?.Invoke();
                }
            }
            //Calculer le régime moteur RPM
            float target = EngineOn ? idleRpm + Mathf.Abs(Throttle) * (maxRpm - idleRpm) : (EngineStarting ? 260f : 0f);
            float rate = EngineOn || EngineStarting ? rpmResponse : rpmResponse * 0.8f;
            Rpm = Mathf.MoveTowards(Rpm, target, rate * dt);
            // Gérer la consommation de carburant
            if (EngineOn)
            {
                float burn = 4f + 56f * RpmNormalized * RpmNormalized; // l/h
                Fuel01 = Mathf.Max(0f, Fuel01 - burn / 3600f * dt * fuelTimeScale / fuelCapacity);
                if (Fuel01 <= 0f)
                {
                    StopEngine();
                    Refused?.Invoke("Panne sèche : réservoir vide !");
                }
            }
            // Gérer la consommation de carburant
            float tempTarget = EngineOn ? 72f + 18f * RpmNormalized : 18f;
            EngineTemp = Mathf.MoveTowards(EngineTemp, tempTarget, (EngineOn ? 1.5f : 0.4f) * dt);
            //Actualiser la profondeur
            sensorTimer -= dt;
            if (sensorTimer <= 0f)
            {
                sensorTimer = 0.2f;
                UpdateDepth();
            }
        }

        // Pilote automatique
        void RunAutopilot()
        {
            float error = Mathf.DeltaAngle(HeadingDeg, AutopilotHeading);
            float cmd = error * 0.03f - YawRateDeg * 0.06f;
            Steer = Mathf.MoveTowards(Steer, Mathf.Clamp(cmd, -0.7f, 0.7f), wheelTurnRate * Time.deltaTime);
        }
        // calculer la profondeur de l'eau sous le bateau
        void UpdateDepth()
        {
            float sea = OceanSystem.Instance != null ? OceanSystem.Instance.seaLevel : 0f;
            Vector3 origin = transform.position + Vector3.up * 2f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 400f, groundMask, QueryTriggerInteraction.Ignore))
                DepthUnderBoat = Mathf.Max(0f, sea - hit.point.y);
            else
                DepthUnderBoat = 120f;
        }
        // calcul des formules Physique et déplacement du bateau force et vecteurs
        void FixedUpdate()
        {
            var ocean = OceanSystem.Instance;
            float contact = buoyancy != null ? Mathf.Clamp01(buoyancy.SubmergedRatio * 1.4f) : 1f;

            Vector3 up = Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            Vector3 vel = rb.linearVelocity;
            float vF = Vector3.Dot(vel, fwd);
            float vL = Vector3.Dot(vel, right);
            ForwardSpeed = vF;

            // ---- propulsion (stern drive: thrust is vectored by the steering)
            Vector3 propWorld = transform.TransformPoint(propellerLocal);
            PropellerInWater = ocean == null || ocean.GetWaterHeight(propWorld) > propWorld.y - 0.15f;
            float thrust = 0f;
            if (EngineOn && Mathf.Abs(Throttle) > 0.02f)
            {
                float n = RpmNormalized;
                thrust = maxThrust * (0.04f + 0.96f * Mathf.Pow(n, 2.2f)) * Mathf.Sign(Throttle);
                if (Throttle < 0f) thrust *= reverseThrustFactor;
                if (!PropellerInWater) thrust *= 0.1f;
            }
            Load = Mathf.Clamp01(Mathf.Abs(thrust) / maxThrust - Mathf.Abs(vF) / 16f + 0.3f);
            if (Mathf.Abs(thrust) > 0f)
            {
                Vector3 dir = Quaternion.AngleAxis(-RudderAngle, transform.up) * transform.forward;
                rb.AddForceAtPosition(dir * thrust, propWorld, ForceMode.Force);
            }

            // ---- hull resistance
            float fq = vF >= 0f ? forwardDragQuad : forwardDragQuad * reverseDragFactor;
            Vector3 drag = -fwd * (vF * Mathf.Abs(vF) * fq + vF * forwardDragLinear);
            Vector3 lat = -right * (vL * Mathf.Abs(vL) * lateralDragQuad + vL * lateralDragLinear);
            rb.AddForce(drag * contact, ForceMode.Force);
            rb.AddForceAtPosition(lat * contact, transform.TransformPoint(new Vector3(0f, -0.3f, lateralCenterOffset)), ForceMode.Force);

            // ---- rudder effect of the drive leg while moving
            float yawRate = rb.angularVelocity.y;
            float rudderTorque = rudderYawCoef * vF * Mathf.Sin(RudderAngle * Mathf.Deg2Rad) * contact;
            rb.AddTorque(up * rudderTorque, ForceMode.Force);
            rb.AddTorque(up * (-yawRate * yawDamping * rb.mass * contact), ForceMode.Force);

            // ---- banking into turns
            rb.AddTorque(-transform.forward * (yawRate * vF * bankFactor * rb.mass * contact), ForceMode.Force);

            // ---- planing attitude: bow rises through the transition then levels out
            float kn = vF * 1.94384f;
            float hump = Mathf.Exp(-Mathf.Pow((kn - 12f) / 6f, 2f));
            float planed = Mathf.Clamp01((kn - 8f) / 10f);
            rb.AddTorque(-transform.right * (planingPitch * rb.mass * (hump * 1.0f + planed * 0.35f) * contact), ForceMode.Force);
            rb.AddForce(up * (rb.mass * 9.81f * planingLift * planed * contact), ForceMode.Force);
        }
    }
}
