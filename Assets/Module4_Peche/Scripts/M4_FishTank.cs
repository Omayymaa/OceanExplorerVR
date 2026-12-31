using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer.Module4
{
    // Vivier en bois du bateau : même base que l'ancien seau (compteur par espèce, poissons gardés),
    // mais ici le poisson plonge dans l'eau puis nage lentement en rond. Pas de physique.
    // fishSpot = objet vide au milieu du fond du vivier.
    public class M4_FishTank : M4_FishBucket
    {
        [Header("Nage en rond (en mètres, autour de fishSpot)")]
        public Vector2 path = new Vector2(0.095f, 0.165f);  // demi-largeur et demi-longueur du tour
        public float lapTime = 16f;                         // durée d'un tour (secondes)
        public float bottomHeight = 0.055f;                 // hauteur du premier étage de nage
        public float layerHeight = 0.085f;                  // écart entre les 3 étages
        public float diveTime = 1.2f;                       // durée du plongeon

        [Header("Taille dans le vivier")]
        public float smallest = 0.17f;                      // un poisson de 20 cm
        public float biggest = 0.28f;                       // un poisson de 58 cm (sinon il ne pourrait pas tourner)

        [Header("Bulles")]
        public ParticleSystem bubbles;
        public int bubblesOnDive = 14;

        const int Layers = 3;

        class Swimmer
        {
            public Transform fish;
            public int slot;            // sa place : étage + côté du tour
            public float dive;          // 0 = vient d'être lâché, 1 = il nage
            public Vector3 start;
            public Quaternion startRot;
            public float startScale, endScale;
            public bool splashed;
        }

        // Du plus ancien au plus récent
        readonly List<Swimmer> swimmers = new List<Swimmer>();

        protected override void Place(GameObject fish, string species)
        {
            // Vivier plein : le plus ancien laisse sa place (il reste compté dans le carnet)
            if (swimmers.Count >= maxVisible)
            {
                StartCoroutine(Vanish(swimmers[0].fish));
                swimmers.RemoveAt(0);
            }

            M4_LandedFish landed = fish.GetComponent<M4_LandedFish>();
            M4_FishSpecies info = fish.GetComponent<M4_FishSpecies>();
            float size = Mathf.Lerp(smallest, biggest, Mathf.InverseLerp(0.20f, 0.58f, info.Length));

            // Pas d'ombres : plus léger, et ses couleurs restent claires au fond du bac
            foreach (Renderer r in fish.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            Animator anim = fish.GetComponentInChildren<Animator>();
            if (anim != null) anim.speed = 0.45f;           // il ondule doucement

            swimmers.Add(new Swimmer
            {
                fish = fish.transform,
                slot = FreeSlot(),
                start = fish.transform.localPosition,
                startRot = fish.transform.localRotation,
                startScale = fish.transform.localScale.x,
                endScale = landed.ScaleForLength(size)
            });
        }

        int FreeSlot()
        {
            for (int s = 0; s < maxVisible; s++)
                if (!swimmers.Exists(w => w.slot == s)) return s;
            return 0;
        }

        void Update()
        {
            foreach (Swimmer w in swimmers) Swim(w);
        }

        void Swim(Swimmer w)
        {
            // Sa place : 3 étages, et à chaque étage deux poissons face à face
            int layer = w.slot % Layers;
            float side = w.slot / Layers * Mathf.PI + layer * 1.05f;
            float angle = Time.time * 2f * Mathf.PI / lapTime + side + Mathf.Sin(Time.time * 0.4f + w.slot * 2f) * 0.15f;

            Vector3 p = new Vector3(Mathf.Cos(angle) * path.x,
                                    bottomHeight + layer * layerHeight + Mathf.Sin(Time.time * 0.7f + w.slot) * 0.01f,
                                    Mathf.Sin(angle) * path.y);
            Quaternion q = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle) * path.x, 0f, Mathf.Cos(angle) * path.y));

            if (w.dive < 1f)
            {
                w.dive = Mathf.Min(1f, w.dive + Time.deltaTime / diveTime);
                float k = Mathf.SmoothStep(0f, 1f, w.dive);
                p = Vector3.Lerp(w.start, p, k);
                q = Quaternion.Slerp(w.startRot, q, k);
                w.fish.localScale = Vector3.one * Mathf.Lerp(w.startScale, w.endScale, k);
                if (!w.splashed && w.dive > 0.3f)
                {
                    w.splashed = true;
                    M4_SoundManager.Play(M4_Sound.Splash);
                    if (bubbles != null) bubbles.Emit(bubblesOnDive);
                }
            }
            w.fish.localPosition = p;
            w.fish.localRotation = q;
        }

        IEnumerator Vanish(Transform fish)
        {
            Vector3 scale = fish.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                fish.localScale = scale * (1f - t);
                yield return null;
            }
            Destroy(fish.gameObject);
        }
    }
}
