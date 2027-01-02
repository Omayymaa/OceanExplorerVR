using OceanExplorer;
using UnityEngine;

// Aide legere pour savoir ou aller : une petite fleche au-dessus de l'objectif en cours,
// et un texte court (sens + distance) utilise par la tablette et par le GPS.
// Ajoute par MissionManager au lancement : rien a placer dans la scene.
public class GuideObjectif : MonoBehaviour
{
    // Balise en mer, droit devant la sortie du port (trajet court et degage)
    public static readonly Vector3 Large = new Vector3(20f, 0f, 70f);
    const float RayonBalise = 30f;

    Transform fleche;

    // Le port a une entree etroite : la fleche se place d'abord en face, pour passer en ligne droite
    static readonly Vector3 FaceSortie = new Vector3(0f, 0f, -162f), FaceEntree = new Vector3(0f, 0f, -75f);
    public static Vector3 PointSuivant(BoatController b, Vector3 but)
    {
        if (b == null) return but;
        Vector3 p = b.transform.position;
        float x = Mathf.Abs(p.x);
        bool butDansLePort = but.z < -150f;
        if (but.z > -130f && p.z < -146f && x > 10f) return FaceSortie;         // dedans, on veut sortir
        if (but.z < -110f && p.z > -95f && x > 12f) return FaceEntree;          // dehors, on veut entrer
        if (butDansLePort && p.z > -148f && p.x < -12f) return FaceSortie;      // trop pres de la jetee ouest
        return but;
    }

    void Awake()
    {
        CreerBalise();
        AgrandirQuai();
    }

    void Start() => CreerFleche();

    void CreerBalise()
    {
        var go = new GameObject("Gate_cp_large");
        go.transform.position = Large;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(RayonBalise * 2f, 10f, RayonBalise * 2f);
        var c = go.AddComponent<Checkpoint>();
        c.checkpointId = "cp_large";
        c.displayName = "Balise en mer";

        // Copie d'une bouee du decor, sans collision : on peut passer dessus sans rien casser
        var modele = GameObject.Find("Buoy_Chenal vert");
        if (modele == null) return;
        var b = Instantiate(modele, Large, Quaternion.identity);
        b.name = "Balise_Large";
        foreach (var x in b.GetComponentsInChildren<Collider>()) Destroy(x);
    }

    // Zone d'arrivee plus large : pas besoin d'etre colle au quai
    void AgrandirQuai()
    {
        foreach (var z in FindObjectsByType<NavigationZone>())
        {
            if (z.type != ZoneType.Dock) continue;
            z.transform.position = new Vector3(-43f, 0f, -212f);
            z.GetComponent<BoxCollider>().size = new Vector3(30f, 10f, 56f);
        }
    }

    void CreerFleche()
    {
        var go = new GameObject("Fleche_Objectif", typeof(MeshFilter), typeof(MeshRenderer));
        fleche = go.transform;
        go.GetComponent<MeshFilter>().sharedMesh = Forme();
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        // Meme shader que les bouees : il est deja dans l'application finale
        var bouee = GameObject.Find("Buoy_Chenal vert");
        var source = bouee != null ? bouee.GetComponentInChildren<MeshRenderer>() : null;
        var m = new Material(source != null ? source.sharedMaterial.shader : Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", new Color(1f, 0.72f, 0.1f));
        m.SetFloat("_Smoothness", 0.2f);
        r.sharedMaterial = m;
        go.SetActive(false);
    }

    // Petite fleche qui pointe vers le bas (pointe en 0, 2 m de haut)
    static Mesh Forme()
    {
        Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        var v = new System.Collections.Generic.List<Vector3>();
        void Face(Vector3 a, Vector3 b, Vector3 c) { v.Add(a); v.Add(b); v.Add(c); }
        void Carre(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Face(a, b, c); Face(a, c, d); }
        const float L = 0.6f, T = 0.22f, H = 1.1f, S = 2f;
        Vector3[] l = { P(-L, H, -L), P(L, H, -L), P(L, H, L), P(-L, H, L) };
        Vector3[] t = { P(-T, H, -T), P(T, H, -T), P(T, H, T), P(-T, H, T) };
        Vector3[] s = { P(-T, S, -T), P(T, S, -T), P(T, S, T), P(-T, S, T) };
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            Face(Vector3.zero, l[i], l[j]);
            Carre(t[i], s[i], s[j], t[j]);
        }
        Carre(l[3], l[2], l[1], l[0]);
        Carre(s[3], s[2], s[1], s[0]);
        var tri = new int[v.Count];
        for (int i = 0; i < tri.Length; i++) tri[i] = i;
        var m = new Mesh { name = "Fleche" };
        m.SetVertices(v);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void LateUpdate()
    {
        var but = MissionManager.Instance != null ? MissionManager.Instance.TargetPosition : null;
        var bateau = BoatController.Player;
        float d = but.HasValue && bateau != null ? Distance(bateau, but.Value) : 0f;
        bool visible = d > 9f;       // tout pres, elle ne sert plus
        if (fleche.gameObject.activeSelf != visible) fleche.gameObject.SetActive(visible);
        if (!visible) return;
        float taille = Mathf.Clamp(d / 45f, 1f, 3.5f);   // reste lisible de loin, petite de pres
        fleche.localScale = Vector3.one * taille;
        fleche.position = new Vector3(but.Value.x, 5f + Mathf.Sin(Time.time * 2f) * 0.3f, but.Value.z);
        fleche.rotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
    }

    static float Distance(BoatController b, Vector3 but)
    {
        Vector3 v = but - b.transform.position;
        v.y = 0f;
        return v.magnitude;
    }

    /// <summary>"A droite, 120 m" : sens et distance de l'objectif, vide s'il n'y en a pas.</summary>
    public static string Texte()
    {
        var m = MissionManager.Instance;
        var b = BoatController.Player;
        if (m == null || b == null || !m.TargetPosition.HasValue) return "";
        Vector3 v = m.TargetPosition.Value - b.transform.position;
        v.y = 0f;
        int d = Mathf.RoundToInt(v.magnitude / 10f) * 10;
        if (d <= 10) return "Tu y es";
        float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(b.transform.forward, Vector3.up), v, Vector3.up);
        string sens = Mathf.Abs(a) < 12f ? "Tout droit" : Mathf.Abs(a) > 140f ? "Derrière toi" : a > 0f ? "À droite" : "À gauche";
        return sens + ", " + d + " m";
    }
}
