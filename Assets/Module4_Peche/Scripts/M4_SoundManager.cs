using UnityEngine;

namespace OceanExplorer.Module4
{
    // Les sons du module pêche
    public enum M4_Sound { Cast, Splash, Bite, Catch, Escape, Trash, PickBait }

    // Gestionnaire de sons : ambiance (vagues + mouettes) et effets de la pêche
    public class M4_SoundManager : MonoBehaviour
    {
        public static M4_SoundManager Instance { get; private set; }

        [Header("Sources audio (3 composants Audio Source sur ce GameObject)")]
        public AudioSource ambientSource;   // vagues en boucle
        public AudioSource sfxSource;       // effets courts
        public AudioSource reelSource;      // moulinet en boucle pendant la remontée

        [Header("Ambiance")]
        public AudioClip waves;
        [Range(0f, 1f)] public float wavesVolume = 0.4f;
        public AudioClip seagull;
        public Vector2 seagullDelay = new Vector2(8f, 20f);   // un cri toutes les 8 à 20 s

        [Header("Pêche")]
        public AudioClip cast;
        public AudioClip splash;
        public AudioClip reel;
        public AudioClip bite;
        public AudioClip catchFish;
        public AudioClip escape;
        public AudioClip trash;
        public AudioClip pickBait;

        float nextGull;

        void Awake()
        {
            Instance = this;

            // Si les champs sont vides, on prend les Audio Source de cet objet
            // (et on ajoute celles qui manquent pour qu'il y en ait toujours 3)
            AudioSource[] sources = GetComponents<AudioSource>();
            ambientSource = ambientSource != null ? ambientSource : GetOrAdd(sources, 0);
            sfxSource     = sfxSource     != null ? sfxSource     : GetOrAdd(sources, 1);
            reelSource    = reelSource    != null ? reelSource    : GetOrAdd(sources, 2);
        }

        AudioSource GetOrAdd(AudioSource[] sources, int index)
        {
            AudioSource a = index < sources.Length ? sources[index] : gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;   // son 2D : même volume partout
            return a;
        }

        void Start()
        {
            if (ambientSource != null && waves != null)
            {
                ambientSource.clip = waves;
                ambientSource.loop = true;
                ambientSource.volume = wavesVolume;
                ambientSource.Play();
            }
            nextGull = Time.time + Random.Range(seagullDelay.x, seagullDelay.y);
        }

        void Update()
        {
            // Un cri de mouette de temps en temps
            if (seagull != null && sfxSource != null && Time.time >= nextGull)
            {
                sfxSource.PlayOneShot(seagull, Random.Range(0.4f, 0.8f));
                nextGull = Time.time + Random.Range(seagullDelay.x, seagullDelay.y);
            }
        }

        // Appel depuis n'importe quel script : M4_SoundManager.Play(M4_Sound.Splash);
        public static void Play(M4_Sound sound)
        {
            if (Instance == null || Instance.sfxSource == null) return;
            AudioClip clip = Instance.GetClip(sound);
            if (clip != null) Instance.sfxSource.PlayOneShot(clip);
        }

        public static void StartReel()
        {
            if (Instance == null || Instance.reelSource == null || Instance.reel == null) return;
            Instance.reelSource.clip = Instance.reel;
            Instance.reelSource.loop = true;
            Instance.reelSource.pitch = 1f;
            Instance.reelSource.Play();
        }

        public static void StopReel()
        {
            if (Instance == null || Instance.reelSource == null) return;
            Instance.reelSource.Stop();
            Instance.reelSource.pitch = 1f;
        }

        // Pendant le combat : le son du moulinet suit la vitesse de la manivelle (tours par seconde)
        public static void ReelSpeed(float turnsPerSecond)
        {
            if (Instance == null || Instance.reelSource == null) return;
            if (turnsPerSecond < 0.15f)
            {
                if (Instance.reelSource.isPlaying) StopReel();
                return;
            }
            if (!Instance.reelSource.isPlaying) StartReel();
            Instance.reelSource.pitch = Mathf.Lerp(0.75f, 1.5f, turnsPerSecond / 3f);
        }

        AudioClip GetClip(M4_Sound sound)
        {
            switch (sound)
            {
                case M4_Sound.Cast: return cast;
                case M4_Sound.Splash: return splash;
                case M4_Sound.Bite: return bite;
                case M4_Sound.Catch: return catchFish;
                case M4_Sound.Escape: return escape;
                case M4_Sound.Trash: return trash;
                case M4_Sound.PickBait: return pickBait;
            }
            return null;
        }
    }
}