using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ocean Explorer VR - Module 2
// Gestionnaire général d'espace (un seul dans la scène, ex. sur un objet vide "M2_SpaceManager").
//  1) Zones protégées : autour des objets importants (huître, points de téléportation,
//     caméra, manettes...), le décor aléatoire est caché et les animaux sont repoussés.
//  2) Décor solide : les animaux ne traversent plus les rochers / coraux.
//  3) Animaux entre eux : les tortues, crabes, poissons ne rentrent plus les uns dans les autres.
// Tout est calculé par géométrie : aucun collider n'est ajouté, donc le scanner,
// la téléportation et le grab ne sont pas modifiés.
public class M2_SpaceManager : MonoBehaviour
{
    [System.Serializable]
    public class ProtectedZone
    {
        [Tooltip("Objet à protéger (Huitre_Perle, Point_Herbier, Main Camera, Right Controller...)")]
        public Transform target;

        [Tooltip("Rayon de la zone en mètres")]
        public float radius = 2f;

        [Tooltip("Cacher le décor aléatoire qui touche cette zone au démarrage")]
        public bool clearDecor = true;
    }

    [Header("1) Zones protégées")]
    public List<ProtectedZone> zones = new List<ProtectedZone>();

    [Header("Objets jamais touchés (ni cachés, ni déplacés)")]
    [Tooltip("Ex. : XR Origin (XR Rig), Diver")]
    public Transform[] ignore;

    [Header("2) Décor solide")]
    [Tooltip("Taille minimale d'un décor pour qu'il soit solide (les petites algues restent traversables)")]
    public float minSolidSize = 0.6f;

    [Tooltip("Taille maximale d'un décor (au-delà : terrain, eau, rayons de lumière... ignorés)")]
    public float maxDecorSize = 8f;

    [Header("3) Animaux")]
    [Tooltip("Optionnel : parents dont les enfants sont des animaux (en plus des objets avec Animator)")]
    public Transform[] animalParents;

    [Tooltip("Rayon minimum / maximum d'un animal (calculé à partir de sa taille)")]
    public float minAnimalRadius = 0.15f;
    public float maxAnimalRadius = 1.5f;

    [Header("Réglages")]
    [Tooltip("Attente avant le premier nettoyage (laisse les spawners créer leurs objets)")]
    public float startDelay = 0.5f;

    [Tooltip("Toutes les combien de secondes on cherche les nouveaux objets des spawners")]
    public float refreshEvery = 2f;

    // --- Données internes ---
    private class Animal
    {
        public Transform root;    // objet qui bouge
        public Vector3 offset;    // centre du corps par rapport au pivot (local)
        public float radius;      // taille du corps
    }

    private readonly List<Animal> animals = new List<Animal>();
    private readonly HashSet<Transform> knownAnimals = new HashSet<Transform>();
    private readonly List<Bounds> solidDecor = new List<Bounds>();
    private readonly HashSet<Renderer> processedRenderers = new HashSet<Renderer>();
    private bool ready;

    IEnumerator Start()
    {
        // Laisse les spawners placer leurs objets
        yield return new WaitForSeconds(startDelay);
        ScanScene();
        ready = true;

        // Recherche régulière des nouveaux objets (spawners qui créent pendant le jeu)
        while (true)
        {
            yield return new WaitForSeconds(refreshEvery);
            ScanScene();
        }
    }

    // ------------------------------------------------------------------
    // Recherche des animaux et du décor
    // ------------------------------------------------------------------
    private void ScanScene()
    {
        FindAnimals();
        FindDecor();
    }

    private void FindAnimals()
    {
        // Nettoie les animaux détruits
        animals.RemoveAll(a => a.root == null);

        // a) Tous les objets avec un Animator (modèles animés : tortues, poissons...)
        foreach (Animator anim in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            TryAddAnimal(anim.transform);

        // b) Les enfants des parents indiqués à la main
        if (animalParents != null)
        {
            foreach (Transform parent in animalParents)
            {
                if (parent == null) continue;
                foreach (Transform child in parent) TryAddAnimal(child);
            }
        }
    }

    private void TryAddAnimal(Transform t)
    {
        if (t == null || knownAnimals.Contains(t)) return;
        if (IsIgnored(t) || IsInsideProtectedObject(t)) return;

        // Taille du corps à partir de ses rendus
        Renderer[] rends = t.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return;
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

        Animal a = new Animal
        {
            root = t,
            offset = t.InverseTransformPoint(b.center),
            radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 0.8f, minAnimalRadius, maxAnimalRadius)
        };
        animals.Add(a);
        knownAnimals.Add(t);
    }

    private void FindDecor()
    {
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (processedRenderers.Contains(r)) continue;
            processedRenderers.Add(r);

            if (!r.gameObject.activeInHierarchy) continue;
            if (IsIgnored(r.transform) || IsInsideProtectedObject(r.transform)) continue;

            // On ignore les effets (bulles, particules, lignes)
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;

            // On ignore les animaux (gérés à part)
            if (r.GetComponentInParent<Animator>() != null) continue;
            if (IsChildOfAnimalParent(r.transform)) continue;

            Bounds b = r.bounds;
            float size = Mathf.Max(b.size.x, b.size.z);
            if (size > maxDecorSize) continue; // terrain, eau, gros objets

            // Le décor touche-t-il une zone protégée ? -> on le cache
            if (TouchesClearZone(b))
            {
                r.gameObject.SetActive(false);
                continue;
            }

            // Sinon, s'il est assez grand, il devient "solide" pour les animaux
            if (size >= minSolidSize) solidDecor.Add(b);
        }
    }

    // ------------------------------------------------------------------
    // Séparation à chaque image (après le mouvement des animaux)
    // ------------------------------------------------------------------
    void LateUpdate()
    {
        if (!ready) return;

        for (int i = 0; i < animals.Count; i++)
        {
            Animal a = animals[i];
            if (a.root == null || !a.root.gameObject.activeInHierarchy) continue;

            Vector3 center = a.root.TransformPoint(a.offset);
            Vector3 push = Vector3.zero;

            // 1) Zones protégées : on repousse l'animal hors du cercle
            foreach (ProtectedZone z in zones)
            {
                if (z.target == null || !z.target.gameObject.activeInHierarchy) continue;
                Vector3 d = Flat(center - z.target.position);
                float minDist = z.radius + a.radius;
                float dist = d.magnitude;
                if (dist < minDist)
                    push += SafeDir(d) * (minDist - dist);
            }

            // 2) Décor solide : on sort l'animal du rocher / corail
            foreach (Bounds b in solidDecor)
            {
                // Test rapide : trop loin, on passe
                if ((b.center - center).sqrMagnitude > Sq(b.extents.magnitude + a.radius)) continue;

                Vector3 closest = b.ClosestPoint(center);
                Vector3 d = Flat(center - closest);
                float dist = d.magnitude;

                if (b.Contains(center))
                {
                    // Centre dans le décor : on sort par le côté le plus proche
                    Vector3 fromMid = Flat(center - b.center);
                    float exitDist = Mathf.Max(b.extents.x, b.extents.z) - fromMid.magnitude + a.radius;
                    push += SafeDir(fromMid) * Mathf.Max(exitDist, 0f);
                }
                else if (dist < a.radius)
                {
                    push += SafeDir(d) * (a.radius - dist);
                }
            }

            // 3) Animaux entre eux : chacun recule de la moitié du chevauchement
            for (int j = 0; j < animals.Count; j++)
            {
                if (j == i) continue;
                Animal o = animals[j];
                if (o.root == null || !o.root.gameObject.activeInHierarchy) continue;

                Vector3 oc = o.root.TransformPoint(o.offset);
                Vector3 d = center - oc;
                float minDist = a.radius + o.radius;
                if (d.sqrMagnitude >= minDist * minDist) continue;

                // Même hauteur à peu près ? (sinon un poisson passe au-dessus d'une tortue)
                if (Mathf.Abs(d.y) > minDist) continue;

                Vector3 f = Flat(d);
                float dist = f.magnitude;
                push += SafeDir(f, i, j) * ((minDist - dist) * 0.5f);
            }

            // Applique la correction (horizontale, l'animal garde sa hauteur)
            if (push.sqrMagnitude > 0f)
                a.root.position += push;
        }
    }

    // ------------------------------------------------------------------
    // Petits outils
    // ------------------------------------------------------------------
    private bool TouchesClearZone(Bounds b)
    {
        foreach (ProtectedZone z in zones)
        {
            if (z.target == null || !z.clearDecor) continue;
            Vector3 closest = b.ClosestPoint(z.target.position);
            if ((closest - z.target.position).sqrMagnitude < z.radius * z.radius) return true;
        }
        return false;
    }

    // Vrai si l'objet fait partie d'un objet à ignorer (plongeur, rig XR...)
    private bool IsIgnored(Transform t)
    {
        if (t.IsChildOf(transform)) return true;
        if (ignore == null) return false;
        foreach (Transform ig in ignore)
            if (ig != null && t.IsChildOf(ig)) return true;
        return false;
    }

    // Vrai si l'objet fait partie d'un objet protégé (ex. l'huître avec son Animator)
    private bool IsInsideProtectedObject(Transform t)
    {
        foreach (ProtectedZone z in zones)
            if (z.target != null && t.IsChildOf(z.target)) return true;
        return false;
    }

    private bool IsChildOfAnimalParent(Transform t)
    {
        if (animalParents == null) return false;
        foreach (Transform p in animalParents)
            if (p != null && t != p && t.IsChildOf(p)) return true;
        return false;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static float Sq(float v) { return v * v; }

    // Direction normalisée, avec une direction de secours si les deux points sont confondus
    private static Vector3 SafeDir(Vector3 v, int a = 0, int b = 1)
    {
        if (v.sqrMagnitude > 0.0001f) return v.normalized;
        return (a < b) ? Vector3.right : Vector3.left;
    }

    // Dessine les zones protégées dans la vue Scene (cercles verts)
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        foreach (ProtectedZone z in zones)
        {
            if (z.target == null) continue;
            Vector3 c = z.target.position;
            const int steps = 32;
            for (int i = 0; i < steps; i++)
            {
                float a1 = i * Mathf.PI * 2f / steps;
                float a2 = (i + 1) * Mathf.PI * 2f / steps;
                Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * z.radius,
                                c + new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * z.radius);
            }
        }
    }
}