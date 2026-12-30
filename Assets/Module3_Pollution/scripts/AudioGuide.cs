using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Audio guide du Module 3. Gestionnaire unique : joue les clips un par un (file d'attente),
/// chaque clip une seule fois. S'auto-crée dans la scène Module3_Pollution (aucun objet à ajouter).
///
/// Utilisation depuis un autre script :   AudioGuide.Play("guide_05_plage_propre");
/// Avec suite (ex. afficher le cours/quiz après le clip) : AudioGuide.Play("guide_09_skimmer", () => ...);
///
/// Fichiers audio : Assets/Module3_Pollution/Resources/AudioGuide/<id>.mp3  (nom = id du clip).
/// Sans fichier audio, le texte du clip s'affiche à l'écran (HUD) pendant une durée estimée.
/// </summary>
public class AudioGuide : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string id;
        [TextArea(2, 6)] public string text;
        public AudioClip clip;   // optionnel : sinon cherché dans Resources/AudioGuide/<id>
    }

    public static AudioGuide Instance { get; private set; }

    /// <summary>Sous-titres désactivés (choix d'Insaf). Mettre à true pour afficher le texte pendant la voix.</summary>
    public static bool ShowSubtitles = false;

    [SerializeField] private List<Entry> entries = new List<Entry>();
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [SerializeField] private float gapBetweenClips = 0.4f;

    private struct Request { public Entry entry; public Action onDone; }

    private readonly Dictionary<string, Entry> byId = new Dictionary<string, Entry>();
    private readonly HashSet<string> played = new HashSet<string>();
    private readonly Queue<Request> queue = new Queue<Request>();
    private AudioSource source;
    private bool running;

    public bool IsBusy => running || queue.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; ShowSubtitles = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!SceneManager.GetActiveScene().path.Contains("Module3_Pollution")) return;
        if (FindFirstObjectByType<AudioGuide>() == null)
            new GameObject("AudioGuide").AddComponent<AudioGuide>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // voix 2D, dans la tête du joueur
        source.volume = volume;

        if (entries == null || entries.Count == 0) entries = BuildDefaults();
        foreach (var e in entries)
        {
            if (e == null || string.IsNullOrEmpty(e.id)) continue;
            if (e.clip == null) e.clip = Resources.Load<AudioClip>("AudioGuide/" + e.id);
            byId[e.id] = e;
        }
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(2f);   // laisse la scène se charger
        Play("guide_01_intro");
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>
    /// Met un clip en file d'attente. Retourne false si le clip est inconnu ou déjà joué.
    /// onDone est TOUJOURS appelé (même si le clip est ignoré), pour ne pas bloquer une suite (cours/quiz).
    /// </summary>
    public static bool Play(string id, Action onDone = null, bool once = true)
    {
        var g = Instance;
        if (g == null) { onDone?.Invoke(); return false; }
        return g.Enqueue(id, onDone, once);
    }

    private float nextWrongAt;

    /// <summary>
    /// Mauvais bac : joue au hasard un des clips guide_faux_01/02/03 qui existent (fichier présent).
    /// Pas plus d'un toutes les 8 s, et rien si le guide parle déjà. Sans fichier audio : ne fait rien.
    /// </summary>
    public static void PlayWrong()
    {
        var g = Instance;
        if (g != null) g.PlayWrongInternal();
    }

    private void PlayWrongInternal()
    {
        if (Time.time < nextWrongAt || IsBusy) return;
        var ok = new List<string>();
        foreach (var e in entries)
            if (e != null && e.id != null && e.id.StartsWith("guide_faux_") && e.clip != null) ok.Add(e.id);
        if (ok.Count == 0) return;
        nextWrongAt = Time.time + 8f;
        Enqueue(ok[UnityEngine.Random.Range(0, ok.Count)], null, false);
    }

    private bool Enqueue(string id, Action onDone, bool once)
    {
        if (!byId.TryGetValue(id, out var e))
        {
            Debug.LogWarning("[AudioGuide] clip inconnu : " + id);
            onDone?.Invoke();
            return false;
        }
        if (once && played.Contains(id)) { onDone?.Invoke(); return false; }
        played.Add(id);
        queue.Enqueue(new Request { entry = e, onDone = onDone });
        if (!running) StartCoroutine(Run());
        return true;
    }

    private IEnumerator Run()
    {
        running = true;
        while (queue.Count > 0)
        {
            var r = queue.Dequeue();
            var e = r.entry;
            float duration;

            if (e.clip != null)
            {
                source.clip = e.clip;
                source.volume = volume;
                source.Play();
                duration = e.clip.length;
                if (ShowSubtitles && !string.IsNullOrEmpty(e.text)) HUDMessage.ShowTimed(e.text, duration);
            }
            else
            {
                // pas encore de fichier audio : le texte sert de substitut
                duration = Mathf.Clamp((e.text != null ? e.text.Length : 0) / 14f, 3f, 14f);
                if (!string.IsNullOrEmpty(e.text)) HUDMessage.ShowTimed(e.text, duration);
            }

            yield return new WaitForSeconds(duration);
            r.onDone?.Invoke();
            yield return new WaitForSeconds(gapBetweenClips);
        }
        running = false;
    }

    [ContextMenu("Test : jouer guide_01_intro")]
    private void TestIntro() { played.Remove("guide_01_intro"); Enqueue("guide_01_intro", null, false); }

    private static List<Entry> BuildDefaults()
    {
        return new List<Entry>
        {
            E("guide_01_intro", "Bienvenue, explorateur. Cette plage est envahie par des déchets. Ta mission : la nettoyer, puis rejoindre la mer pour ramasser ce qui flotte encore. Commence par saisir les déchets avec la pince et mets-les dans ton sac."),
            E("guide_02_premier_dechet", "Bien joué. Chaque déchet retiré de la plage est un déchet qui ne finira pas à la mer. Continue."),
            E("guide_03_sac_plein", "Ton sac est plein. Va le vider dans les bacs de tri : chaque type de déchet a son propre bac."),
            E("guide_04_tri", "Trier, c'est donner une seconde vie aux matériaux. Un déchet mal trié est souvent perdu pour le recyclage."),
            E("guide_05_plage_propre", "Bravo, la plage est propre ! Mais une grande partie des déchets est déjà dans l'eau. Un bateau arrive pour t'aider à aller les chercher."),
            E("guide_07_a_bord", "Tu es à bord. Démarre le moteur et avance doucement : le bruit et les remous dérangent la vie marine, alors reste prudent."),
            E("guide_08_visee", "Repère un déchet flottant avec ton rayon de visée. Le bateau s'en approchera tout seul. Tu peux reprendre la main à tout moment."),
            E("guide_10_premier_flottant", "Les plastiques flottants se fragmentent sous le soleil et les vagues. Ils deviennent des microplastiques, avalés par les poissons et très difficiles à récupérer."),
            E("guide_12_retour_quai", "Bien amarré. Détache le réservoir et emporte-le vers les bacs de tri."),
            E("guide_12b_prise_reservoir", "Bien. Approche-toi des bacs et penche le réservoir au-dessus du bon bac."),
            E("guide_13_vidage", "Incline le réservoir au-dessus du bon bac. Les déchets repêchés vont maintenant pouvoir être triés et recyclés."),
            E("guide_faux_01", "Ce n'est pas le bon bac. Regarde la couleur et le symbole du bac avant de vider."),
            E("guide_faux_02", "Oups, mauvais bac ! Chaque type de déchet a son propre bac. Essaie-en un autre."),
            E("guide_faux_03", "Attention, ce déchet ne va pas ici. Un mauvais tri empêche le recyclage."),
            E("guide_15_bilan", "Mission accomplie. Voici ton bilan. Chaque geste compte : réduire les plastiques à usage unique est le moyen le plus efficace d'éviter la pollution de nos océans."),
        };
    }

    private static Entry E(string id, string text) { return new Entry { id = id, text = text }; }
}
