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

        [Header("Faisceau du scanner")]
        public Color beamColor = new Color(0.3f, 0.9f, 1f);       // Cyan : rien de touché
        public Color targetColor = new Color(0.4f, 1f, 0.5f);     // Vert : animal visé
        public Color tabletColor = Color.white;                   // Blanc : tablette visée
        public float beamWidth = 0.008f;                          // Épaisseur du faisceau (m)

        InputAction toggleAction;           // Bouton de bascule
        LineRenderer beam;                  // Faisceau du scanner
        Transform dot;                      // Point lumineux au bout du faisceau
        Material beamMaterial;              // Matériau unlit partagé
        bool ready;                         // Vrai quand M2_FishGun a démarré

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

            // Bascule d'outil
            if (toggleAction.WasPressedThisFrame())
            {
                mode = (mode == ToolMode.Scanner) ? ToolMode.Harpon : ToolMode.Scanner;
                ApplyMode(true);
            }

            // En mode scanner : faisceau + gâchette (le harpon est désactivé)
            if (mode == ToolMode.Scanner) UpdateScanner();
        }

        // Active le bon outil, cache l'autre
        void ApplyMode(bool showMessage)
        {
            bool scannerOn = mode == ToolMode.Scanner;

            if (scanner != null) scanner.gameObject.SetActive(scannerOn);
            if (fishGun != null)
            {
                fishGun.enabled = !scannerOn;                                    // Le harpon ne tire qu'en mode harpon
                if (fishGun.gun != null) fishGun.gun.gameObject.SetActive(!scannerOn);
            }

            // Rayon blanc du contrôleur : caché en mode scanner (le faisceau du scanner le remplace)
            SetControllerRay(!scannerOn);
            beam.enabled = scannerOn;
            dot.gameObject.SetActive(scannerOn);

            if (showMessage && M2_Tablet.Instance != null)
                M2_Tablet.Instance.ShowMessage(scannerOn ? "<b>Mode : Scanner</b>\n<size=70%>Gâchette : scanner un animal</size>"
                                                         : "<b>Mode : Harpon</b>\n<size=70%>Gâchette : pêcher</size>",
                                               scannerOn ? new Color(0.5f, 0.9f, 1f) : new Color(1f, 0.8f, 0.35f), 1.5f);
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
            var tablet = M2_Tablet.Instance;

            // Premier objet touché (hors plongeur)
            var hits = Physics.RaycastAll(ray, scanRange, ~0, QueryTriggerInteraction.Collide)
                              .Where(h => !h.collider.transform.IsChildOf(transform))
                              .OrderBy(h => h.distance).ToArray();

            bool onTablet = tablet != null && tablet.IsAimedAt(ray);
            Vector3 end = ray.origin + ray.direction * scanRange;
            Color color = beamColor;
            bool onAnimal = false;

            if (onTablet)
            {
                // Le faisceau s'arrête sur le plan de l'écran
                var plane = new Plane(tablet.transform.forward, tablet.transform.position);
                if (plane.Raycast(ray, out float d)) end = ray.GetPoint(d);
                color = tabletColor;
            }
            else if (hits.Length > 0)
            {
                end = hits[0].point;
                onAnimal = hits[0].collider.GetComponentInParent<SpeciesData>() != null;
                if (onAnimal) color = targetColor;
            }

            // Dessine le faisceau du bout du scanner jusqu'au point visé
            Vector3 start = muzzle != null ? muzzle.position : src.position + src.forward * muzzleOffset;
            beam.SetPosition(0, start);
            beam.SetPosition(1, end);
            beam.startColor = color;
            beam.endColor = color;
            beamMaterial.color = color;
            dot.position = end;

            if (!TriggerPressed()) return;

            // Gâchette : clic sur la tablette, ou scan de l'animal visé
            if (onTablet) { tablet.ClickAt(ray); return; }
            ScanTarget(hits.Length > 0 ? hits[0] : (RaycastHit?)null);
        }

        // Affiche la fiche de l'animal touché sur la tablette
        void ScanTarget(RaycastHit? hit)
        {
            var tablet = M2_Tablet.Instance;
            if (tablet == null) return;

            if (hit.HasValue)
            {
                // Poisson avec fiche espèce : fiche complète
                var identity = hit.Value.collider.GetComponentInParent<M2_FishIdentity>();
                if (identity != null) { tablet.ShowFish(identity); return; }

                // Autre animal (crabe, tortue...) : fiche simple
                var data = hit.Value.collider.GetComponentInParent<SpeciesData>();
                if (data != null)
                {
                    string status = data.protege ? "<color=#FF6659>Protégée</color>" : "";
                    tablet.ShowInfo("<b>" + data.nom + "</b>\nTaille : " + data.taille.ToString("0") + " cm\n" + status);
                    tablet.ShowTab(1);
                    return;
                }
            }
            tablet.ShowMessage("<b>Aucune cible</b>\n<size=70%>Visez un animal</size>", new Color(0.75f, 0.85f, 0.95f), 1.5f);
        }
    }
}