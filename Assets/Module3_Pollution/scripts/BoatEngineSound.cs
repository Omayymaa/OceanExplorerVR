using UnityEngine;

/// <summary>
/// Sons du moteur du bateau (3D, viennent du bateau) :
/// - démarrage : démarreur qui "force" puis le moteur prend ;
/// - moteur allumé : ronronnement en boucle dont la hauteur monte avec la vitesse ;
/// - arrêt : petit bruit descendant puis silence.
/// Par défaut les sons sont GÉNÉRÉS par code (aucun fichier). Pour utiliser de vrais fichiers audio, glisse-les
/// dans startClip / loopClip / stopClip : ils remplacent alors les sons générés.
/// À mettre sur l'objet Bateau (racine). Se branche tout seul sur le levier (BoatStartBar).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BoatEngineSound : MonoBehaviour
{
    [Header("Fichiers audio (facultatif)")]
    public AudioClip startClip;
    public AudioClip loopClip;
    public AudioClip stopClip;

    [Header("Réglages")]
    [Range(0f, 1f)] public float volume = 0.7f;
    [Tooltip("Hauteur du son à l'arrêt (vitesse 0).")]
    public float idlePitch = 0.8f;
    [Tooltip("Hauteur du son à la vitesse maximale.")]
    public float maxPitch = 1.7f;
    [Tooltip("Vitesse (m/s) pour laquelle le son est au maximum.")]
    public float maxSpeed = 7f;

    AudioSource loopSrc, fxSrc;
    Rigidbody rb;
    BoatStartBar bar;
    bool engineOn;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        fxSrc = MakeSource(false);
        loopSrc = MakeSource(true);

        if (startClip == null) startClip = MakeStart();
        if (loopClip == null) loopClip = MakeLoop();
        if (stopClip == null) stopClip = MakeStop();
        loopSrc.clip = loopClip;
    }

    void Start()
    {
        bar = GetComponentInChildren<BoatStartBar>(true);
        if (bar == null) { Debug.LogWarning("[BoatEngineSound] BoatStartBar introuvable : pas de son."); return; }
        bar.onEngineChanged.AddListener(OnEngineChanged);
    }

    void OnDestroy()
    {
        if (bar != null) bar.onEngineChanged.RemoveListener(OnEngineChanged);
    }

    AudioSource MakeSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 1f;       // son 3D : il vient du bateau
        s.minDistance = 3f;
        s.maxDistance = 40f;
        s.volume = volume;
        return s;
    }

    void OnEngineChanged(bool on)
    {
        engineOn = on;
        if (on)
        {
            fxSrc.PlayOneShot(startClip, volume);
            loopSrc.volume = volume * 0.85f;
            loopSrc.pitch = idlePitch;
            loopSrc.PlayDelayed(Mathf.Min(startClip.length * 0.8f, 1.5f));   // le moteur "prend" avant la fin du démarreur
        }
        else
        {
            loopSrc.Stop();
            fxSrc.PlayOneShot(stopClip, volume);
        }
    }

    /// <summary>
    /// Bruit de moteur pendant l'arrivée automatique du bateau (sans passer par le levier).
    /// k = 0..1 : vitesse du bateau (change la hauteur du son). on = false : coupe le son.
    /// </summary>
    public void ArrivalSound(bool on, float k)
    {
        if (!on) { if (!engineOn) loopSrc.Stop(); return; }
        if (engineOn) return;   // le moteur est déjà géré par le levier
        if (!loopSrc.isPlaying) loopSrc.Play();
        loopSrc.pitch = Mathf.Lerp(idlePitch, maxPitch * 0.8f, Mathf.Clamp01(k));
        loopSrc.volume = Mathf.Lerp(volume * 0.85f, volume, Mathf.Clamp01(k));
    }

    void Update()
    {
        if (!engineOn) return;
        float k = Mathf.Clamp01(rb.linearVelocity.magnitude / Mathf.Max(0.1f, maxSpeed));
        loopSrc.pitch = Mathf.Lerp(idlePitch, maxPitch, k);
        loopSrc.volume = Mathf.Lerp(volume * 0.85f, volume, k);
    }

    // ---------------- Sons générés ----------------
    const int Rate = 44100;

    const float GeneratedGain = 2.2f;   // amplifie les sons générés (plafonné pour éviter la saturation)

    static AudioClip Make(string name, float[] data)
    {
        for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i] * GeneratedGain, -0.95f, 0.95f);
        AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    // Boucle de 1 s : fréquences entières => se répète sans "clic" à la jonction.
    static AudioClip MakeLoop()
    {
        float[] d = new float[Rate];
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = Mathf.Sin(2f * Mathf.PI * 40f * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * 80f * t) * 0.30f
                    + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.15f;
            float pulse = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 8f * t);   // petit "tac-tac-tac" du moteur
            d[i] = s * pulse * 0.6f;
        }
        return Make("engine_loop", d);
    }

    // Démarreur : son grave qui monte, pulsé, avec un peu de bruit, puis qui "prend".
    static AudioClip MakeStart()
    {
        int n = (int)(Rate * 1.6f);
        float[] d = new float[n];
        System.Random rnd = new System.Random(7);
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            float f = Mathf.Lerp(14f, 48f, k * k);
            phase += 2f * Mathf.PI * f / Rate;
            float tone = Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2f) * 0.25f;
            float noise = ((float)rnd.NextDouble() * 2f - 1f) * 0.15f * (1f - k);
            float pulse = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(7f, 14f, k) * i / Rate);
            float env = Mathf.Clamp01(k * 12f) * Mathf.Clamp01((1f - k) * 6f);
            d[i] = (tone + noise) * pulse * env * 0.8f;
        }
        return Make("engine_start", d);
    }

    // Arrêt : le son descend et s'éteint.
    static AudioClip MakeStop()
    {
        int n = (int)(Rate * 0.7f);
        float[] d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            float f = Mathf.Lerp(45f, 12f, k);
            phase += 2f * Mathf.PI * f / Rate;
            d[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.2f) * Mathf.Pow(1f - k, 2f) * 0.7f;
        }
        return Make("engine_stop", d);
    }
}
