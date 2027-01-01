using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanExplorer.Module4
{
    // Indice donné par le guide pour une espèce
    [System.Serializable]
    public class M4_GuideHint
    {
        public string speciesName;              // doit être identique au Species Name du poisson
        public bool feminine;                   // coché = « une » (une Dorade), sinon « un »
        [TextArea] public string hint;
        public AudioClip voice;                 // voix de la consigne (10 à 13_mission_...)
    }

    // PNJ guide : il donne des consignes pas à pas, réagit à ce que fait le joueur,
    // le regarde quand il parle (Animator IK) et donne une info quand on clique sur lui.
    // À placer sur le personnage Mixamo (le même objet que son Animator).
    public class M4_GuideNPC : MonoBehaviour
    {
        public static M4_GuideNPC Instance { get; private set; }

        [Header("Bulle de dialogue")]
        public GameObject bubble;               // Canvas World Space au-dessus de la tête
        public TMP_Text bubbleText;
        public Transform playerCamera;          // BoatCamera
        public float charsPerSecond = 40f;      // vitesse d'apparition du texte

        [Header("Voix d'Ali (fichiers MP3 ElevenLabs)")]
        public AudioSource voiceSource;         // AudioSource sur le guide
        public AudioClip vIntro;                // 01_intro
        public AudioClip vBoite;                // 02_boite
        public AudioClip vLancer;               // 03_lancer
        public AudioClip vPatience;             // 04_patience
        public AudioClip vMord;                 // 05_mord
        public AudioClip vEchappe;              // 06_echappe
        public AudioClip vDechet;               // 07_dechet
        public AudioClip vDechetRetire;         // 08_dechet_retire
        public AudioClip vRien;                 // 09_rien
        public AudioClip vMauvais;              // 14_mauvais
        public AudioClip vReussi;               // 15_reussi
        public AudioClip vCombat;               // 24_combat
        public AudioClip vDoucement;            // 25_doucement
        public AudioClip vCasse;                // 26_ligne_cassee
        public AudioClip vDansMain;             // 27_dans_la_main
        public AudioClip vBelleTaille;          // 28_belle_taille
        public AudioClip vTropPetit;            // 29_trop_petit
        public AudioClip vRelachePetit;         // 30_relache_petit
        public AudioClip vRelacheGrand;         // 31_relache_grand
        public AudioClip vMesureDabord;         // 32_mesure_dabord
        public AudioClip[] factVoices;          // 16 à 21_info_..., même ordre que Facts

        [Header("Regard vers le joueur (Animator IK)")]
        public bool lookAtPlayer = true;
        [Range(0f, 1f)] public float lookWeight = 0.8f;
        public float talkDuration = 5f;         // il te regarde pendant ce temps après avoir parlé

        [Header("Clic sur le guide")]
        public float clickReach = 12f;
        // Textes des infos : identiques aux voix 16 à 21 (écrits ici, pas dans l'Inspector)
        readonly string[] facts =
        {
            "Tu savais ? La dorade royale doit son nom à la bande dorée entre ses yeux.",
            "Le loup, qu'on appelle aussi bar, chasse surtout à l'aube et au crépuscule.",
            "Le sar a des dents solides... il casse les coquillages pour les manger.",
            "Le mérou vit caché près des rochers... et peut vivre plus de cinquante ans !",
            "Un fil de pêche abandonné met environ six cents ans à disparaître.",
            "Pêche responsable : on relâche les poissons trop petits... pour qu'ils grandissent."
        };

        [Header("Consigne : indices par espèce")]
        public M4_GuideHint[] hints =
        {
            new M4_GuideHint { speciesName = "Dorade", feminine = true, hint = "elle adore les crustacés qui ont des pinces." },
            new M4_GuideHint { speciesName = "Loup",   hint = "il chasse les petits crustacés qui nagent." },
            new M4_GuideHint { speciesName = "Sar",    hint = "il casse les coquilles avec ses dents." },
            new M4_GuideHint { speciesName = "Mérou",  hint = "il ne mord qu'à un seul appât : celui qui a des tentacules." }
        };

        enum Step { Intro, ChooseBait, Cast, Fishing, Mission, Free }
        Step step = Step.Intro;

        Animator anim;
        Coroutine typing;
        float talkTimer;
        float currentLook;
        float pollTimer;
        int lastPicks;          // nombre d'appâts déjà posés sur la canne
        int factIndex;

        // Suivi de l'hameçon du joueur
        M4_Hook tracked;
        bool hadHook;
        string fishName;        // espèce accrochée (null si aucune)
        bool biteAnnounced;
        bool trashOnHook;
        bool escaped;           // le poisson de ce lancer s'est échappé

        // Suivi du combat et du poisson remonté
        M4_FishingRod rod;
        M4_FishFight fight;
        bool fightAnnounced;
        bool redAnnounced;
        bool handExplained;     // la consigne « dans la main » n'est dite qu'une fois
        string landedName;      // poisson remonté dont Ali n'a pas encore parlé
        float landedTime;

        M4_GuideHint mission;   // espèce demandée par le guide

        [Header("Guidage (objet qui brille)")]
        public Transform book;                  // Carnet
        public float bookAngle = 30f;           // le joueur « regarde » le carnet en dessous de cet angle
        public float bookReadTime = 2f;         // ... pendant ce temps
        public float bookTimeout = 25f;         // sinon on passe à la suite

        // L'objet à faire briller maintenant : lu par M4_GuideHighlight
        public M4_GuideTarget Target { get; private set; }

        XRGrabInteractable[] baits;
        bool changeBait;        // Ali conseille de choisir un appât
        bool bookWaiting;       // une page s'est colorée, Ali n'en a pas encore parlé
        bool bookOpen;          // il en parle : le carnet brille
        string bookMessage;
        AudioClip bookVoice;
        float bookTime, bookSeen;

        void Awake()
        {
            Instance = this;
            // Après une recompilation, l'éditeur Unity remplace les textes « null » par des textes vides :
            // Ali croyait alors qu'un poisson était déjà remonté. On repart donc de zéro.
            fishName = null;
            landedName = null;
            bookMessage = null;
            mission = null;
        }

        void Start()
        {
            anim = GetComponent<Animator>();
            if (playerCamera == null && Camera.main != null) playerCamera = Camera.main.transform;
            if (bubble != null) bubble.SetActive(false);
            rod = FindAnyObjectByType<M4_FishingRod>();
            fight = FindAnyObjectByType<M4_FishFight>();
            baits = System.Array.ConvertAll(FindObjectsByType<M4_BaitPickup>(FindObjectsInactive.Exclude),
                                            b => b.GetComponent<XRGrabInteractable>());
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            yield return new WaitForSeconds(1f);
            Say("Bonjour ! Je suis Ali, pêcheur du port. Je vais te montrer comment choisir le bon appât.", vIntro);
            // On attend la fin de la phrase d'accueil avant la consigne suivante
            yield return new WaitForSeconds(vIntro != null ? Mathf.Max(5f, vIntro.length + 0.5f) : 5f);
            if (step == Step.Intro) GoChooseBait();
        }

        void GoChooseBait()
        {
            // L'appât est déjà sur la canne (posé pendant l'accueil) : inutile de le redemander
            if (lastPicks > 0)
            {
                step = Step.Cast;
                Say("Bon choix ! Appuie sur la gâchette pour lancer ta ligne vers la mer.", vLancer);
                return;
            }
            step = Step.ChooseBait;
            Say("Regarde la boîte à appâts devant toi... attrape un appât et pose-le au bout de ta canne.", vBoite);
        }

        void Update()
        {
            HandleClick();

            // Le regard vers le joueur monte quand le guide parle, puis redescend
            talkTimer -= Time.deltaTime;
            float target = (lookAtPlayer && talkTimer > 0f) ? lookWeight : 0f;
            currentLook = Mathf.MoveTowards(currentLook, target, Time.deltaTime);

            pollTimer += Time.deltaTime;
            if (pollTimer < 0.15f) return;
            pollTimer = 0f;

            // Consigne 1 : choisir un appât (n'importe lequel, il suffit de le poser sur la canne)
            if (M4_BaitSelector.Instance != null && M4_BaitSelector.Instance.Picks != lastPicks)
            {
                lastPicks = M4_BaitSelector.Instance.Picks;
                changeBait = false;
                if (step == Step.ChooseBait)
                {
                    step = Step.Cast;
                    Say("Bon choix ! Appuie sur la gâchette pour lancer ta ligne vers la mer.", vLancer);
                }
            }

            TrackHook();
            FollowBook();

            // Le poisson est rangé (ou reparti) : Ali donne sa consigne, sans couper la phrase en cours
            if (landedName != null && M4_LandedFish.Current == null && talkTimer <= 0f && Time.time - landedTime > 7f
                && !bookWaiting && !bookOpen)
                TalkAboutFish();

            Target = FindTarget();
        }

        // ---------- Guidage : un seul objet à la fois ----------

        M4_GuideTarget FindTarget()
        {
            if (step == Step.Intro) return M4_GuideTarget.Rien;

            // Ligne à l'eau : rien ne brille, sauf la canne quand il faut remonter
            if (tracked != null)
            {
                bool pull = (tracked.caughtFish != null || tracked.caughtTrash != null) &&
                            !tracked.Fighting && !tracked.Reeling;
                return pull ? M4_GuideTarget.Canne : M4_GuideTarget.Rien;
            }

            // Un poisson à bord : la règle, puis le vivier ou la mer
            M4_LandedFish fish = M4_LandedFish.Current;
            if (fish != null)
            {
                if (!fish.Measured) return M4_GuideTarget.Regle;
                return fish.Species.IsLegal ? M4_GuideTarget.Vivier : M4_GuideTarget.Mer;
            }

            if (bookOpen) return M4_GuideTarget.Carnet;
            if (bookWaiting || landedName != null) return M4_GuideTarget.Rien;   // Ali va parler
            if (step == Step.Free) return M4_GuideTarget.Rien;                   // le joueur sait pêcher

            if (HoldingBait()) return M4_GuideTarget.Canne;                      // l'appât se pose au bout
            if (step == Step.ChooseBait || changeBait) return M4_GuideTarget.Boite;
            return M4_GuideTarget.Canne;
        }

        bool HoldingBait()
        {
            foreach (XRGrabInteractable b in baits)
                if (b != null && b.isSelected && !(b.firstInteractorSelecting is XRSocketInteractor)) return true;
            return false;
        }

        // Appelé par le carnet : une page s'est colorée (message vide = pas de phrase)
        public void NewBookPage(string message, AudioClip voice)
        {
            bookWaiting = true;
            if (message == null) return;
            bookMessage = message;
            bookVoice = voice;
        }

        // Le poisson est rangé : Ali montre le carnet, jusqu'à ce que le joueur l'ait regardé
        void FollowBook()
        {
            // Ligne relancée avant qu'Ali en parle : la page se colore sans phrase.
            // La phrase attendra la prochaine espèce, pour ne pas tomber au mauvais moment.
            if (tracked != null)
            {
                if (bookWaiting && M4_LandedFish.Current == null)
                {
                    bookWaiting = false;
                    if (M4_FishCatalog.Instance != null) M4_FishCatalog.Instance.Reveal();
                }
                bookOpen = false;
                return;
            }

            if (bookWaiting && M4_LandedFish.Current == null && talkTimer <= 0f)
            {
                bookWaiting = false;
                bookOpen = true;
                bookTime = Time.time;
                bookSeen = 0f;
                if (M4_FishCatalog.Instance != null) M4_FishCatalog.Instance.Reveal();
                if (bookMessage != null) Say(bookMessage, bookVoice);
                bookMessage = null;
            }
            if (!bookOpen) return;

            Vector3 to = book.position + Vector3.up - playerCamera.position;    // le livre est à 1 m du sol
            if (Vector3.Angle(playerCamera.forward, to) < bookAngle) bookSeen += 0.15f;
            if ((bookSeen >= bookReadTime && talkTimer <= 0f) || Time.time - bookTime > bookTimeout) bookOpen = false;
        }

        // Recherche et suivi de l'hameçon lancé par le joueur
        void TrackHook()
        {
            if (tracked == null)
            {
                // L'hameçon vient d'être détruit : il est revenu au bateau
                if (hadHook)
                {
                    hadHook = false;
                    HookReturned();
                }

                tracked = M4_Hook.Current;
                if (tracked == null) return;

                hadHook = true;
                fishName = null;
                biteAnnounced = false;
                escaped = false;
                fightAnnounced = false;
                redAnnounced = false;
                if (landedName != null) TalkAboutFish();   // relancé sans ranger le poisson
                trashOnHook = false;

                if (step == Step.Intro || step == Step.ChooseBait || step == Step.Cast)
                {
                    step = Step.Fishing;
                    Say("Patience... Chaque espèce a son appât préféré. Observe les poissons qui s'approchent.", vPatience);
                }
                return;
            }

            // La canne vient de récupérer la ligne : l'hameçon disparaît à la fin de cette image.
            // Sans ce test, Ali pouvait dire « Il s'est échappé » après une prise réussie.
            if (rod != null && !rod.HasLine) return;

            if (tracked.caughtFish != null)
            {
                M4_FishSpecies sp = tracked.caughtFish.GetComponent<M4_FishSpecies>();
                fishName = sp != null ? sp.speciesName : "poisson";
                if (!biteAnnounced)
                {
                    biteAnnounced = true;
                    Say("Ça mord ! Appuie vite sur la gâchette pour remonter !", vMord);
                }
                if (tracked.Fighting) FollowFight();
            }
            else if (fishName != null && !tracked.Reeling)
            {
                // Le poisson s'est échappé
                fishName = null;
                biteAnnounced = false;
                escaped = true;
                Say("Il s'est échappé avec l'appât... Remonte, puis relance.", vEchappe);
            }

            if (tracked.caughtTrash != null && !trashOnHook)
            {
                trashOnHook = true;
                Say("Oh... ce n'est pas un poisson. Un déchet s'est accroché. Remonte-le, il ne doit pas rester dans la mer.", vDechet);
            }
        }

        // Pendant le combat : la consigne au début, puis un conseil la première fois que la jauge est rouge
        void FollowFight()
        {
            if (!fightAnnounced)
            {
                fightAnnounced = true;
                // Consigne répétée jusqu'à la première prise, ensuite le joueur sait faire
                if (!handExplained) Say("Il est ferré. Tourne ta main gauche près du moulinet pour ramener la ligne. Quand il tire, laisse-le faire.", vCombat);
            }
            else if (!redAnnounced && fight != null && fight.InRed)
            {
                redAnnounced = true;
                Say("Doucement... il tire. Arrête de mouliner un instant.", vDoucement);
            }
        }

        // ---------- Mesure du poisson (appelé par la règle et par le poisson) ----------

        public void FishMeasured(bool bigEnough)
        {
            if (bigEnough) Say("Belle taille, tu peux le garder dans le vivier.", vBelleTaille);
            else Say("Trop petit, il faut le relâcher pour qu'il grandisse.", vTropPetit);
        }

        // Le joueur veut garder un poisson pas mesuré, ou trop petit
        public void FishRefused(bool measured)
        {
            if (measured) Say("Trop petit, il faut le relâcher pour qu'il grandisse.", vTropPetit);
            else Say("Mesure-le d'abord sur la règle.", vMesureDabord);
        }

        public void FishReleased(bool bigEnough)
        {
            if (bigEnough) Say("Tu l'as relâché. C'est bien aussi : la mer en a besoin.", vRelacheGrand);
            else Say("Voilà, il repart. Il reviendra quand il aura grandi.", vRelachePetit);
        }

        // Réaction au poisson remonté : consigne suivante, ou information sur la mer
        void TalkAboutFish()
        {
            string caught = landedName;
            landedName = null;
            if (step == Step.Mission) CheckMission(caught);
            else if (step == Step.Free) Talk();   // il raconte une info sur la mer, avec sa voix
            else StartMission(caught);
        }

        void HookReturned()
        {
            if (rod != null && rod.LineJustBroke)
            {
                Say("La ligne a cassé, ça arrive. Quand le poisson tire, relâche : ne mouline que lorsqu'il se calme.", vCasse);
            }
            else if (fishName != null && M4_LandedFish.Current != null)
            {
                landedName = fishName;
                landedTime = Time.time;
                if (!handExplained)
                {
                    handExplained = true;
                    Say("Le voilà. Attrape-le, puis pose-le sur la règle pour le mesurer.", vDansMain);
                }
            }
            else if (trashOnHook)
            {
                Say("Un déchet de moins dans la mer. Tu peux relancer.", vDechetRetire);
            }
            else if (!escaped)          // s'il s'est échappé, Ali l'a déjà dit
            {
                Say("Rien cette fois... Si les poissons ignorent ton appât, essaies-en un autre.", vRien);
                changeBait = true;
            }

            fishName = null;
            trashOnHook = false;
        }

        // Consigne 2 : remonter une autre espèce, avec un indice sur son appât
        void StartMission(string caught)
        {
            if (hints == null || hints.Length == 0) { step = Step.Free; return; }

            M4_GuideHint pick = hints[Random.Range(0, hints.Length)];
            for (int i = 0; i < 10 && pick.speciesName == caught; i++)
                pick = hints[Random.Range(0, hints.Length)];

            mission = pick;
            step = Step.Mission;
            changeBait = true;
            Say("Nouvelle consigne : remonte " + Un(mission.speciesName.ToLower()) +
                ". Indice : " + mission.hint, mission.voice);
        }

        void CheckMission(string caught)
        {
            if (mission != null && caught == mission.speciesName)
            {
                step = Step.Free;
                Say("Avec le bon appât ! Tu as compris le principe : chaque poisson a son appât.", vReussi);
            }
            else
            {
                Say("Hmm... ce n'est pas celui que je cherche. Relis mon indice.", vMauvais);
                changeBait = true;
            }
        }

        // Article correct : « une Dorade », « un Loup »
        string Un(string species)
        {
            if (hints != null)
                foreach (M4_GuideHint h in hints)
                    if (h.speciesName.ToLower() == species.ToLower()) return (h.feminine ? "une " : "un ") + species;
            return "un " + species;
        }

        string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        // PC : clic sur le guide (viseur au centre de l'écran) : une info sur la mer
        void HandleClick()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
            if (playerCamera == null || facts == null || facts.Length == 0) return;

            // Au simulateur, le clic gauche sert aussi à attraper : ce n'est pas un clic sur Ali
            if (M4_LandedFish.Current != null) return;
            foreach (XRGrabInteractable b in baits)
                if (b != null && (b.isHovered || b.isSelected)) return;

            // RaycastAll : la canne tenue devant le visage ne bloque plus le clic
            Ray ray = new Ray(playerCamera.position, playerCamera.forward);
            foreach (RaycastHit hit in Physics.RaycastAll(ray, clickReach, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.transform.IsChildOf(transform))
                {
                    Talk();
                    return;
                }
            }
        }

        // VR : appelée par le XR Simple Interactable (rayon de la manette pointé sur Ali + gâchette)
        public void Talk()
        {
            if (facts == null || facts.Length == 0) return;
            if (talkTimer > 0f) return;         // il finit d'abord sa phrase
            AudioClip fv = (factVoices != null && factIndex < factVoices.Length) ? factVoices[factIndex] : null;
            Say(facts[factIndex], fv);
            factIndex = (factIndex + 1) % facts.Length;
        }

        // Affiche un message lettre par lettre dans la bulle et joue la voix correspondante
        // Pour les autres scripts (ex. le carnet) : Ali dit une phrase avec sa voix
        public void SayExternal(string message, AudioClip voice)
        {
            Say(message, voice);
        }

        void Say(string message, AudioClip voice = null)
        {
            talkTimer = talkDuration;

            if (voiceSource != null)
            {
                voiceSource.Stop();                         // coupe la phrase précédente
                if (voice != null)
                {
                    voiceSource.clip = voice;
                    voiceSource.Play();
                    talkTimer = Mathf.Max(talkDuration, voice.length + 1f);   // il te regarde tant qu'il parle
                }
            }

            if (bubble != null) bubble.SetActive(true);
            if (bubbleText == null) return;

            if (typing != null) StopCoroutine(typing);
            typing = StartCoroutine(TypeText(message));
        }

        IEnumerator TypeText(string message)
        {
            bubbleText.text = message;
            bubbleText.maxVisibleCharacters = 0;
            for (int i = 1; i <= message.Length; i++)
            {
                bubbleText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(1f / charsPerSecond);
            }
        }

        // La bulle se tourne toujours vers le joueur
        void LateUpdate()
        {
            if (bubble != null && playerCamera != null)
                bubble.transform.rotation = Quaternion.LookRotation(bubble.transform.position - playerCamera.position);
        }

        // Contrôle de l'Animator par script : la tête du guide se tourne vers le joueur
        void OnAnimatorIK(int layerIndex)
        {
            if (anim == null || playerCamera == null) return;
            anim.SetLookAtWeight(currentLook, 0.2f, 0.8f, 1f, 0.5f);
            anim.SetLookAtPosition(playerCamera.position);
        }
    }
}