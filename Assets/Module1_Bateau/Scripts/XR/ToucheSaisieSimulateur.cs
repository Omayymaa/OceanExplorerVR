using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Test au clavier, sans casque : XRI 3.6.1 attrape avec G, mais G lance deja le mode demo au volant.
// On garde donc F pour attraper, sans modifier les fichiers Samples partages par le groupe.
// Aucun effet avec un casque.
static class ToucheSaisieSimulateur
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Appliquer()
    {
        var simulateur = Object.FindAnyObjectByType<XRInteractionSimulator>();
        if (simulateur == null) return;
        Changer(simulateur.gripInput.inputActionReferencePerformed);
        Changer(simulateur.gripInput.inputActionReferenceValue);
    }

    static void Changer(InputActionReference r)
    {
        if (r == null || r.action == null) return;
        r.action.ApplyBindingOverride(new InputBinding { path = "<Keyboard>/g", overridePath = "<Keyboard>/f" });
    }
}
