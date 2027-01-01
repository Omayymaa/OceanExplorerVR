using UnityEngine;

namespace OceanExplorer.Module2
{
    // Ambiance sonore sous-marine, entièrement générée par le code (aucun fichier audio) :
    //  - grondement continu de l'eau (boucle)
    //  - bulles aléatoires près de la tête
    //  - respiration du plongeur (inspiration + expiration avec bulles), plus rapide quand on nage
    // À placer sur l'objet "Diver".
    public class M2_Ambience : MonoBehaviour
    {
        [Header("Volumes")]
        [Range(0f, 1f)] public float rumbleVolume = 0.25f;   // Grondement de l'eau
        [Range(0f, 1f)] public float bubbleVolume = 0.35f;   // Bulles
        [Range(0f, 1f)] public float breathVolume = 0.3f;    // Respiration

        [Header("Bulles")]
        public float bubbleMinDelay = 1.5f;      // Délai minimal entre deux bulles (secondes)
        public float bubbleMaxDelay = 5f;        // Délai maximal entre deux bulles (secondes)
        public float bubbleRadius = 0.7f;        // Distance des bulles autour de la tête (mètres)

        [Header("Respiration")]
        public bool breathing = true;            // Activer la respiration
        public float calmPause = 1.8f;           // Pause entre deux respirations au repos (secondes)
        public float effortPause = 0.5f;         // Pause quand on nage vite (secondes)
        public float effortSpeed = 1.5f;         // Vitesse (m/s) qui donne l'effort maximal

        const int SR = 44100;                    // Fréquence d'échantillonnage

        AudioSource rumbleSource, bubbleSource, breathSource;
        AudioClip[] bubbleClips;
        AudioClip breathClip;
        float nextBubble, nextBreath;
        Vector3 lastHead;
        bool hasLast;
        float speed;                             // Vitesse lissée du plongeur (m/s)

        void Start()
        {
            // Grondement : boucle 2D
            rumbleSource = MakeSource("Ambience_Rumble", false);
            rumbleSource.clip = MakeRumble(6f);
            rumbleSource.loop = true;
            rumbleSource.volume = rumbleVolume;
            rumbleSource.Play();

            // Bulles : source 3D déplacée près de la tête à chaque bulle
            bubbleSource = MakeSource("Ambience_Bubbles", true);
            bubbleClips = new[] { MakeBubble(350f), MakeBubble(500f), MakeBubble(720f) };
            nextBubble = Time.time + Random.Range(bubbleMinDelay, bubbleMaxDelay);

            // Respiration : source 2D
            breathSource = MakeSource("Ambience_Breath", false);
            breathClip = MakeBreath();
            nextBreath = Time.time + 1.5f;
        }

        void Update()
        {
            var cam = Camera.main;
            float dt = Time.deltaTime;
            if (cam == null || dt <= 0f) return;

            // Vitesse du plongeur (caméra) pour l'effort
            Vector3 p = cam.transform.position;
            float raw = hasLast ? (p - lastHead).magnitude / dt : 0f;
            lastHead = p; hasLast = true;
            speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-3f * dt));

            rumbleSource.volume = rumbleVolume;

            // Bulle aléatoire près de la tête
            if (Time.time >= nextBubble)
            {
                nextBubble = Time.time + Random.Range(bubbleMinDelay, bubbleMaxDelay);
                Vector3 offset = Random.onUnitSphere * bubbleRadius;
                offset.y = Mathf.Abs(offset.y);   // Les bulles montent : plutôt au-dessus
                bubbleSource.transform.position = p + offset;
                bubbleSource.pitch = Random.Range(0.85f, 1.25f);
                bubbleSource.PlayOneShot(bubbleClips[Random.Range(0, bubbleClips.Length)], bubbleVolume * Random.Range(0.6f, 1f));
            }

            // Respiration : le rythme s'accélère avec l'effort
            if (breathing && Time.time >= nextBreath)
            {
                float effort = Mathf.Clamp01(speed / Mathf.Max(0.1f, effortSpeed));
                breathSource.pitch = Mathf.Lerp(1f, 1.15f, effort);
                breathSource.PlayOneShot(breathClip, breathVolume);
                nextBreath = Time.time + breathClip.length / breathSource.pitch + Mathf.Lerp(calmPause, effortPause, effort);
            }
        }

        // Crée une source audio enfant (3D ou 2D)
        AudioSource MakeSource(string n, bool spatial)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial ? 1f : 0f;
            s.minDistance = 0.3f;
            s.maxDistance = 6f;
            return s;
        }

        // ---------- Génération des sons ----------

        // Grondement sourd de l'eau : bruit filtré avec une lente houle, bouclable sans coupure
        AudioClip MakeRumble(float seconds)
        {
            int n = (int)(seconds * SR);
            var data = new float[n];
            var rnd = new System.Random(7);
            float low = 0f, mid = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                low += 0.02f * (w - low);       // Graves (~140 Hz)
                mid += 0.2f * (w - mid);        // Médiums doux (~1,5 kHz)
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * i / n * 2f);   // Houle lente
                data[i] = (low * 6f + mid * 0.35f) * swell;
            }

            // Boucle sans coupure : on fond la fin dans le début, puis on retire la fin
            int fade = SR / 2;
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                data[i] = data[i] * t + data[n - fade + i] * (1f - t);
            }
            int len = n - fade;

            var trimmed = new float[len];
            System.Array.Copy(data, trimmed, len);
            Normalize(trimmed, 0.6f);

            var clip = AudioClip.Create("Rumble", len, 1, SR, false);
            clip.SetData(trimmed, 0);
            return clip;
        }

        // Une bulle : petit son qui monte en fréquence puis s'éteint vite
        AudioClip MakeBubble(float baseFreq)
        {
            int n = (int)(0.18f * SR);
            var data = new float[n];
            AddBubble(data, 0, baseFreq, 0.8f);
            var clip = AudioClip.Create("Bubble", n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Ajoute une bulle dans un tableau à partir de l'échantillon "start"
        void AddBubble(float[] data, int start, float baseFreq, float amp)
        {
            int len = Mathf.Min((int)(0.16f * SR), data.Length - start);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float freq = baseFreq * (1f + t * 8f);                                  // Le son monte
                phase += 2f * Mathf.PI * freq / SR;
                float env = Mathf.Exp(-t * 28f) * (1f - Mathf.Exp(-t * 500f));          // Attaque rapide, chute vive
                data[start + i] += Mathf.Sin(phase) * env * amp;
            }
        }

        // Un cycle de respiration : inspiration (souffle), courte pause, expiration (souffle + bulles)
        AudioClip MakeBreath()
        {
            float inhale = 1.1f, pause = 0.25f, exhale = 1.9f;
            int n = (int)((inhale + pause + exhale) * SR);
            var data = new float[n];
            var rnd = new System.Random(21);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += 0.35f * (w - lp);
                float hiss = lp;                                    // Souffle un peu étouffé

                float env = 0f;
                if (t < inhale)                                     // Inspiration : monte puis redescend vite
                    env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t / inhale, 0.7f)), 1.5f) * 0.45f;
                else if (t > inhale + pause)                        // Expiration : plus longue et plus douce
                    env = Mathf.Pow(Mathf.Sin(Mathf.PI * (t - inhale - pause) / exhale), 1.3f) * 0.35f;

                data[i] = hiss * env;
            }

            // Bulles pendant l'expiration
            int bubbles = 9;
            for (int b = 0; b < bubbles; b++)
            {
                float bt = inhale + pause + (float)rnd.NextDouble() * (exhale * 0.8f);
                AddBubble(data, (int)(bt * SR), 300f + (float)rnd.NextDouble() * 600f, 0.25f + (float)rnd.NextDouble() * 0.25f);
            }

            Normalize(data, 0.7f);
            var clip = AudioClip.Create("Breath", n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Ramène le plus fort échantillon à "peak" (évite la saturation)
        void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            for (int i = 0; i < data.Length; i++) max = Mathf.Max(max, Mathf.Abs(data[i]));
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }
    }
}