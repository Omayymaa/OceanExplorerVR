using OceanExplorer;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Relie l'ancrage (Chapitre 6, partie 3) a la mission :
// le moteur ne demarre que si le materiel de securite est range dans les sockets.
// A placer sur ValidationAssemblage, a cote de AssemblyStatus.
// Les sockets previennent par evenements : pas de verification a chaque image.
public class PreparationDepart : MonoBehaviour
{
    [SerializeField] BoatController bateau;
    [SerializeField] XRSocketInteractor[] sockets;

    [Header("Amarre au ponton")]
    [Tooltip("Retient le bateau a quai pendant la preparation, jusqu'aux premiers gaz.")]
    [SerializeField] float raideur = 0.8f;
    [SerializeField] float amortissement = 1.6f;

    bool amarre = true;
    Vector3 ancre;
    float capAncre;

    void Start()
    {
        ancre = bateau.transform.position;
        capAncre = bateau.HeadingDeg;
    }

    void FixedUpdate()
    {
        if (!amarre) return;
        if (bateau.EngineOn && Mathf.Abs(bateau.Throttle) > 0.05f)
        {
            amarre = false;
            SimEvents.Notify("Amarres larguées");
            return;
        }
        var rb = bateau.Body;
        Vector3 ecart = ancre - rb.position;
        ecart.y = 0f;
        Vector3 v = rb.linearVelocity;
        v.y = 0f;
        rb.AddForce(ecart * raideur - v * amortissement, ForceMode.Acceleration);
        float lacet = Mathf.DeltaAngle(bateau.HeadingDeg, capAncre) * Mathf.Deg2Rad;
        rb.AddTorque(Vector3.up * (lacet * raideur - rb.angularVelocity.y * amortissement), ForceMode.Acceleration);
    }

    void OnEnable()
    {
        foreach (var s in sockets)
        {
            if (s == null) continue;
            s.selectEntered.AddListener(OnRange);
            s.selectExited.AddListener(OnRetire);
            var socket = s;
            MissionManager.Conditions[s.name] = () => socket.hasSelection;   // ordre du superviseur
        }
        Verifier(false);
    }

    void OnDisable()
    {
        foreach (var s in sockets)
        {
            if (s == null) continue;
            s.selectEntered.RemoveListener(OnRange);
            s.selectExited.RemoveListener(OnRetire);
            MissionManager.Conditions.Remove(s.name);
        }
        if (bateau != null) bateau.StartBlockReason = null;
    }

    void OnRange(SelectEnterEventArgs args) => Verifier(true);
    void OnRetire(SelectExitEventArgs args) => Verifier(true);

    void Verifier(bool annoncer)
    {
        int ranges = 0;
        foreach (var s in sockets)
            if (s != null && s.hasSelection) ranges++;

        bool pret = sockets.Length > 0 && ranges == sockets.Length;
        string etat = "Matériel rangé : " + ranges + "/" + sockets.Length;
        if (bateau != null) bateau.StartBlockReason = pret ? null : etat + ". Range tout avant de démarrer.";
        if (annoncer) SimEvents.Notify(pret ? "Matériel prêt : tu peux démarrer le moteur" : etat);
    }
}
