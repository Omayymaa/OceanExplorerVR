using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

namespace OceanExplorer.Module4
{
    // Test sur PC seulement (à mettre sur l'objet « XR Interaction Simulator »).
    // Quand Unity perd le focus (on clique dans une autre fenêtre), l'Input System oublie que les manettes
    // sont suivies et ne le relit pas au retour : elles restent figées. Ce script le détecte et relit l'information.
    public class M4_SimulatorFocusFix : MonoBehaviour
    {
        TrackedPoseDriver[] drivers;

        void Start()
        {
            // La caméra et les deux manettes
            drivers = FindObjectsByType<TrackedPoseDriver>(FindObjectsInactive.Include);
        }

        void Update()
        {
            foreach (TrackedPoseDriver d in drivers)
                if (d != null && d.isActiveAndEnabled && IsFrozen(d.trackingStateInput.action)) Refresh(d);
        }

        // Figée : la manette envoie « suivie », mais l'action lit encore 0
        static bool IsFrozen(InputAction action)
        {
            if (action == null || !action.enabled || action.ReadValue<int>() != 0) return false;
            foreach (InputControl c in action.controls)
                if (c is IntegerControl state && state.device.enabled && state.ReadValue() != 0) return true;
            return false;
        }

        // Couper puis rallumer une action l'oblige à relire la valeur actuelle
        static void Refresh(TrackedPoseDriver d)
        {
            Restart(d.positionInput.action);
            Restart(d.rotationInput.action);
            Restart(d.trackingStateInput.action);
        }

        static void Restart(InputAction action)
        {
            if (action == null || !action.enabled) return;
            action.Disable();
            action.Enable();
        }
    }
}
