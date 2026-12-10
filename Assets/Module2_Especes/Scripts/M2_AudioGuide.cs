using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module2
{
    // Une étape du guide : un identifiant, un clip audio et un sous-titre
    [System.Serializable]
    public class GuideStep
    {
        public string id;                  // Nom de l'étape (ex : "welcome", "herbier")
        public AudioClip clip;             // Voix du guide (facultative)
        [TextArea] public string subtitle; // Texte du sous-titre (affiché seulement si showSubtitles est coché)
    }

    // Audio guide : joue une voix. Les sous-titres sont désactivés par défaut (audio seul).
    // Manette gauche : bouton X = couper / réactiver le guide, bouton Y = répéter le dernier message.
    // (Touche G et touche H du clavier pour les tests au simulateur.)
    public class M2_AudioGuide : MonoBehaviour
    {
        public static M2_AudioGuide Instance;   // Accès facile depuis les autres scripts

        public GuideStep[] steps;               // Toutes les étapes du guide
        public TMP_Text subtitleText;           // Texte des sous-titres (Canvas)
        [Range(0f, 1f)] public float volume = 1f;
        public bool playWelcomeOnStart = true;  // Joue "welcome" au lancement

        [Header("Sous-titres")]
        [Tooltip("Décoché = audio seul, aucun texte à l'écran.")]
        public bool showSubtitles = false;

        AudioSource source;                     // Lecteur audio du guide

        public bool IsPlaying { get { return source != null && source.isPlaying; } }
        bool guideOn = true;                    // Guide actif ou coupé
        string lastId;                          // Dernière étape jouée (pour la répéter)
        InputAction toggleAction;               // Bouton X (gauche) ou touche G : couper / réactiver
        InputAction replayAction;               // Bouton Y (gauche) ou touche H : répéter
        Coroutine subtitleRoutine;              // Pour effacer le sous-titre
        readonly HashSet<string> playedOnce = new HashSet<string>();   // Étapes déjà jouées via PlayOnce

        void Awake()
        {
            Instance = this;

            // Boutons de la manette gauche (aucun clavier nécessaire en vrai casque)
            toggleAction = new InputAction("GuideToggle", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{LeftHand}/primaryButton");     // Bouton X
            toggleAction.AddBinding("<Keyboard>/g");                               // Secours simulateur

            replayAction = new InputAction("GuideReplay", InputActionType.Button);
            replayAction.AddBinding("<XRController>{LeftHand}/secondaryButton");   // Bouton Y
            replayAction.AddBinding("<Keyboard>/h");                               // Secours simulateur
        }

        void OnEnable() { toggleAction.Enable(); replayAction.Enable(); }
        void OnDisable() { toggleAction.Disable(); replayAction.Disable(); }

        void Start()
        {
            // Lecteur audio 2D (même volume partout)
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.volume = volume;

            // Pas de sous-titres : on vide le texte et on cache l'objet
            if (subtitleText != null)
            {
                subtitleText.text = "";
                if (!showSubtitles) subtitleText.gameObject.SetActive(false);
            }
            if (playWelcomeOnStart) Play("welcome");
        }

        void Update()
        {
            // Bouton X (ou G) : coupe ou réactive le guide
            if (toggleAction.WasPressedThisFrame())
            {
                guideOn = !guideOn;
                if (!guideOn) Stop();
            }

            // Bouton Y (ou H) : répète le dernier message (réactive le guide si besoin)
            if (replayAction.WasPressedThisFrame() && !string.IsNullOrEmpty(lastId))
            {
                guideOn = true;
                Play(lastId);
            }
        }

        // Joue l'étape portant cet identifiant
        public void Play(string id)
        {
            if (!guideOn) return;
            foreach (var s in steps)
            {
                if (s.id != id) continue;

                Stop();   // Arrête la voix précédente
                lastId = id;   // On mémorise l'étape pour pouvoir la répéter
                if (s.clip != null)
                {
                    source.clip = s.clip;
                    source.volume = volume;
                    source.Play();
                }

                // Sous-titre : seulement si activé
                if (showSubtitles && subtitleText != null)
                {
                    subtitleText.text = s.subtitle;
                    // Durée d'affichage = durée de l'audio, sinon estimation selon la longueur du texte
                    float t = s.clip != null ? s.clip.length : 3f + s.subtitle.Length * 0.05f;
                    subtitleRoutine = StartCoroutine(HideAfter(t + 0.5f));
                }
                return;
            }
        }

        // Joue l'étape une seule fois (par exemple le message de la première prise)
        public void PlayOnce(string id)
        {
            if (playedOnce.Contains(id)) return;
            playedOnce.Add(id);
            Play(id);
        }

        // Arrête la voix et efface le sous-titre
        public void Stop()
        {
            if (source != null) source.Stop();
            if (subtitleRoutine != null) StopCoroutine(subtitleRoutine);
            if (subtitleText != null) subtitleText.text = "";
        }

        IEnumerator HideAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (subtitleText != null) subtitleText.text = "";
        }
    }
}