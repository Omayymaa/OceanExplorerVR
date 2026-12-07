using UnityEngine;

/// <summary>
/// Fait tourner le volant (objet SteeringWheel) quand on tourne avec le joystick droit (J / L dans le simulateur).
/// Il lit le même joystick que BoatMotor, tourne en douceur et revient au centre quand on lâche.
/// Le volant ne tourne que si le joueur est à bord et que le moteur est démarré (comme le pilotage).
/// À mettre sur l'objet SteeringWheel (enfant du modèle du bateau).
/// </summary>
public class BoatSteeringWheel : MonoBehaviour
{
    [Header("Rotation")]
    [Tooltip("Axe du volant dans le repère LOCAL du volant (plan incliné de 25° vers le pilote).")]
    public Vector3 axis = new Vector3(0f, -0.423f, -0.906f);
    [Tooltip("Angle maximum du volant (degrés) quand le joystick est à fond.")]
    public float maxAngle = 120f;
    [Tooltip("Vitesse de rotation du volant (degrés par seconde).")]
    public float speed = 360f;
    [Tooltip("Coche si le volant tourne dans le mauvais sens.")]
    public bool invert = false;

    BoatMotor motor;
    BoatBoarding boarding;
    BoatStartBar bar;
    Quaternion rest;
    float angle;

    void Start()
    {
        rest = transform.localRotation;
        motor = GetComponentInParent<BoatMotor>();
        boarding = GetComponentInParent<BoatBoarding>();
        bar = boarding != null ? boarding.GetComponentInChildren<BoatStartBar>(true) : null;
        if (motor == null) Debug.LogWarning("[BoatSteeringWheel] BoatMotor introuvable (doit être sur le Bateau, parent du volant).");
    }

    void Update()
    {
        float target = 0f;
        bool driving = motor != null && boarding != null && bar != null && boarding.IsAboard && bar.EngineOn;

        if (driving && motor.stick.action != null)
        {
            float x = motor.stick.action.ReadValue<Vector2>().x;
            if (Mathf.Abs(x) > motor.deadZone) target = x * maxAngle;
        }

        angle = Mathf.MoveTowards(angle, target, speed * Time.deltaTime);
        float a = invert ? -angle : angle;
        transform.localRotation = rest * Quaternion.AngleAxis(a, axis.normalized);
    }
}
