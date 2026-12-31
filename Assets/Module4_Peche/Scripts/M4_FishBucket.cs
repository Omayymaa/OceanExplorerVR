using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace OceanExplorer.Module4
{
    // Seau sur le pont : le poisson remonté saute tout seul dedans (petit vol en arc).
    // Sert aussi de base au vivier (M4_FishTank), qui change seulement la façon de placer les poissons.
    public class M4_FishBucket : MonoBehaviour
    {
        public static M4_FishBucket Instance { get; private set; }

        [Header("Placement des poissons")]
        public Transform fishSpot;          // fond du seau (objet vide enfant du seau)
        public float fishLength = 0.25f;    // taille d'un poisson dans le seau (en mètres)
        public float spread = 0.06f;        // écart entre les poissons
        public float stackHeight = 0.04f;   // chaque poisson est posé un peu plus haut
        public int maxVisible = 6;          // au-delà, le plus ancien disparaît

        [Header("Saut vers le seau")]
        public float flightTime = 0.9f;     // durée du vol (secondes)
        public float arcHeight = 0.8f;      // hauteur de l'arc

        readonly Queue<GameObject> fishes = new Queue<GameObject>();
        readonly Dictionary<string, int> countBySpecies = new Dictionary<string, int>();

        public int Total { get; private set; }

        void Awake()
        {
            Instance = this;
            if (fishSpot == null) fishSpot = transform;
        }

        // Combien de poissons de cette espèce sont gardés
        public int Count(string species)
        {
            return countBySpecies.TryGetValue(species, out int n) ? n : 0;
        }

        public void AddFish(GameObject fish, string species)
        {
            // 1) Le poisson ne nage plus : on coupe l'IA, la navigation et la physique
            fish.tag = "Untagged";   // le spawner ne le compte plus : un nouveau poisson pourra apparaître
            NavMeshAgent agent = fish.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            foreach (MonoBehaviour mb in fish.GetComponents<MonoBehaviour>())
                if (!(mb is M4_FishSpecies)) mb.enabled = false;
            foreach (Collider c in fish.GetComponentsInChildren<Collider>())
                c.enabled = false;
            Rigidbody rb = fish.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;

            // 2) Il devient enfant du seau (ou du vivier)
            fish.transform.SetParent(fishSpot, true);

            // 3) Il va à sa place
            Place(fish, species);

            // 4) Comptage
            Total++;
            countBySpecies[species] = Count(species) + 1;
        }

        // Placement dans le seau : posé au fond, un peu au hasard
        protected virtual void Place(GameObject fish, string species)
        {
            // Taille adaptée au seau
            Renderer[] rends = fish.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                foreach (Renderer r in rends) b.Encapsulate(r.bounds);
                float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (size > 0.0001f) fish.transform.localScale *= fishLength / size;
            }

            Vector2 r2 = Random.insideUnitCircle * spread;
            Vector3 endLocal = new Vector3(r2.x, stackHeight * (fishes.Count % 3), r2.y);
            Quaternion endRot = fishSpot.rotation * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            StartCoroutine(Fly(fish, endLocal, endRot));
            fishes.Enqueue(fish);

            // Pas trop de poissons visibles dans le seau
            while (fishes.Count > maxVisible)
            {
                GameObject old = fishes.Dequeue();
                if (old != null) Destroy(old);
            }
        }

        // Le poisson saute du bout de la canne jusqu'au seau, en tournant sur lui-même
        IEnumerator Fly(GameObject fish, Vector3 endLocal, Quaternion endRot)
        {
            Vector3 start = fish.transform.position;
            float t = 0f;
            while (t < 1f && fish != null)
            {
                t += Time.deltaTime / flightTime;
                Vector3 end = fishSpot.TransformPoint(endLocal);
                Vector3 p = Vector3.Lerp(start, end, t);
                p.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                fish.transform.position = p;
                fish.transform.rotation = endRot * Quaternion.Euler(0f, 0f, (1f - t) * 540f);
                yield return null;
            }
            if (fish == null) yield break;

            fish.transform.localPosition = endLocal;
            fish.transform.rotation = endRot;
            M4_SoundManager.Play(M4_Sound.Splash);
        }
    }
}
