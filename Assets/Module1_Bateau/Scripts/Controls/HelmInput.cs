using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace OceanExplorer
{
    /// <summary>
    /// Une touche = une action. Clavier (test sans casque) : Z/S = gaz, Q/D = barre, E = moteur, B = STOP.
    /// Manettes VR (meme role) : stick gauche haut/bas = gaz, gauche/droite = barre,
    /// A = moteur, B = STOP. Actif seulement au poste de pilotage (voir LocomotionCabine).
    /// </summary>
    public class HelmInput : MonoBehaviour
    {
        public BoatController boat;

        InputAction stick, boutonA, boutonB;
        bool stickPret, barreAuStick, barreAuClavier;

        void OnEnable()
        {
            stick = new InputAction("Pilotage", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
            boutonA = new InputAction("Moteur", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
            boutonB = new InputAction("Stop", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}");
            stick.Enable(); boutonA.Enable(); boutonB.Enable();
            stickPret = false;
            barreAuStick = false;
            barreAuClavier = false;
        }

        void OnDisable()
        {
            stick?.Dispose(); boutonA?.Dispose(); boutonB?.Dispose();
            if ((barreAuStick || barreAuClavier) && boat != null) boat.CenterWheel();
        }

        void Manettes()
        {
            // Le simulateur imite A et B avec des touches du clavier : elles ont deja leur role ici
            var kb = Keyboard.current;
            if (XRSettings.isDeviceActive || kb == null || !kb.anyKey.isPressed)
            {
                if (boutonA.WasPressedThisFrame()) DashButton.Execute(DashAction.EngineToggle);
                if (boutonB.WasPressedThisFrame()) DashButton.Execute(DashAction.TelegraphStop);
            }

            Vector2 s = stick.ReadValue<Vector2>();
            float x = Mathf.Abs(s.x), y = Mathf.Abs(s.y);

            // Moteur eteint : le stick sert encore a marcher
            if (!boat.EngineOn) { stickPret = false; barreAuStick = false; return; }

            // Gaz : une poussee = un cran. Le stick doit revenir au centre entre deux crans,
            // donc marcher jusqu'au volant ne met jamais les gaz par erreur.
            if (y < 0.3f && x < 0.3f) stickPret = true;
            if (stickPret && y > 0.7f && y > x)
            {
                stickPret = false;
                boat.StepTelegraph(s.y > 0f ? 1 : -1);
                FlashTelegraph();
            }

            // Barre : progressive, et le volant revient au centre quand on lache le stick
            if (x > 0.25f && x > y)
            {
                barreAuStick = true;
                boat.SteerInput(s.x);
                DashButton.FlashButton(s.x < 0f ? DashAction.SteerPort : DashAction.SteerStarboard);
            }
            else if (barreAuStick)
            {
                barreAuStick = false;
                boat.CenterWheel();
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (boat == null || Time.timeScale <= 0f) return;
            if (GameManager.Instance != null && !GameManager.Instance.AcceptsDrivingInput)
            {
                return;
            }

            Manettes();
            if (kb == null) return;

            if (kb.eKey.wasPressedThisFrame) DashButton.Execute(DashAction.EngineToggle);
            if (kb.bKey.wasPressedThisFrame) DashButton.Execute(DashAction.TelegraphStop);

            // Engine off: ignored, so that walking up to the wheel with Z never opens the throttle by mistake
            if (boat.EngineOn && kb.wKey.wasPressedThisFrame) { boat.StepTelegraph(1); FlashTelegraph(); }
            if (boat.EngineOn && kb.sKey.wasPressedThisFrame) { boat.StepTelegraph(-1); FlashTelegraph(); }

            float steer = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            if (steer != 0f)
            {
                barreAuClavier = true;
                boat.SteerInput(steer);
                DashButton.FlashButton(steer < 0f ? DashAction.SteerPort : DashAction.SteerStarboard);
            }
            else if (barreAuClavier)
            {
                barreAuClavier = false;
                boat.CenterWheel();
            }
        }

        void FlashTelegraph()
        {
            switch (boat.TelegraphSetting)
            {
                case Telegraph.Astern: DashButton.FlashButton(DashAction.TelegraphAstern); break;
                case Telegraph.Stop: DashButton.FlashButton(DashAction.TelegraphStop); break;
                case Telegraph.Slow: DashButton.FlashButton(DashAction.TelegraphSlow); break;
                case Telegraph.Half: DashButton.FlashButton(DashAction.TelegraphHalf); break;
                case Telegraph.Full: DashButton.FlashButton(DashAction.TelegraphFull); break;
            }
        }
    }
}
