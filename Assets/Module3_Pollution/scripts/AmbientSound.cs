using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ambiance sonore continue de la plage : mer (boucle), vent leger (boucle), mouettes (sons courts, au hasard).
/// - Se cree tout seul au lancement de la scene (comme AudioGuide) : rien a ajouter dans la Hierarchy.
/// - Les clips se placent dans Assets/Module3_Pollution/Resources/Ambient/ (mp3 ou wav) avec ces noms :
///       ambient_sea   (boucle)      ambient_wind   (boucle)      ambient_gulls   (son court)
///   Un clip absent est simplement ignore (aucune erreur). Sans aucun clip, le script ne fait rien.
/// - Le volume baisse (ducking) pendant que le guide vocal parle, pour que la voix reste claire.
/// </summary>
public class AmbientSound : MonoBehaviour
{
    [Header("Clips (dossier Resources/Ambient)")]
    public string seaClipName = "ambient_sea";
    public string windClipName = "ambient_wind";
    public string gullClipName = "ambient_gulls";
    public string birdClipName = "ambient_birds";   // petits oiseaux (son court, joue au hasard)

    [Header("Volumes")]
    [Range(0f, 1f)] public float seaVolume = 0.35f;
    [Range(0f, 1f)] public float windVolume = 0.18f;
    [Range(0f, 1f)] public float gullVolume = 0.5f;
    [Range(0f, 1f)] public float birdVolume = 0.35f;
    public float fadeInTime = 3f;

    [Header("Baisse pendant le guide vocal")]
    [Range(0f, 1f)] public float duckFactor = 0.35f;
    public float duckSpeed = 3f;

    [Header("Mouettes")]
    public Vector2 gullDelay = new Vector2(14f, 35f);       // secondes entre deux cris
    public Vector2 gullDistance = new Vector2(15f, 40f);    // distance du joueur (m)
    public Vector2 gullHeight = new Vector2(8f, 20f);       // hauteur au-dessus du joueur (m)

    [Header("Petits oiseaux")]
    public Vector2 birdDelay = new Vector2(9f, 24f);        // secondes entre deux chants
    public Vector2 birdDistance = new Vector2(8f, 25f);     // distance du joueur (m)
    public Vector2 birdHeight = new Vector2(2f, 9f);        // hauteur au-dessus du joueur (m)

    AudioSource sea, wind, gullSource, birdSource;
    AudioClip gullClip, birdClip;
    float fade, duck = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!SceneManager.GetActiveScene().path.Contains("Module3_Pollution")) return;
        if (FindFirstObjectByType<AmbientSound>() == null)
            new GameObject("AmbientSound").AddComponent<AmbientSound>();
    }

    void Start()
    {
        AudioClip seaClip = Resources.Load<AudioClip>("Ambient/" + seaClipName);
        AudioClip windClip = Resources.Load<AudioClip>("Ambient/" + windClipName);
        gullClip = Resources.Load<AudioClip>("Ambient/" + gullClipName);
        birdClip = Resources.Load<AudioClip>("Ambient/" + birdClipName);

        if (seaClip == null && windClip == null && gullClip == null && birdClip == null)
        {
            Debug.Log("[AmbientSound] Aucun clip dans Resources/Ambient (ambient_sea, ambient_wind, ambient_gulls, ambient_birds) : ambiance desactivee.");
            enabled = false;
            return;
        }

        if (seaClip != null) sea = MakeLoop("Mer", seaClip);
        if (windClip != null) wind = MakeLoop("Vent", windClip);

        if (gullClip != null)
        {
            GameObject g = new GameObject("Mouette");
            g.transform.SetParent(transform, false);
            gullSource = g.AddComponent<AudioSource>();
            gullSource.playOnAwake = false;
            gullSource.spatialBlend = 1f;          // son 3D : on entend d'ou il vient
            gullSource.rolloffMode = AudioRolloffMode.Linear;
            gullSource.minDistance = 10f;
            gullSource.maxDistance = 70f;
            StartCoroutine(OneShotRoutine(gullSource, gullClip, gullVolume, gullDelay, gullDistance, gullHeight, 0.92f, 1.08f));
        }

        if (birdClip != null)
        {
            GameObject b = new GameObject("Oiseaux");
            b.transform.SetParent(transform, false);
            birdSource = b.AddComponent<AudioSource>();
            birdSource.playOnAwake = false;
            birdSource.spatialBlend = 1f;
            birdSource.rolloffMode = AudioRolloffMode.Linear;
            birdSource.minDistance = 4f;
            birdSource.maxDistance = 35f;
            StartCoroutine(OneShotRoutine(birdSource, birdClip, birdVolume, birdDelay, birdDistance, birdHeight, 0.95f, 1.05f));
        }

        Debug.Log("[AmbientSound] Ambiance lancee (mer=" + (seaClip != null) + ", vent=" + (windClip != null) + ", mouettes=" + (gullClip != null) + ", oiseaux=" + (birdClip != null) + ")");
    }

    AudioSource MakeLoop(string n, AudioClip clip)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        AudioSource s = g.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;                       // ambiance enveloppante, dans la tete du joueur
        s.volume = 0f;
        s.Play();
        return s;
    }

    void Update()
    {
        fade = fadeInTime <= 0f ? 1f : Mathf.MoveTowards(fade, 1f, Time.deltaTime / fadeInTime);

        bool guideSpeaks = AudioGuide.Instance != null && AudioGuide.Instance.IsBusy;
        duck = Mathf.MoveTowards(duck, guideSpeaks ? duckFactor : 1f, duckSpeed * Time.deltaTime);

        if (sea != null) sea.volume = seaVolume * fade * duck;
        if (wind != null) wind.volume = windVolume * fade * duck;
    }

    // Joue un son court a intervalles aleatoires, depuis un point 3D different a chaque fois autour du joueur.
    IEnumerator OneShotRoutine(AudioSource src, AudioClip clip, float vol, Vector2 delay, Vector2 distance, Vector2 height, float pitchMin, float pitchMax)
    {
        yield return new WaitForSeconds(Random.Range(delay.x, delay.y));
        while (true)
        {
            Camera cam = Camera.main;
            if (cam != null && src != null)
            {
                float ang = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float dist = Random.Range(distance.x, distance.y);
                Vector3 p = cam.transform.position + new Vector3(Mathf.Cos(ang) * dist, Random.Range(height.x, height.y), Mathf.Sin(ang) * dist);
                src.transform.position = p;
                src.pitch = Random.Range(pitchMin, pitchMax);
                src.PlayOneShot(clip, vol * duck);
            }
            yield return new WaitForSeconds(Random.Range(delay.x, delay.y));
        }
    }
}
