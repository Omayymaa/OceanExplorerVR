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
    // À placer sur le même objet que M2_FishGun (Diver).
    public class M2_ToolSwitcher : MonoBehaviour
    {
        [Header("Références")]
        public M2_FishGun fishGun;          // Le harpon (auto-détecté sur le même objet)
        public Transform scanner;           // Le modèle du scanner (objet "Scanner" sous Right Controller)
        [Tooltip("Facultatif : objet vide au bout du canon du scanner. Sinon, on utilise 'Muzzle Offset'.")]
        public Transform muzzle;

        [Header("Réglages")]
        public ToolMode mode = ToolMode.Scanner;   // Outil au démarrage
        public float scanRange = 20f;              // Portée du scanner (mètres)
        public float muzzleOffset = 0.25f;         // Distance du faisceau devant le contrôleur (si pas de Muzzle)

        [Header("Bascule automatique")]
        public float returnDelay = 1.6f;           // Secondes entre la pêche et le retour au scanner
        public float harpoonTimeout = 20f;         // Retour au scanner si rien n'est pêché pendant ce temps
        public float armDelay = 0.3f;              // Délai avant que le harpon puisse tirer (évite le tir au scan)

        [Header("Faisceau du scanner")]
        public Color beamColor = new Color(0.3f, 0.9f, 1f);       // Cyan : rien de touché
        public Color targetColor = new Color(0.4f, 1f, 0.5f);     // Vert : animal visé
        public float beamWidth = 0.008f;                          // Épaisseur du faisceau (m)

        InputAction toggleAction;           // Bouton de bascule manuelle
        LineRenderer beam;                  // Faisceau du scanner
        Transform dot;                      // Point lumineux au bout du faisceau
        Material beamMaterial;              // Matériau unlit partagé
        bool ready;                         // Vrai quand M2_FishGun a démarré

        int lastCaught;                     // Dernier nombre de prises connu
        float returnAt;                     // Moment du retour au scanner après une pêche (0 = aucun)
        float harpoonUntil;                 // Moment du retour au scanner si rien n'est pêché (0 = aucun)

        void Awake()
        {
            // Bouton A/primaire de la main droite, ou touche F (simulateur)
            toggleAction = new InputAction("ToggleTool", InputActionType.Button);
            toggleAction.AddBinding("<XRController>{RightHand}/primaryButton");
            toggleAction.AddBinding("<Keyboard>/f");
            BuildBeam();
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

        // Crée le faisceau et le point lumineux
        void BuildBeam()
        {
            beamMaterial = new Material(Shader.Find("Sprites/Default"));   // Unlit, fonctionne en URP

            var go = new GameObject("ScannerBeam");
            go.transform.SetParent(transform, false);
            beam = go.AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = beamWidth;
            beam.endWidth = beamWidth * 0.5f;
            beam.sharedMaterial = beamMaterial;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.enabled = false;

            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            d.name = "ScannerDot";
            Destroy(d.GetComponent<Collider>());                           // Le point ne doit pas bloquer le rayon
            d.transform.SetParent(transform, false);
            d.transform.localScale = Vector3.one * 0.05f;
            d.GetComponent<Renderer>().sharedMaterial = beamMaterial;
            d.SetActive(false);
            dot = d.transform;
        }

        void Update()
        {
            if (!ready) return;

            // Bascule manuelle (bouton A / touche F)
            if (toggleAction.WasPressedThisFrame())
                SetMode(mode == ToolMode.Scanner ? ToolMode.Harpon : ToolMode.Scanner, true);

            // En mode harpon : détecte la pêche (retour au scanner) ou le délai dépassé
            if (mode == ToolMode.Harpon) UpdateHarpoon();

            // En mode scanner : faisceau + gâchette (le harpon est désactivé)
            if (mode == ToolMode.Scanner) UpdateScanner();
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

            // Rayon blanc du contrôleur : caché en mode scanner (le faisceau du scanner le remplace)
            SetControllerRay(!scannerOn);
            beam.enabled = scannerOn;
            dot.gameObject.SetActive(scannerOn);

            if (showMessage && M2_Tablet.Instance != null)
                M2_Tablet.Instance.ShowMessage(scannerOn ? "<b>Mode : Scanner</b>\n<size=70%>Visez un animal pour voir sa fiche</size>"
                                                         : "<b>Mode : Harpon</b>\n<size=70%>Gâchette : pêcher</size>",
                                               scannerOn ? new Color(0.5f, 0.9f, 1f) : new Color(1f, 0.8f, 0.35f), 1.5f);
        }

        // Active le harpon après un court délai : l'appui de gâchette du scan ne doit pas tirer
        IEnumerator ArmHarpoon()
        {
            yield return new WaitForSeconds(armDelay);
            if (mode == ToolMode.Harpon && fishGun != null) fishGun.enabled = true;
        }

        // Affiche ou cache le rayon blanc d'origine du contrôleur droit
        void SetControllerRay(bool on)
        {
            if (fishGun == null || fishGun.aimSource == null) return;
            foreach (var b in fishGun.aimSource.GetComponentsInChildren<Behaviour>(true))
            {
                if (b.GetType().Name != "XRInteractorLineVisual") continue;
                b.enabled = on;
                var lr = b.GetComponent<LineRenderer>();
                if (lr != null) lr.enabled = on;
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

        // Met à jour le faisceau, puis scanne si la gâchette est pressée
        void UpdateScanner()
        {
            if (fishGun == null || fishGun.aimSource == null) return;
            Transform src = fishGun.aimSource;
            var ray = new Ray(src.position, src.forward);

            // Premier objet touché (hors plongeur)
            var hits = Physics.RaycastAll(ray, scanRange, ~0, QueryTriggerInteraction.Collide)
                              .Where(h => !h.collider.transform.IsChildOf(transform))
                              .OrderBy(h => h.distance).ToArray();

            Vector3 end = ray.origin + ray.direction * scanRange;
            Color color = beamColor;

            if (hits.Length > 0)
            {
                end = hits[0].point;
                if (hits[0].collider.GetComponentInParent<SpeciesData>() != null) color = targetColor;   // Animal visé : vert
            }

            // Dessine le faisceau du bout du scanner jusqu'au point visé
            Vector3 start = muzzle != null ? muzzle.position : src.position + src.forward * muzzleOffset;
            beam.SetPosition(0, start);
            beam.SetPosition(1, end);
            beam.startColor = color;
            beam.endColor = color;
            beamMaterial.color = color;
            dot.position = end;

            // Gâchette : scan de l'animal visé
            if (TriggerPressed()) ScanTarget(hits.Length > 0 ? hits[0] : (RaycastHit?)null);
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