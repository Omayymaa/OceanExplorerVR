using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Mouettes qui volent en cercles au-dessus de la plage et de la mer.
/// - Se cree tout seul au lancement de la scene (comme AmbientSound) : rien a ajouter dans la Hierarchy.
/// - Modele : Assets/Module3_Pollution/Resources/Birds/M4_Mouette.fbx (parties "Corps", "Aile_D", "Aile_G").
///   Le bec du modele pointe vers +Z. Si les mouettes volaient a reculons, mets modelYawOffset a 180.
/// - Les ailes battent par rotation autour de l'axe avant (Z) de chaque aile.
/// - Pour desactiver : decocher "enabled" sur l'objet SeagullFlock en Play, ou supprimer ce script.
/// </summary>
public class SeagullFlock : MonoBehaviour
{
    [System.Serializable]
    public class Zone
    {
        public string name;
        public Vector3 center;        // centre du cercle de vol (le Y est ignore, voir altitude)
        public int count = 4;
        public Vector2 radius = new Vector2(12f, 25f);    // rayon du cercle (m)
        public Vector2 altitude = new Vector2(9f, 16f);   // hauteur au-dessus de l'eau/sable (m)
        public Vector2 speed = new Vector2(4f, 7f);       // vitesse (m/s)
    }

    [Header("Modele")]
    public string resourcePath = "Birds/M4_Mouette";
    public float modelScale = 0.8f;       // le modele fait 1,6 m d'envergure : 0,8 = une mouette realiste
    public float modelYawOffset = 0f;     // 180 si le bec pointe du mauvais cote

    [Header("Battement d'ailes")]
    public float flapSpeed = 5f;          // battements par seconde (environ)
    public float flapAngle = 28f;         // amplitude en degres
    public Color bodyColor = new Color(0.95f, 0.95f, 0.96f);

    [Header("Zones")]
    public Zone[] zones =
    {
        new Zone { name = "Plage", center = new Vector3(7f, 0f, 40f), count = 4,
                   radius = new Vector2(12f, 24f), altitude = new Vector2(9f, 16f), speed = new Vector2(4f, 6.5f) },
        new Zone { name = "Mer",   center = new Vector3(0f, 0f, 72f), count = 5,
                   radius = new Vector2(18f, 36f), altitude = new Vector2(6f, 14f), speed = new Vector2(5f, 8f) },
    };

    class Gull
    {
        public Transform root, wingL, wingR;
        public Vector3 center;
        public float radius, altitude, speed, angle, dir, phase, bobAmp, bobSpeed;
    }

    readonly List<Gull> gulls = new List<Gull>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!SceneManager.GetActiveScene().path.Contains("Module3_Pollution")) return;
        if (FindFirstObjectByType<SeagullFlock>() == null)
            new GameObject("SeagullFlock").AddComponent<SeagullFlock>();
    }

    void Start()
    {
        GameObject prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null)
        {
            Debug.Log("[SeagullFlock] Modele introuvable (Resources/" + resourcePath + ") : mouettes desactivees.");
            enabled = false;
            return;
        }

        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", bodyColor);
        mpb.SetColor("_Color", bodyColor);

        int total = 0;
        foreach (Zone z in zones)
        {
            for (int i = 0; i < z.count; i++)
            {
                Gull g = new Gull();
                GameObject go = Instantiate(prefab, transform);
                go.name = "Mouette_" + z.name + "_" + (i + 1);
                go.transform.localScale = Vector3.one * modelScale;
                g.root = go.transform;
                g.wingL = FindDeep(go.transform, "Aile_G");
                g.wingR = FindDeep(go.transform, "Aile_D");
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    r.SetPropertyBlock(mpb);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // economie VR : pas d'ombre
                }
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);

                g.center = z.center;
                g.radius = Random.Range(z.radius.x, z.radius.y);
                g.altitude = Random.Range(z.altitude.x, z.altitude.y);
                g.speed = Random.Range(z.speed.x, z.speed.y);
                g.angle = Random.Range(0f, Mathf.PI * 2f);
                g.dir = Random.value < 0.5f ? 1f : -1f;
                g.phase = Random.Range(0f, 10f);
                g.bobAmp = Random.Range(0.4f, 1.2f);
                g.bobSpeed = Random.Range(0.3f, 0.7f);
                gulls.Add(g);
                total++;
                Place(g, 0f);
            }
        }
        Debug.Log("[SeagullFlock] " + total + " mouettes lancees (plage + mer).");
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (Gull g in gulls) { Place(g, dt); Flap(g); }
    }

    void Place(Gull g, float dt)
    {
        g.angle += g.dir * (g.speed / g.radius) * dt;
        Vector3 pos = g.center + new Vector3(Mathf.Cos(g.angle) * g.radius, 0f, Mathf.Sin(g.angle) * g.radius);
        pos.y = g.altitude + Mathf.Sin(Time.time * g.bobSpeed + g.phase) * g.bobAmp;

        // tangente du cercle = direction de vol
        Vector3 tangent = new Vector3(-Mathf.Sin(g.angle), 0f, Mathf.Cos(g.angle)) * g.dir;
        Quaternion yaw = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
        // inclinaison vers l'interieur du virage (la mouette se penche)
        float bank = -g.dir * 14f;
        g.root.SetPositionAndRotation(pos, yaw * Quaternion.Euler(0f, 0f, bank));
    }

    void Flap(Gull g)
    {
        // ailes : battement + courtes phases de plane (le battement ralentit par moments)
        float glide = 0.5f + 0.5f * Mathf.Sin(Time.time * 0.35f + g.phase);          // 0..1
        float amp = flapAngle * Mathf.Lerp(0.25f, 1f, glide);
        float a = Mathf.Sin(Time.time * flapSpeed * Mathf.PI * 2f * 0.5f + g.phase) * amp;
        if (g.wingL != null) g.wingL.localRotation = Quaternion.Euler(0f, 0f, a);
        if (g.wingR != null) g.wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform r = FindDeep(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }
}
