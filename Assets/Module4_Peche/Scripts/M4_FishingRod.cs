using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Canne à pêche : appât suspendu au bout de la canne, lancer (instanciation + force), fil, remontée
    public class M4_FishingRod : MonoBehaviour
    {
        public Transform rodTip;          // bout de la canne
        public GameObject hookPrefab;     // prefab de l'hameçon (sphère)
        public LineRenderer line;         // le fil
        public Transform bobber;          // le flotteur (rouge et blanc)
        public Transform aim;             // direction du lancer (caméra du pêcheur)
        public float waterLevel = 0f;     // hauteur de la surface de l'eau
        public float castForce = 8f;
        public bool keyboardControls = true; // PC : Espace / E. À décocher dans la scène VR

        [Header("VR : la canne est dans la main droite")]
        public InputActionProperty vrTrigger;    // XRI Right Interaction / Activate (gâchette droite)
        public bool testKeyEnter = true;         // test sans casque : touche Entrée = gâchette

        [Header("Appât suspendu avant le lancer")]
        public float previewDrop = 0.35f; // longueur du fil entre le bout de la canne et l'appât
        public bool clampToDeck = false;  // PC : l'appât se pose sur le pont. À laisser décoché en VR

        [HideInInspector] public bool rodHidden;   // canne cachée (ex. près du carnet) : pas d'appât suspendu, pas de lancer

        public bool HasLine => currentHook != null;

        M4_Hook currentHook;
        GameObject preview;               // appât qui pend au bout de la canne
        int previewIndex = -1;
        string castBaitName = "aucun";    // appât utilisé pour le lancer en cours

        void OnEnable()
        {
            if (vrTrigger.action != null) vrTrigger.action.Enable();
        }

        void Start()
        {
            line.positionCount = 3;
            line.enabled = false;
            bobber.gameObject.SetActive(false);
        }

        void Update()
        {
            var kb = Keyboard.current;

            // 1) On lit toutes les entrées UNE seule fois
            bool keyCast = keyboardControls && kb != null && kb.spaceKey.wasPressedThisFrame;   // Espace = lancer
            bool keyReel = keyboardControls && kb != null && kb.eKey.wasPressedThisFrame;       // E = remonter
            bool testKey = testKeyEnter && kb != null &&
                           (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            bool vrPressed = VrTriggerPressed();

            // Canne cachée (près du carnet) : rien ne pend au bout, on ne lance pas
            if (rodHidden && currentHook == null)
            {
                HidePreview();
                line.enabled = false;
                bobber.gameObject.SetActive(false);
                return;
            }

            // 2) Une seule action par image : impossible de lancer ET remonter en même temps
            if (currentHook == null)
            {
                if ((keyCast || testKey || vrPressed)) Cast();
            }
            else
            {
                if (keyReel || testKey || vrPressed) currentHook.StartReel();
            }

            // Pas de ligne lancée : l'appât choisi pend au bout de la canne
            if (currentHook == null)
            {
                bobber.gameObject.SetActive(false);
                UpdatePreview();
                return;
            }

            // Le fil relie : bout de la canne -> flotteur -> hameçon
            line.enabled = true;
            bobber.gameObject.SetActive(true);

            Vector3 hookPos = currentHook.transform.position;
            Vector3 bobPos = hookPos;
            if (currentHook.InWater && !currentHook.Reeling)
            {
                // Le flotteur reste à la surface, au-dessus de l'hameçon
                bobPos.y = Mathf.Max(waterLevel, hookPos.y + 0.45f);

                // Touche : le flotteur plonge et tremble
                if (currentHook.caughtFish != null)
                    bobPos.y = waterLevel - 0.25f + Mathf.Sin(Time.time * 25f) * 0.05f;
            }
            bobber.position = bobPos;

            line.SetPosition(0, rodTip.position);
            line.SetPosition(1, bobPos);
            line.SetPosition(2, hookPos);
        }

        // Gâchette droite du vrai casque.
        // Les manettes du simulateur sont ignorées : le simulateur appuie aussi sur la gâchette
        // avec Espace et le clic gauche, ce qui lançait puis remontait la ligne en même temps.
        bool VrTriggerPressed()
        {
            InputAction a = vrTrigger.action;
            if (a == null || !a.WasPressedThisFrame()) return false;

            InputControl c = a.activeControl;
            if (c != null && c.device != null && c.device.name.Contains("Simulated")) return false;
            return true;
        }

        // VR : peut aussi être appelée par un événement (UnityEvent)
        // 1er appui = lancer la ligne, 2e appui = remonter
        public void CastOrReel()
        {
            if (currentHook == null) Cast();
            else currentHook.StartReel();
        }

        // Instanciation / destruction : l'appât suspendu change quand le joueur en choisit un autre
        void UpdatePreview()
        {
            M4_BaitSelector sel = M4_BaitSelector.Instance;
            if (sel == null || sel.Current == null || sel.Current.prefab == null)
            {
                HidePreview();
                line.enabled = false;
                return;
            }

            if (preview == null || previewIndex != sel.CurrentIndex)
            {
                HidePreview();
                preview = Instantiate(sel.Current.prefab);
                preview.transform.localScale = Vector3.one * sel.Current.scale;
                foreach (Collider c in preview.GetComponentsInChildren<Collider>())
                    Destroy(c);
                previewIndex = sel.CurrentIndex;
            }

            // Transformations : l'appât se balance et tourne doucement sous le bout de la canne
            float swing = Mathf.Sin(Time.time * 2f) * 0.05f;
            Vector3 p = rodTip.position + Vector3.down * previewDrop + rodTip.right * swing;

            // Raycast vers le bas : si le pont est sous l'appât, l'appât se pose dessus au lieu de le traverser
            if (clampToDeck &&
                Physics.Raycast(rodTip.position, Vector3.down, out RaycastHit hit, previewDrop + 0.1f,
                                ~0, QueryTriggerInteraction.Ignore))
            {
                float minY = hit.point.y + 0.05f;
                if (p.y < minY) p.y = minY;
            }

            preview.transform.position = p;
            preview.transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);

            line.enabled = true;
            line.SetPosition(0, rodTip.position);
            line.SetPosition(1, Vector3.Lerp(rodTip.position, p, 0.5f));
            line.SetPosition(2, p);
        }

        void HidePreview()
        {
            if (preview != null) Destroy(preview);
            preview = null;
            previewIndex = -1;
        }

        void Cast()
        {
            HidePreview();   // l'appât quitte le bout de la canne et part avec l'hameçon
            M4_SoundManager.Play(M4_Sound.Cast);

            GameObject h = Instantiate(hookPrefab, rodTip.position, Quaternion.identity);
            currentHook = h.GetComponent<M4_Hook>();
            currentHook.rod = this;

            // L'appât choisi par le joueur est placé sur l'hameçon
            string baitName = "aucun";
            if (M4_BaitSelector.Instance != null && M4_BaitSelector.Instance.Current != null)
            {
                currentHook.SetBait(M4_BaitSelector.Instance.Current);
                baitName = M4_BaitSelector.Instance.Current.displayName;
            }
            castBaitName = baitName;

            // L'hameçon ne doit pas toucher le bateau
            Collider hookCol = h.GetComponent<Collider>();
            foreach (Collider c in GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(hookCol, c);

            // Lancer dans la direction du regard (horizontale) et un peu vers le haut
            Transform from = aim != null ? aim : transform;
            Vector3 forward = from.forward;
            forward.y = 0f;
            Vector3 dir = (forward.normalized + Vector3.up * 0.6f).normalized;
            h.GetComponent<Rigidbody>().AddForce(dir * castForce, ForceMode.Impulse);

            M4_PecheManager.Instance.ShowMessage("Appât : " + baitName + ". Attends que ça morde...");
        }

        // Appelé par l'hameçon quand il revient au bout de la canne
        public void HookReturned(M4_Hook hook)
        {
            M4_SoundManager.StopReel();

            if (hook.caughtFish != null)
            {
                M4_FishSpecies sp = hook.caughtFish.GetComponent<M4_FishSpecies>();
                string nom = sp != null ? sp.speciesName : "Poisson";

                // Message informatif (pas de score) : espèce + appât utilisé + lien entre les deux
                string lien = "";
                if (sp != null)
                    lien = sp.GetAttraction(hook.currentBait) >= 1f ? " - appât préféré de cette espèce"
                                                                     : " - appât accepté par cette espèce";

                M4_SoundManager.Play(M4_Sound.Catch);

                // Le carnet : la page de cette espèce passe en couleur
                if (M4_FishCatalog.Instance != null) M4_FishCatalog.Instance.Register(nom);

                // Le poisson saute tout seul dans le seau (s'il y en a un), sinon il disparaît
                GameObject fish = hook.caughtFish.gameObject;
                hook.caughtFish = null;
                if (M4_FishBucket.Instance != null)
                {
                    M4_FishBucket.Instance.AddFish(fish, nom);
                    lien += ". Il est dans le seau";
                }
                else Destroy(fish);

                M4_PecheManager.Instance.ShowMessage("Espèce remontée : " + nom + " | Appât : " + castBaitName + lien
                                                     + ". Gâchette : relancer");
            }
            else if (hook.caughtTrash != null && M4_TrashCatcher.Instance != null)
            {
                M4_TrashCatcher.Instance.Collected(hook.caughtTrash);   // message + compteur + son
            }
            else
            {
                M4_PecheManager.Instance.ShowMessage("Ligne remontée sans prise. Gâchette : relancer");
            }

            // Destruction : l'hameçon (et son appât ou son déchet, qui sont ses enfants) disparaît
            Destroy(hook.gameObject);
            currentHook = null;
        }
    }
}
