using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    public enum DashAction
    {
        EngineToggle, Horn, Lights, Autopilot, Emergency,
        TelegraphAstern, TelegraphStop, TelegraphSlow, TelegraphHalf, TelegraphFull,
        SteerPort, SteerCenter, SteerStarboard, CameraNext, DemoMode, DayNight,
    }

    /// <summary>Physical push button of the dashboard with press animation and status LED.</summary>
    public class DashButton : Interactable
    {
        static readonly Dictionary<DashAction, DashButton> Registry = new Dictionary<DashAction, DashButton>();

        public DashAction action;
        public Transform cap;
        public float pressDepth = 0.006f;
        public Renderer led;
        [ColorUsage(false, true)] public Color ledOnColor = new Color(0.2f, 3f, 0.6f);
        [ColorUsage(false, true)] public Color ledOffColor = new Color(0.02f, 0.03f, 0.03f);

        bool held;
        float flash;
        Vector3 capRest;
        MaterialPropertyBlock ledBlock;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public bool IsHoldAction => action == DashAction.Horn || action == DashAction.SteerPort || action == DashAction.SteerStarboard;

        public override string HotkeyHint
        {
            get
            {
                switch (action)
                {
                    case DashAction.EngineToggle: return KeyName("e");
                    case DashAction.Horn: return "Espace";
                    case DashAction.Lights: return KeyName("l");
                    case DashAction.Autopilot: return KeyName("p");
                    case DashAction.Emergency: return KeyName("b");
                    case DashAction.TelegraphAstern: return "1";
                    case DashAction.TelegraphStop: return "2";
                    case DashAction.TelegraphSlow: return "3";
                    case DashAction.TelegraphHalf: return "4";
                    case DashAction.TelegraphFull: return "5";
                    case DashAction.SteerPort: return KeyName("a") + " / ←";
                    case DashAction.SteerCenter: return KeyName("x");
                    case DashAction.SteerStarboard: return KeyName("d") + " / →";
                    case DashAction.CameraNext: return KeyName("c");
                    case DashAction.DayNight: return KeyName("n");
                    case DashAction.DemoMode: return KeyName("g");
                }
                return "";
            }
        }

        public static string KeyName(string usKey)
        {
            // Physical key position -> label on the user's layout (W shows "Z" on AZERTY).
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && System.Enum.TryParse(usKey, true, out UnityEngine.InputSystem.Key key))
            {
                var control = kb[key];
                if (control != null && !string.IsNullOrEmpty(control.displayName)) return control.displayName.ToUpperInvariant();
            }
            return usKey.ToUpperInvariant();
        }

        public static DashButton Find(DashAction a) => Registry.TryGetValue(a, out var b) ? b : null;

        /// <summary>Animates the button as if it had been pressed (keyboard shortcut, AI driver).</summary>
        public static void FlashButton(DashAction a)
        {
            var b = Find(a);
            if (b != null) b.flash = 0.18f;
        }

        void OnEnable() => Registry[action] = this;

        void OnDisable()
        {
            if (Registry.TryGetValue(action, out var b) && b == this) Registry.Remove(action);
        }

        void Awake()
        {
            if (cap != null) capRest = cap.localPosition;
            ledBlock = new MaterialPropertyBlock();
        }

        public override void OnPress(RaycastHit hit)
        {
            held = true;
            BoatAudio.Instance?.PlayClick(transform.position);
            Execute(this.action);
        }

        public override void OnRelease()
        {
            held = false;
            if (action == DashAction.Horn) Boat?.SetHorn(false);
        }

        public static void Execute(DashAction action)
        {
            var boat = BoatController.Player;
            switch (action)
            {
                case DashAction.EngineToggle: boat?.ToggleEngine(); break;
                case DashAction.Horn: boat?.SetHorn(true); break;
                case DashAction.Lights: boat?.ToggleLights(); break;
                case DashAction.Autopilot: boat?.ToggleAutopilot(); break;
                case DashAction.Emergency: boat?.EmergencyStop(); break;
                case DashAction.TelegraphAstern: boat?.SetTelegraph(Telegraph.Astern); break;
                case DashAction.TelegraphStop: boat?.SetTelegraph(Telegraph.Stop); break;
                case DashAction.TelegraphSlow: boat?.SetTelegraph(Telegraph.Slow); break;
                case DashAction.TelegraphHalf: boat?.SetTelegraph(Telegraph.Half); break;
                case DashAction.TelegraphFull: boat?.SetTelegraph(Telegraph.Full); break;
                case DashAction.SteerCenter: boat?.CenterWheel(); break;
                case DashAction.CameraNext: CameraRig.Instance?.NextMode(); break;
                case DashAction.DemoMode: DriverAgent.Instance?.ToggleDemoMode(); break;
                case DashAction.DayNight: DayNightController.Instance?.Toggle(); break;
            }
            FlashButton(action);
        }

        void Update()
        {
            var boat = Boat;
            if (held && boat != null)
            {
                if (action == DashAction.SteerPort) boat.SteerInput(-1f);
                else if (action == DashAction.SteerStarboard) boat.SteerInput(1f);
            }
            flash -= Time.deltaTime;

            if (cap != null)
            {
                bool down = held || flash > 0f;
                Vector3 target = capRest - Vector3.up * (down ? pressDepth : 0f);
                cap.localPosition = Vector3.Lerp(cap.localPosition, target, Time.deltaTime * 30f);
            }

            if (led != null && boat != null)
            {
                bool on = false;
                Color col = ledOnColor;
                switch (action)
                {
                    case DashAction.EngineToggle:
                        on = boat.EngineOn || (boat.EngineStarting && Mathf.Repeat(Time.time, 0.3f) < 0.15f);
                        break;
                    case DashAction.Lights: on = boat.LightsOn; break;
                    case DashAction.Autopilot: on = boat.Autopilot; break;
                    case DashAction.Horn: on = boat.HornOn; break;
                    case DashAction.Emergency: on = !boat.EngineOn && Mathf.Repeat(Time.time, 1.2f) < 0.6f; col = new Color(3f, 0.2f, 0.1f); break;
                    case DashAction.TelegraphAstern: on = boat.TelegraphSetting == Telegraph.Astern; col = new Color(3f, 0.6f, 0.1f); break;
                    case DashAction.TelegraphStop: on = boat.TelegraphSetting == Telegraph.Stop; col = new Color(3f, 0.2f, 0.15f); break;
                    case DashAction.TelegraphSlow: on = boat.TelegraphSetting == Telegraph.Slow; break;
                    case DashAction.TelegraphHalf: on = boat.TelegraphSetting == Telegraph.Half; break;
                    case DashAction.TelegraphFull: on = boat.TelegraphSetting == Telegraph.Full; break;
                    case DashAction.DemoMode: on = DriverAgent.Instance != null && DriverAgent.Instance.DemoMode; col = new Color(0.4f, 1.2f, 3f); break;
                    case DashAction.DayNight: on = DayNightController.Instance != null && DayNightController.Instance.Night; col = new Color(0.5f, 0.7f, 3f); break;
                    default: on = held || flash > 0f; break;
                }
                ledBlock ??= new MaterialPropertyBlock();
                led.GetPropertyBlock(ledBlock);
                ledBlock.SetColor(EmissionId, on ? col : ledOffColor);
                led.SetPropertyBlock(ledBlock);
            }
        }
    }
}
