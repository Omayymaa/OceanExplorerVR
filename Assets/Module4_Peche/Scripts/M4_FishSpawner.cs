using UnityEngine;
using UnityEngine.AI;

namespace OceanExplorer.Module4
{
    // Fait apparaître des poissons (instanciation) jusqu'à un maximum
    // Chaque poisson est choisi au hasard parmi plusieurs espèces
    public class M4_FishSpawner : MonoBehaviour
    {
        public GameObject[] fishPrefabs;   // Fish_Dorade, Fish_Loup, Fish_Sar, Fish_Merou
        public int maxFish = 10;
        public float spawnInterval = 2f;
        public float areaSize = 20f;

        void Start()
        {
            InvokeRepeating(nameof(SpawnFish), 0.5f, spawnInterval);
        }

        void SpawnFish()
        {
            if (fishPrefabs == null || fishPrefabs.Length == 0) return;

            // Recherche de GameObjects : combien de poissons existent déjà ?
            if (GameObject.FindGameObjectsWithTag("Fish").Length >= maxFish) return;

            Vector3 p = transform.position + new Vector3(
                Random.Range(-areaSize, areaSize), 0f, Random.Range(-areaSize, areaSize));

            // Espèce choisie au hasard
            GameObject prefab = fishPrefabs[Random.Range(0, fishPrefabs.Length)];

            // On place le poisson sur le NavMesh du fond marin
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                Instantiate(prefab, hit.position, Quaternion.identity, transform);
        }
    }
}