using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Change le mode de saisie d'une manette : Toggle (un appui = tenir, un 2e appui = lâcher)
/// ou State (tenir seulement tant que le bouton est appuyé).
/// Utilisé par la pince et le sac, pour que le levier et la poignée gardent le mode normal.
/// </summary>
public static class GrabModeHelper
{
    public static void SetToggle(IXRInteractor interactor, bool toggle)
    {
        var input = interactor as XRBaseInputInteractor;
        if (input == null) return;
        input.selectActionTrigger = toggle
            ? XRBaseInputInteractor.InputTriggerType.Toggle
            : XRBaseInputInteractor.InputTriggerType.State;
    }
}
