using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using OceanExplorer.Common;

namespace OceanExplorer.Module2
{
    // Les deux outils de la main droite
    public enum ToolMode { Scanner, Harpon }

    // Bascule entre le scanner (fiche d'un animal sur la tablette) et le harpon (pêche).
    // Scan d'un animal pêchable (poisson OU crabe) -> harpon automatique. Après la pêche -> scanner.
    // Pendant un quiz : scanner et harpon sont cachés et bloqués (les gâchettes servent à répondre).
    // Aucun rayon ni point de visée n'est affiché (seul le rond de la manette reste).
    // À placer sur le même objet que M2_FishGun (Diver).
    public class M2_ToolSwitcher : MonoBehaviour
    {
        [Header("Références")]
        public M2_FishGun fishGun;          // Le harpon (auto-détecté sur le même objet)
        public Transform scanner;           // Le modèle du scanner (objet "Scanner" sous Right Controller)

        [Header("Réglages")]
        public ToolMode mode = ToolMode.Scanner;   // Outil au démarrage
        public float scanRange = 20f;              // Portée du scanner (mètres)

        [Header("Bascule automatique")]
        public float returnDelay = 1.6f;           // Secondes entre la pêche et le retour au scanner
        public float harpoonTimeout = 20f;         // Retour au scanner si rien n'est pêché pendant ce temps
        public float armDelay = 0.3f;              // Délai avant que le harpon puisse tirer (évite le tir au scan)

        InputAction toggleAction;           // Bouton de bascule manuelle
        bool ready;                         // Vrai quand M2_FishGun a démarré
        bool quizShown;                     // Vrai quand le scanner est caché à cause du quiz
        float rayCleanTimer;                // Chrono pour re-masquer les rayons XRI
        Transform leftController;           // Left Controller (pour masquer son rayon)

        int lastCaught;                     // Dernier nombre de prises connu
        float returnAt;                     // Moment du retour au scanner après une pêche (0 = aucun)
        float harpoonUntil;                 // Moment du retour au scanner si rien n'est pêché (0 = aucun)

        void Awake()
        {
            // Bouton A/primaire de la main droite, ou touche F (simulateur)
            toggleAction = new InputAction("ToggleTool", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{RightHand}/primaryButton");
            toggleAction.AddBinding("<Keyboard>/f");
        }

        void OnEnable() { toggleAction.Enable(); }
        void OnDisable() { toggleAction.Disable(); }

        void Start()
        {
            if (fishGun == null) fishGun = GetComponent<M2_FishGun>();
            StartCoroutine(InitNextFrame());
        }

        // On attend une image : M2_FishGun doit exécuter son Start() avant d'être désactivé
        IEnumerator InitNextFrame()
        {
            yield return null;
            ready = true;
            if (M2_Tablet.Instance != null) lastCaught = M2_Tablet.Instance.Caught;
            ApplyMode(false);
        }

        void Update()
        {
            if (!ready) return;

            // Les rayons XRI restent cachés (re-vérifié toutes les secondes)
            rayCleanTimer += Time.deltaTime;
            if (rayCleanTimer > 1f) { rayCleanTimer = 0f; HideXriRays(); }

            bool quiz = M2_Quiz.Active;   // Un quiz est affiché : les gâchettes servent à répondre

            // Début ou fin de quiz : on cache le scanner, ou on le remet
            if (quiz != quizShown)
            {
                quizShown = quiz;
                HideXriRays();                         // Pendant le quiz les rayons s'affichent, sinon ils sont cachés
                if (quiz) HideToolsForQuiz();
                else ApplyMode(false);                 // Fin du quiz : scanner de nouveau visible
            }

            // Bascule manuelle (bouton A / touche F), impossible pendant un quiz
            if (toggleAction.WasPressedThisFrame() && !quiz)
                SetMode(mode == ToolMode.Scanner ? ToolMode.Harpon : ToolMode.Scanner, true);

            // Mode harpon : détecte la pêche (retour au scanner) ou le délai dépassé
            if (!quiz && mode == ToolMode.Harpon) UpdateHarpoon();

            // Mode scanner : la gâchette scanne l'animal visé (rien pendant le quiz)
            if (!quiz && mode == ToolMode.Scanner && TriggerPressed()) ScanFromController();
        }

        // Pendant le quiz : mode scanner, mais scanner et harpon cachés
        void HideToolsForQuiz()
        {
            if (mode == ToolMode.Harpon) { mode = ToolMode.Scanner; ApplyMode(false); }   // Désarme le harpon

            if (scanner != null) scanner.gameObject.SetActive(false);   // Le scanner est caché
            if (fishGun != null)
            {
                fishGun.enabled = false;
                if (fishGun.gun != null) fishGun.gun.gameObject.SetActive(false);
            }
        }

        // Retour automatique au scanner après une pêche (ou si rien n'est pêché à temps)
        void UpdateHarpoon()
        {
            var tablet = M2_Tablet.Instance;

            // Une prise vient d'être comptée : on programme le retour au scanner
            if (tablet != null && tablet.Caught > lastCaught && returnAt == 0f)
                returnAt = Time.time + returnDelay;
            if (tablet != null) lastCaught = tablet.Caught;

            bool caughtDone = returnAt > 0f && Time.time >= returnAt;
            bool timeout = harpoonUntil > 0f && Time.time >= harpoonUntil;
            if (caughtDone || timeout) SetMode(ToolMode.Scanner, true);
        }

        // Change d'outil
        void SetMode(ToolMode newMode, bool showMessage)
        {
            if (mode == newMode) return;
            mode = newMode;
            ApplyMode(showMessage);
        }

        // Active le bon outil, cache l'autre
        void ApplyMode(bool showMessage)
        {
            bool scannerOn = mode == ToolMode.Scanner;

            // Réinitialise les chronos de la bascule automatique
            returnAt = 0f;
            harpoonUntil = scannerOn ? 0f : Time.time + harpoonTimeout;
            if (M2_Tablet.Instance != null) lastCaught = M2_Tablet.Instance.Caught;

            if (scanner != null) scanner.gameObject.SetActive(scannerOn);
            if (fishGun != null)
            {
                if (scannerOn) fishGun.enabled = false;              // Le harpon ne tire qu'en mode harpon
                else StartCoroutine(ArmHarpoon());                   // Armé après un court délai
                if (fishGun.gun != null) fishGun.gun.gameObject.SetActive(!scannerOn);
            }

            HideXriRays();   // Aucun rayon, quel que soit l'outil

            if (showMessage && M2_Tablet.Instance != null)
                M2_Tablet.Instance.ShowMessage(scannerOn ? "<b>Mode : Scanner</b>\n<size=70%>Visez un animal pour voir sa fiche</size>"
                                                         : "<b>Mode : Harpon</b>\n<size=70%>Gâchette : pêcher</size>",
                                               scannerOn ? new Color(0.5f, 0.9f, 1f) : new Color(1f, 0.8f, 0.35f), 1.5f);
        }

        // Active le harpon après un court délai : l'appui de gâchette du scan ne doit pas tirer
        IEnumerator ArmHarpoon()
        {
            yield return new WaitForSeconds(armDelay);
            if (mode == ToolMode.Harpon && fishGun != null && !M2_Quiz.Active) fishGun.enabled = true;
        }

        // Cache tous les rayons (lignes) des DEUX contrôleurs, sauf la traînée de tir du harpon
        void HideXriRays()
        {
            if (leftController == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == "Left Controller") { leftController = t; break; }

            HideRaysUnder(fishGun != null ? fishGun.aimSource : null);   // Right Controller
            HideRaysUnder(leftController);                                // Left Controller
        }

        void HideRaysUnder(Transform root)
        {
            if (root == null) return;
            bool showRays = M2_Quiz.Active;   // Les rayons des manettes sont visibles seulement pendant le quiz

            // Composants XRI qui dessinent les rayons (XRI 3 : XRInteractorLineVisual et CurveVisualController)
            foreach (var b in root.GetComponentsInChildren<Behaviour>(true))
            {
                string n = b.GetType().Name;
                if (n == "XRInteractorLineVisual" || n == "CurveVisualController") b.enabled = showRays;
            }

            // Toutes les lignes sous le contrôleur (sauf la traînée du harpon)
            foreach (var lr in root.GetComponentsInChildren<LineRenderer>(true))
            {
                if (fishGun != null && lr == fishGun.tracer) continue;
                if (fishGun != null && fishGun.gun != null && lr.transform.IsChildOf(fishGun.gun)) continue;
                lr.enabled = showRays;
            }
        }

        // Gâchette droite (ou clic gauche en secours dans le simulateur)
        bool TriggerPressed()
        {
            bool trigger = fishGun != null && fishGun.triggerAction != null && fishGun.triggerAction.action != null
                           && fishGun.triggerAction.action.WasPressedThisFrame();
            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            return trigger || click;
        }

        // Lance le scan de l'animal visé par le contrôleur droit
        void ScanFromController()
        {
            if (fishGun == null || fishGun.aimSource == null) return;
            Transform src = fishGun.aimSource;
            var ray = new Ray(src.position, src.forward);

            // Premier objet touché (hors plongeur)
            var hits = Physics.RaycastAll(ray, scanRange, ~0, QueryTriggerInteraction.Collide)
                              .Where(h => !h.collider.transform.IsChildOf(transform))
                              .OrderBy(h => h.distance).ToArray();

            ScanTarget(hits.Length > 0 ? hits[0] : (RaycastHit?)null);
        }

        // Affiche la fiche de l'animal touché ; s'il est pêchable (poisson ou crabe), passe au harpon
        void ScanTarget(RaycastHit? hit)
        {
            var tablet = M2_Tablet.Instance;
            if (tablet == null) return;

            if (hit.HasValue)
            {
                var data = hit.Value.collider.GetComponentInParent<SpeciesData>();
                if (data != null)
                {
                    // Poisson : fiche complète ; crabe, tortue : fiche simple
                    var identity = data.GetComponentInParent<M2_FishIdentity>();
                    if (identity != null) tablet.ShowFish(identity);
                    else tablet.ShowAnimal(data);

                    // Pêchable (même règle que le harpon) : le scanner devient le harpon
                    if (M2_Tablet.IsCatchableAnimal(data)) SetMode(ToolMode.Harpon, true);
                    return;
                }
            }
            tablet.ShowMessage("<b>Aucune cible</b>\n<size=70%>Visez un animal</size>", new Color(0.75f, 0.85f, 0.95f), 1.5f);
        }
    }
}