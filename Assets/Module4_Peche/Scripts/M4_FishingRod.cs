using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Canne à pêche : appât suspendu au bout de la canne, lancer (instanciation + force), fil, remontée.
    // Quand un poisson mord, la gâchette le ferre et M4_FishFight prend le relais jusqu'au bateau.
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

        [Header("Combat")]
        public M4_FishFight fight;        // sur Boat
        public M4_Reel reel;              // le moulinet
        public Transform leftHand;        // Left Controller : le poisson remonté arrive dans cette main

        [HideInInspector] public bool rodHidden;   // canne cachée (ex. près du carnet) : pas d'appât suspendu, pas de lancer

        public bool HasLine => currentHook != null;

        // Un poisson mord, mais le joueur n'a pas encore ferré
        public bool Biting => currentHook != null && currentHook.caughtFish != null &&
                              !currentHook.Fighting && !currentHook.Reeling;

        // Vrai si la dernière ligne lancée a cassé (lu par le guide)
        public bool LineJustBroke { get; private set; }

        const int LinePoints = 12;        // assez de points pour que le fil fasse une courbe quand il est détendu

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
            line.positionCount = LinePoints;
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
                if (keyCast || testKey || vrPressed) TryCast();
            }
            else
            {
                if (keyReel || testKey || vrPressed) StrikeOrReel();
            }

            // Remontée automatique (sans poisson) : la manivelle tourne toute seule
            if (reel != null) reel.autoTurns = currentHook != null && currentHook.Reeling ? 2.5f : 0f;
        }

        // Le fil est dessiné après le mouvement de la canne : il reste collé au bout, même quand elle plie
        void LateUpdate()
        {
            if (rodHidden && currentHook == null) return;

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

            float sag = 0f;
            if (currentHook.Fighting)
            {
                // Combat : le flotteur est tiré là où le fil entre dans l'eau
                float h = rodTip.position.y - hookPos.y;
                float k = h > 0.01f ? Mathf.Clamp01((rodTip.position.y - waterLevel) / h) : 1f;
                bobPos = Vector3.Lerp(rodTip.position, hookPos, k);

                // Fil détendu au calme, bien droit quand la tension monte
                float tension = fight != null ? fight.Tension : 1f;
                sag = Mathf.Lerp(0.35f, 0f, Mathf.InverseLerp(0.2f, 0.45f, tension));
            }
            bobber.position = bobPos;
            DrawLine(rodTip.position, bobPos, hookPos, sag);
        }

        // Fil : bout de la canne -> milieu (avec un creux) -> hameçon
        void DrawLine(Vector3 a, Vector3 b, Vector3 c, float sag)
        {
            int last = LinePoints - 1;
            for (int i = 0; i < last; i++)
            {
                float t = i / (last - 1f);
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y -= 4f * t * (1f - t) * sag;
                line.SetPosition(i, p);
            }
            line.SetPosition(last, c);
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
            if (currentHook == null) TryCast();
            else StrikeOrReel();
        }

        void TryCast()
        {
            // On ne lance pas avec un poisson dans la main
            M4_LandedFish f = M4_LandedFish.Current;
            if (f != null && f.InHand)
            {
                M4_PecheManager.Instance.ShowMessage("Pose d'abord ton poisson dans le seau, puis relance.");
                return;
            }
            Cast();
        }

        // Ligne à l'eau : ferrer si un poisson mord, sinon remonter
        void StrikeOrReel()
        {
            if (currentHook.Fighting || currentHook.Reeling) return;

            if (Biting && fight != null)
            {
                currentHook.StartFight();
                fight.Begin(currentHook);
                M4_PecheManager.Instance.ShowMessage("Ferré ! Tourne la main gauche près du moulinet (clavier : maintenir F)."
                                                     + " Arrête quand le poisson tire.");
            }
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
            DrawLine(rodTip.position, p, p, 0f);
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
            LineJustBroke = false;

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

        // Fin du combat : le poisson est au bateau, il sort de l'eau et vient dans la main gauche
        public void FishLanded(M4_Hook hook)
        {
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

                M4_LandedFish landed = hook.caughtFish.GetComponent<M4_LandedFish>();
                hook.caughtFish = null;
                if (landed != null) landed.Land(leftHand, sp != null ? sp.landedLength : 0.3f, nom);

                M4_PecheManager.Instance.ShowMessage("Espèce remontée : " + nom + " | Appât : " + castBaitName + lien
                                                     + ". Attrape-le, puis lâche-le au-dessus du seau");
            }
            RemoveHook(hook);
        }

        // La ligne a cassé : le poisson repart avec l'hameçon
        public void LineBroke(M4_Hook hook)
        {
            LineJustBroke = true;
            if (hook.caughtFish != null)
            {
                hook.caughtFish.Release(hook.transform.position);
                hook.caughtFish = null;
            }
            M4_SoundManager.Play(M4_Sound.Escape);
            M4_PecheManager.Instance.ShowMessage("La ligne a cassé. Quand le poisson tire, arrête de mouliner. Gâchette : relancer");
            RemoveHook(hook);
        }

        // Appelé par l'hameçon quand il revient au bout de la canne (sans poisson)
        public void HookReturned(M4_Hook hook)
        {
            M4_SoundManager.StopReel();

            if (hook.caughtTrash != null && M4_TrashCatcher.Instance != null)
            {
                M4_TrashCatcher.Instance.Collected(hook.caughtTrash);   // message + compteur + son
            }
            else
            {
                M4_PecheManager.Instance.ShowMessage("Ligne remontée sans prise. Gâchette : relancer");
            }

            RemoveHook(hook);
        }

        void RemoveHook(M4_Hook hook)
        {
            // Destruction : l'hameçon (et son appât ou son déchet, qui sont ses enfants) disparaît
            Destroy(hook.gameObject);
            currentHook = null;
        }
    }
}
