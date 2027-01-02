using OceanExplorer;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// A placer sur Wheelhouse. Rend le tableau de bord utilisable avec les controleurs :
// boutons (grip), volant (saisir et tourner), manette des gaz (saisir et pousser).
// Reutilise DashButton, SteeringWheel et ThrottleLever sans les modifier.
public class CommandesCabineXR : MonoBehaviour
{
    SteeringWheel volant;
    ThrottleLever manette;
    IXRSelectInteractor mainVolant, mainManette;
    float angleVolant, zManette, gazDepart;

    static readonly DashAction[] inactifs = { DashAction.CameraNext, DashAction.DemoMode, DashAction.Autopilot, DashAction.DayNight };

    [Tooltip("Deplacement de la main (m) pour passer de STOP a plein gaz.")]
    public float courseManette = 0.2f;

    void Start()
    {
        foreach (var commande in GetComponentsInChildren<Interactable>())
        {
            // Boutons inutiles a la mission : visibles, mais inactifs, pour ne jamais les activer par erreur
            if (commande is DashButton b && System.Array.IndexOf(inactifs, b.action) >= 0) { commande.enabled = false; continue; }

            // Les casters XRI ignorent les triggers : a faire avant AddComponent.
            foreach (var c in commande.GetComponentsInChildren<Collider>())
                c.isTrigger = false;

            var cible = commande;
            var xr = commande.gameObject.AddComponent<XRSimpleInteractable>();
            xr.firstHoverEntered.AddListener(_ => cible.SetHover(true));
            xr.lastHoverExited.AddListener(_ => cible.SetHover(false));
            xr.selectEntered.AddListener(a => Saisir(cible, a.interactorObject));
            xr.selectExited.AddListener(_ => Relacher(cible));
        }
    }

    void Saisir(Interactable commande, IXRSelectInteractor main)
    {
        // Le menu a l'ecran n'est pas visible dans le casque : la premiere action lance la mission.
        var jeu = GameManager.Instance;
        if (jeu != null && jeu.State == GameState.Menu) jeu.StartMission();

        commande.OnPress(default(RaycastHit));
        if (commande is SteeringWheel w)
        {
            volant = w;
            mainVolant = main;
            angleVolant = AngleVolant();
        }
        else if (commande is ThrottleLever l)
        {
            manette = l;
            mainManette = main;
            zManette = PositionMain(main, l.transform).z;
            gazDepart = BoatController.Player != null ? BoatController.Player.Throttle : 0f;
        }
    }

    void Relacher(Interactable commande)
    {
        commande.OnRelease();
        if (commande == volant) { volant = null; mainVolant = null; }
        if (commande == manette) { manette = null; mainManette = null; }
    }

    void Update()
    {
        var bateau = BoatController.Player;
        if (bateau == null) return;

        if (volant != null)
        {
            float a = AngleVolant();
            float delta = Mathf.DeltaAngle(angleVolant, a) * volant.rotationSign;
            angleVolant = a;
            if (Mathf.Abs(delta) > 0.05f) bateau.SetSteer(bateau.Steer + delta / volant.maxTurnDegrees);
        }
        if (manette != null)
        {
            float g = Mathf.Clamp(gazDepart + (PositionMain(mainManette, manette.transform).z - zManette) / courseManette, -1f, 1f);
            if (Mathf.Abs(g - bateau.Throttle) > 0.005f) bateau.SetThrottle(g);
        }
    }

    // Le volant tourne autour de son axe Y local.
    float AngleVolant()
    {
        Vector3 p = PositionMain(mainVolant, volant.transform);
        return Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
    }

    static Vector3 PositionMain(IXRSelectInteractor main, Transform repere)
        => repere.InverseTransformPoint(main.transform.position);
}
