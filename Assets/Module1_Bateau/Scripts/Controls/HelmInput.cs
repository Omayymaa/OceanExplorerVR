using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer
{
    /// <summary>
    /// Keyboard shortcuts for the dashboard. Keys are physical positions, so on an AZERTY keyboard
    /// W/A/S/D are the Z/Q/S/D keys. Each shortcut also animates the matching 3D button.
    /// </summary>
    public class HelmInput : MonoBehaviour
    {
        public BoatController boat;
        bool hornHeld;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || boat == null || Time.timeScale <= 0f) return;
            if (GameManager.Instance != null && !GameManager.Instance.AcceptsDrivingInput)
            {
                if (hornHeld) { boat.SetHorn(false); hornHeld = false; }
                return;
            }

            if (kb.eKey.wasPressedThisFrame) DashButton.Execute(DashAction.EngineToggle);
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) { boat.StepTelegraph(1); FlashTelegraph(); }
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) { boat.StepTelegraph(-1); FlashTelegraph(); }
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) DashButton.Execute(DashAction.TelegraphAstern);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) DashButton.Execute(DashAction.TelegraphStop);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) DashButton.Execute(DashAction.TelegraphSlow);
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) DashButton.Execute(DashAction.TelegraphHalf);
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) DashButton.Execute(DashAction.TelegraphFull);

            float steer = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) { steer -= 1f; DashButton.FlashButton(DashAction.SteerPort); }
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) { steer += 1f; DashButton.FlashButton(DashAction.SteerStarboard); }
            if (Mathf.Abs(steer) > 0f) boat.SteerInput(steer);
            if (kb.xKey.wasPressedThisFrame) DashButton.Execute(DashAction.SteerCenter);

            bool horn = kb.spaceKey.isPressed;
            if (horn != hornHeld)
            {
                hornHeld = horn;
                boat.SetHorn(horn);
                if (horn) DashButton.FlashButton(DashAction.Horn);
            }

            if (kb.lKey.wasPressedThisFrame) DashButton.Execute(DashAction.Lights);
            if (kb.pKey.wasPressedThisFrame) DashButton.Execute(DashAction.Autopilot);
            if (kb.bKey.wasPressedThisFrame) DashButton.Execute(DashAction.Emergency);
            if (kb.cKey.wasPressedThisFrame) DashButton.Execute(DashAction.CameraNext);
            if (kb.gKey.wasPressedThisFrame) DashButton.Execute(DashAction.DemoMode);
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
