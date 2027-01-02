using System;
using OceanExplorer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

// Locomotion du joueur (Chapitre 6, partie 4). A placer sur XR Origin (XR Rig).
// Le joueur arrive a pied sur le ponton (deplacement continu), monte a bord (teleportation),
// puis marche jusqu'a la cabine. A bord, il devient enfant du bateau et bouge avec lui.
// Bateau en route : deplacement et teleportation coupes (confort), le Snap Turn reste actif.
// Les zones de marche remplacent Character Controller et Gravity, qui pousseraient
// le bateau (un Rigidbody) de l'interieur.
[DefaultExecutionOrder(200)]
public class LocomotionCabine : MonoBehaviour
{
    [SerializeField] BoatController bateau;
    [SerializeField] Transform tete;
    [Tooltip("Dynamic Move Provider et Teleportation Areas.")]
    [SerializeField] Behaviour[] coupesEnRoute;
    [Tooltip("Pilotage au clavier : actif seulement au poste de pilotage.")]
    [SerializeField] Behaviour pilotageClavier;

    [Header("Seuils (noeuds)")]
    public float couperAuDessus = 1.5f;
    public float rendreAuDessous = 1f;

    [Header("Ponton (monde)")]
    public float hauteurPonton = 1.4f;
    public Rect zonePonton = Rect.MinMaxRect(-61.2f, -240f, -58.4f, -200f);

    [Header("Zones de marche a bord (repere du bateau, x et z)")]
    public Rect[] zonesBord =
    {
        Rect.MinMaxRect(-0.9f, -1.3f, 1.2f, 1.05f),     // cabine
        Rect.MinMaxRect(-1.0f, -4f, -0.6f, -1f),        // porte et couloir
        Rect.MinMaxRect(-1.5f, -5.4f, 1.5f, -3.8f),     // pont arriere
    };

    public bool ABord { get; private set; }
    public bool EnCabine => ABord && TeteLocale.z > -1.7f;
    public bool AuPoste => ABord && TeteLocale.z > 0.05f;
    Vector3 TeteLocale => bateau.transform.InverseTransformPoint(tete.position);

    bool enRoute;
    ContinuousMoveProvider mouvement;
    SnapTurnProvider rotation;
    bool sansCasque;

    void Start()
    {
        mouvement = GetComponentInChildren<ContinuousMoveProvider>(true);
        rotation = GetComponentInChildren<SnapTurnProvider>(true);
        if (rotation != null)
        {
            rotation.enableTurnAround = false;      // stick droit en arriere : pas de demi-tour surprise
            rotation.locomotionStarted += _ => rotation.enableTurnLeftRight = false;
        }
        sansCasque = !XRSettings.isDeviceActive && mouvement != null;
        // Sans casque, le clavier joue le role du stick : meme provider que dans le cours.
        if (sansCasque) mouvement.rightHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
    }

    // Positions physiques W A S D, donc Z Q S D sur un clavier AZERTY.
    void Update()
    {
        if (!sansCasque) return;
        var k = Keyboard.current;
        Vector2 v = Vector2.zero;
        bool pilote = pilotageClavier != null && pilotageClavier.enabled;   // au volant, ces touches pilotent
        if (k != null && !pilote)
        {
            v.x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
            v.y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
        }
        mouvement.rightHandMoveInput.manualValue = Vector2.ClampMagnitude(v, 1f);
    }

    void OnEnable()
    {
        ABord = transform.IsChildOf(bateau.transform);
        MissionManager.Conditions["pres_du_bateau"] = () => ABord || TeteLocale.z > -8f;
        MissionManager.Conditions["a_bord"] = () => ABord;
        MissionManager.Conditions["en_cabine"] = () => EnCabine;
    }

    void OnDisable()
    {
        foreach (var c in new[] { "pres_du_bateau", "a_bord", "en_cabine" }) MissionManager.Conditions.Remove(c);
    }

    void LateUpdate()
    {
        // Une poussee du stick droit = une rotation : il doit revenir au centre avant la suivante
        if (rotation != null && !rotation.enableTurnLeftRight && Mathf.Abs(rotation.rightHandTurnInput.ReadValue().x) < 0.3f)
            rotation.enableTurnLeftRight = true;
        CouperEnRoute();
        if (ABord) MarcherABord(); else MarcherSurPonton();
        // Au volant, et seulement une fois le materiel range : sinon Z mettrait les gaz en marchant
        bool poste = AuPoste && string.IsNullOrEmpty(bateau.StartBlockReason);
        if (pilotageClavier != null && pilotageClavier.enabled != poste) pilotageClavier.enabled = poste;
        // Meme stick pour marcher et pour piloter : au volant moteur allume il pilote, sinon il fait marcher
        bool marche = !enRoute && !(poste && (bateau.EngineOn || bateau.EngineStarting));
        if (mouvement != null && mouvement.enabled != marche) mouvement.enabled = marche;
    }

    void CouperEnRoute()
    {
        float v = bateau.SpeedKnots;
        bool nouveau = enRoute ? v > rendreAuDessous : v > couperAuDessus;
        if (nouveau == enRoute) return;
        enRoute = nouveau;
        foreach (var b in coupesEnRoute)
            if (b != null) b.enabled = !enRoute;
    }

    void MarcherSurPonton()
    {
        // La teleportation vient de l'amener sur le bateau : il en devient l'enfant.
        Vector3 local = TeteLocale;
        if (local.x > -2f && local.x < 2f && local.z > -9f && local.z < 3f)
        {
            ABord = true;
            transform.SetParent(bateau.transform, true);
            MarcherABord();
            return;
        }
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 t = tete.position;
        Vector3 p = transform.position;
        p.x += Mathf.Clamp(t.x, zonePonton.xMin, zonePonton.xMax) - t.x;
        p.z += Mathf.Clamp(t.z, zonePonton.yMin, zonePonton.yMax) - t.z;
        p.y = hauteurPonton;
        transform.position = p;
    }

    void MarcherABord()
    {
        Vector3 t = TeteLocale;
        if (t.x < -2.4f)    // teleporte vers le ponton
        {
            ABord = false;
            transform.SetParent(null, true);
            MarcherSurPonton();
            return;
        }
        transform.localRotation = Quaternion.Euler(0f, transform.localEulerAngles.y, 0f);
        t = TeteLocale;
        Vector2 voulu = new Vector2(t.x, t.z);
        Vector2 permis = PlusProche(voulu);
        Vector3 p = transform.localPosition;
        p.x += permis.x - voulu.x;
        p.z += permis.y - voulu.y;
        p.y = HauteurSol(permis.y);
        transform.localPosition = p;
    }

    // Point autorise le plus proche : on glisse le long des parois au lieu de les traverser.
    Vector2 PlusProche(Vector2 v)
    {
        Vector2 meilleur = v;
        float dMin = float.MaxValue;
        foreach (var r in zonesBord)
        {
            var c = new Vector2(Mathf.Clamp(v.x, r.xMin, r.xMax), Mathf.Clamp(v.y, r.yMin, r.yMax));
            float d = (c - v).sqrMagnitude;
            if (d < dMin) { dMin = d; meilleur = c; }
        }
        return meilleur;
    }

    // Sol de la cabine a 1,33 m, pont arriere plus bas, petite marche a la porte.
    static float HauteurSol(float z)
    {
        float pont = Mathf.Lerp(1.017f, 1.082f, Mathf.InverseLerp(-5.4f, -2.1f, z));
        return Mathf.Lerp(pont, 1.33f, Mathf.InverseLerp(-2.35f, -1.95f, z));
    }
}
