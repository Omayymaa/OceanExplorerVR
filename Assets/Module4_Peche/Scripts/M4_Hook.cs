using UnityEngine;

namespace OceanExplorer.Module4
{
    // Hameçon : porte l'appât, détecte l'eau (trigger), coule, reçoit un poisson ou un déchet, remonte
    [RequireComponent(typeof(Rigidbody))]
    public class M4_Hook : MonoBehaviour
    {
        public float sinkDepth = -2.5f;   // profondeur max (y) : pas trop profond pour voir l'appât
        public float sinkSpeed = 1.5f;
        public float reelSpeed = 8f;
        public float escapeTime = 4f;     // temps pour remonter avant que le poisson s'échappe

        [Header("Remontée")]
        public float liftHeight = 1.2f;   // hauteur au-dessus de l'eau avant de revenir vers la canne

        [Header("Appât")]
        public float baitDrop = 0.1f;     // l'appât pend un peu sous l'hameçon

        [HideInInspector] public M4_FishingRod rod;
        [HideInInspector] public M4_FishAI caughtFish;
        [HideInInspector] public M4_BaitType currentBait;
        [System.NonSerialized] public M4_TrashOption caughtTrash;   // déchet accroché (null si aucun)

        // L'hameçon à l'eau en ce moment (null si aucun) : évite de le chercher dans toute la scène
        public static M4_Hook Current { get; private set; }

        public bool InWater { get; private set; }
        public bool CanBite => InWater && !reeling && caughtFish == null && caughtTrash == null && !baitEaten;
        public bool Reeling => reeling;
        public bool Fighting { get; private set; }   // combat en cours : M4_FishFight déplace le poisson et l'hameçon

        bool reeling;
        bool lifted;                      // remontée : étape 1 (monter) terminée ?
        bool baitEaten;
        float escapeTimer;
        float trashTimer;
        Rigidbody rb;
        Renderer rend;
        int waterLayer;
        GameObject baitObject;

        void OnDestroy() { if (Current == this) Current = null; }

        void Awake()
        {
            Current = this;
            rb = GetComponent<Rigidbody>();
            rend = GetComponent<Renderer>();
            waterLayer = LayerMask.NameToLayer("Water");
        }

        // Instanciation : le modèle 3D de l'appât est créé sur l'hameçon, à la même taille que dans la boîte
        public void SetBait(M4_BaitOption bait)
        {
            if (bait == null) return;
            currentBait = bait.type;
            if (bait.prefab == null) return;

            baitObject = Instantiate(bait.prefab, transform);
            float hookScale = Mathf.Max(transform.lossyScale.x, 0.0001f);
            baitObject.transform.localScale = Vector3.one * (bait.scale / hookScale);
            baitObject.transform.position = transform.position + Vector3.down * baitDrop;

            // L'appât ne doit pas avoir de collider (il gênerait l'hameçon)
            foreach (Collider c in baitObject.GetComponentsInChildren<Collider>())
                Destroy(c);
        }

        // Collision : l'hameçon entre dans l'eau (objet sur le layer "Water")
        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.layer == waterLayer && !InWater)
            {
                InWater = true;
                rb.isKinematic = true;   // on arrête la physique, on le fait couler nous-mêmes
                M4_SoundManager.Play(M4_Sound.Splash);
            }
        }

        void Update()
        {
            if (Fighting) return;

            if (reeling)
            {
                Reel();
                return;
            }

            // Transformation : l'hameçon coule doucement
            if (InWater && transform.position.y > sinkDepth)
                transform.Translate(Vector3.down * sinkSpeed * Time.deltaTime, Space.World);

            if (caughtFish != null)
            {
                // Le poisson se débat (gauche-droite, à l'horizontale)
                caughtFish.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 20f) * 40f, 0f);

                escapeTimer -= Time.deltaTime;
                if (escapeTimer <= 0f) FishEscapes();
            }

            // Pendant l'attente, l'hameçon peut accrocher un déchet
            if (CanBite) TryCatchTrash();

            // Sécurité si l'hameçon tombe hors du monde
            if (transform.position.y < -50f) rod.HookReturned(this);
        }

        void TryCatchTrash()
        {
            M4_TrashCatcher tc = M4_TrashCatcher.Instance;
            if (tc == null) return;

            trashTimer += Time.deltaTime;
            if (trashTimer < tc.trashInterval) return;
            trashTimer = 0f;

            if (Random.value > tc.trashChance) return;
            M4_TrashOption trash = tc.PickRandom();
            if (trash == null) return;

            caughtTrash = trash;

            // Instanciation : le déchet apparaît accroché à l'hameçon, à la place de l'appât
            if (baitObject != null) Destroy(baitObject);
            if (trash.prefab != null)
            {
                GameObject t = Instantiate(trash.prefab, transform);
                float hookScale = Mathf.Max(transform.lossyScale.x, 0.0001f);
                t.transform.localScale = Vector3.one * (trash.scale / hookScale);
                t.transform.position = transform.position + Vector3.down * 0.15f;
                foreach (Collider c in t.GetComponentsInChildren<Collider>())
                    Destroy(c);
            }

            M4_SoundManager.Play(M4_Sound.Bite);
            M4_PecheManager.Instance.ShowMessage("Quelque chose de lourd est accroché... Gâchette pour remonter");
        }

        // Remontée en 2 temps : d'abord à la verticale hors de l'eau, puis vers le bout de la canne par le haut
        void Reel()
        {
            Vector3 tip = rod.rodTip.position;
            float safeY = Mathf.Max(rod.waterLevel + liftHeight, tip.y);

            if (!lifted)
            {
                Vector3 up = new Vector3(transform.position.x, safeY, transform.position.z);
                transform.position = Vector3.MoveTowards(transform.position, up, reelSpeed * Time.deltaTime);
                if (Vector3.Distance(transform.position, up) < 0.05f) lifted = true;
            }
            else
            {
                transform.position = Vector3.MoveTowards(transform.position, tip, reelSpeed * Time.deltaTime);
                if (Vector3.Distance(transform.position, tip) < 0.3f)
                    rod.HookReturned(this);
            }
        }

        public void AttachFish(M4_FishAI fish)
        {
            caughtFish = fish;
            escapeTimer = escapeTime;
            rend.material.color = Color.red;
            M4_SoundManager.Play(M4_Sound.Bite);
            M4_PecheManager.Instance.ShowMessage("Ça mord ! Appuie vite sur la gâchette !");
        }

        void FishEscapes()
        {
            caughtFish.Release(transform.position);   // il repart nager
            caughtFish = null;
            rend.material.color = Color.white;

            // Destruction : le poisson a mangé l'appât, il faut remonter et relancer
            baitEaten = true;
            if (baitObject != null) Destroy(baitObject);

            M4_SoundManager.Play(M4_Sound.Escape);
            M4_PecheManager.Instance.ShowMessage("Le poisson s'est échappé avec l'appât... Gâchette pour remonter");
        }

        // Le joueur a ferré à temps : le poisson ne s'échappe plus tout seul, le combat commence
        public void StartFight()
        {
            Fighting = true;
            rb.isKinematic = true;
            rend.material.color = Color.white;
            if (baitObject != null) Destroy(baitObject);
        }

        public void StartReel()
        {
            reeling = true;
            lifted = false;
            rb.isKinematic = true;
            M4_SoundManager.StartReel();
        }
    }
}