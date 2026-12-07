using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lecture du joystick pour piloter le bateau, tolérante :
/// - manette DROITE ou GAUCHE (selon celle que le simulateur pilote avec I/J/K/L) ;
/// - axe Primary ou Secondary 2D (selon la cible choisie dans le simulateur avec les touches 9 et 0).
/// On garde la valeur la plus forte. Partagé par BoatMotor (pilotage) et BoatAutoApproach (annulation).
/// </summary>
public static class BoatStickInput
{
    static InputAction action;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { action = null; }

    public static Vector2 Read()
    {
        if (action == null)
        {
            action = new InputAction("Pilotage bateau (tolérant)", InputActionType.Value);
            action.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            action.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            action.AddBinding("<XRController>{RightHand}/{Secondary2DAxis}");
            action.AddBinding("<XRController>{LeftHand}/{Secondary2DAxis}");
            action.Enable();
        }
        return action.ReadValue<Vector2>();
    }
}
