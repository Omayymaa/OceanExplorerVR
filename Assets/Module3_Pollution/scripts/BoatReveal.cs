using System.Collections;
using UnityEngine;

/// <summary>
/// Cache le bateau au début du jeu. Quand la plage est propre à 100 % (tous les déchets de la plage
/// sont triés dans le bon bac), le bateau ARRIVE en naviguant depuis le large et vient s'amarrer
/// tout seul à son quai, avec le bruit du moteur. Ensuite il se verrouille (BoatBoarding) et on peut monter.
/// Se crée tout seul au lancement (aucun objet à ajouter dans la scène), uniquement dans une scène
/// qui contient à la fois un objet "Bateau" et un BeachProgress (donc la scène du module 3).
/// </summary>
public class BoatReveal : MonoBehaviour
{
    public static bool Revealed;
    public static bool Docked;

    [Tooltip("Distance (m) entre le point de départ au large et le quai.")]
    public float startDistance = 32f;
    [Tooltip("Durée (s) de l'arrivée.")]
    public float duration = 10f;
    [Tooltip("Limite en Z du point de départ (la mer s'arrête à environ 88).")]
    public float maxStartZ = 86f;

    GameObject boat;
    Vector3 dockPos;
    Quaternion dockRot;
    float checkAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Revealed = false; Docked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (Object.FindAnyObjectByType<BeachProgress>() == null) return;
        GameObject b = GameObject.Find("Bateau");
        if (b == null) return;

        var gate = new GameObject("BoatGate");
        var r = gate.AddComponent<BoatReveal>();
        r.boat = b;
        r.dockPos = b.transform.position;     // le quai = là où le bateau est placé dans la scène
        r.dockRot = b.transform.rotation;
    }

    void Start()
    {
        if (boat == null) { enabled = false; return; }
        boat.SetActive(false);
        Debug.Log("[BoatReveal] Bateau caché : il arrivera quand la plage sera propre à 100 %.");
    }

    void Update()
    {
        if (Revealed || boat == null) return;
        if (Time.time < checkAt) return;
        checkAt = Time.time + 0.25f;

        // BeachProgress compte les déchets de la plage après ~1,5 s.
        if (BeachProgress.Total <= 0) return;

        if (SortingBin.Correct >= BeachProgress.Total)
        {
            Revealed = true;
            Debug.Log("[BoatReveal] Plage propre à 100 % : le bateau arrive.");
            StartCoroutine(Arrive());
        }
    }

    IEnumerator Arrive()
    {
        AudioGuide.Play("guide_05_plage_propre");
        HUDMessage.ShowTimed("Plage propre ! Le bateau arrive", 5f);
        SoundFX.Correct();

        // Départ au large, en face du quai. Le bateau arrive en regardant vers la plage (cap opposé au quai).
        Vector3 start = dockPos + Vector3.forward * startDistance;
        start.z = Mathf.Min(start.z, maxStartZ);
        float dockYaw = dockRot.eulerAngles.y;

        boat.transform.SetPositionAndRotation(start, Quaternion.Euler(0f, dockYaw + 180f, 0f));
        boat.SetActive(true);

        Rigidbody rb = boat.GetComponent<Rigidbody>();
        bool wasKinematic = rb != null && rb.isKinematic;
        if (rb != null) rb.isKinematic = true;       // on pilote la position nous-mêmes pendant l'arrivée

        BoatEngineSound snd = boat.GetComponent<BoatEngineSound>();

        yield return null;   // laisse les Start() du bateau s'exécuter

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duration);

            float s = 1f - (1f - u) * (1f - u);                   // ralentit en approchant du quai
            Vector3 pos = Vector3.Lerp(start, dockPos, s);
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, u));
            Quaternion rot = Quaternion.Euler(0f, dockYaw + 180f * (1f - turn), 0f);

            boat.transform.SetPositionAndRotation(pos, rot);
            if (rb != null) { rb.position = pos; rb.rotation = rot; }

            if (snd != null) snd.ArrivalSound(true, 1f - u);
            yield return null;
        }

        boat.transform.SetPositionAndRotation(dockPos, dockRot);
        if (rb != null) { rb.position = dockPos; rb.rotation = dockRot; rb.isKinematic = wasKinematic; }
        if (snd != null) snd.ArrivalSound(false, 0f);

        Docked = true;
        HUDMessage.ShowTimed("Le bateau est amarré : tu peux monter à bord", 5f);
        Debug.Log("[BoatReveal] Bateau amarré à son quai.");
    }
}
