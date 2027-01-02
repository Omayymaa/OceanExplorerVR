using OceanExplorer;
using UnityEngine;

// Conduite facile pour un debutant. Ajoute au bateau par MissionManager au lancement.
// 1. Le bateau tourne mieux a petite vitesse.
// 2. Il ralentit tout seul dans le port.
// 3. S'il touche la jetee ou le quai, il est repousse doucement : il ne reste jamais coince.
// Decocher le composant pour retrouver la conduite reelle.
public class AideConduite : MonoBehaviour
{
    [Tooltip("Vitesse de virage volant a fond (degres par seconde).")]
    public float virage = 11f;
    [Tooltip("Vitesse maximum dans le port (noeuds).")]
    public float vitessePort = 4.8f;
    [Tooltip("Force qui eloigne le bateau d'un obstacle touche (m/s2).")]
    public float repousse = 1.6f;

    BoatController bateau;
    Rigidbody rb;
    NavigationZone port;

    void Start()
    {
        bateau = GetComponent<BoatController>();
        rb = bateau.Body;
        foreach (var z in NavigationZone.All)
            if (z.type == ZoneType.Harbour) port = z;
    }

    void FixedUpdate()
    {
        float noeuds = bateau.ForwardKnots;

        // Virage : on complete seulement ce qui manque, dans le sens du volant (inverse en marche arriere)
        float force = Mathf.Clamp01(Mathf.Abs(noeuds) / 2f);
        if (bateau.EngineOn && Mathf.Abs(bateau.Steer) > 0.05f && force > 0.1f)
        {
            float voulu = virage * Mathf.Deg2Rad * bateau.Steer * Mathf.Sign(noeuds) * force;
            float manque = voulu - rb.angularVelocity.y;
            if (manque * voulu > 0f) rb.AddTorque(Vector3.up * manque * 2f, ForceMode.Acceleration);
        }

        // Port : freinage doux au-dessus de la limite
        if (port != null && port.PlayerInside && bateau.SpeedKnots > vitessePort)
        {
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            float trop = (bateau.SpeedKnots - vitessePort) * 0.514f;
            rb.AddForce(-v.normalized * Mathf.Min(trop * 1.5f, 3f), ForceMode.Acceleration);
        }
    }

    void OnCollisionStay(Collision c)
    {
        if (!enabled || rb == null || c.rigidbody != null || c.contactCount == 0) return;
        Vector3 n = Vector3.zero;
        for (int i = 0; i < c.contactCount; i++) n += c.GetContact(i).normal;
        n.y = 0f;
        if (n.sqrMagnitude < 0.01f) return;
        rb.AddForce(n.normalized * repousse, ForceMode.Acceleration);
    }

}
