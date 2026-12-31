using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace OceanExplorer.Module4
{
    // Poisson remonté : il sort de l'eau, arrive dans la main gauche, puis devient un objet attrapable.
    // - posé sur la règle : il est mesuré (M4_MeasuringBoard)
    // - lâché au-dessus du vivier : il est gardé, s'il est mesuré et assez grand ; sinon il revient dans la main
    // - lâché ailleurs sur le bateau : il tombe sur le pont, on peut le reprendre
    // - lâché dans l'eau : il repart en nageant
    // Si on lâche en visant la règle, le vivier ou l'eau (rayon de la main), il va jusque-là tout seul.
    // Composants à avoir sur le prefab : Rigidbody (kinematic), XR Grab Interactable (décoché), Box Collider (décoché).
    public class M4_LandedFish : MonoBehaviour
    {
        // Poisson en cours : dans la main ou sur le pont, pas encore rangé
        public static M4_LandedFish Current { get; private set; }

        public XRGrabInteractable grab;
        public Collider grabCollider;           // boîte utilisée seulement hors de l'eau
        public Collider swimCollider;           // capsule utilisée dans l'eau
        public MeshFilter model;

        [Header("Arrivée dans la main")]
        public float flightTime = 1.0f;
        public float arcHeight = 0.6f;
        public Vector3 handOffset = new Vector3(0f, 0.04f, 0.09f);

        [Header("Rangement")]
        public float bucketRadius = 0.40f;      // distance au vivier pour le garder

        [Header("Aide à la visée quand on lâche")]
        public M4_MeasuringBoard board;         // laisser vide = trouvée automatiquement
        public float aimRadius = 0.30f;         // écart accepté entre le rayon et la règle ou le vivier
        public float aimDistance = 3f;          // distance max de la règle ou du vivier
        public float farHold = 0.35f;           // au-delà, le poisson est tenu « de loin », au bout du rayon

        [Header("Retour à la mer")]
        public float swimAwayTime = 3.5f;       // on le voit s'éloigner pendant ce temps
        public float swimAwayDistance = 7f;

        // Vrai tant que le joueur ne l'a pas encore pris lui-même
        public bool WaitingInHand { get; private set; }
        public bool InHand => WaitingInHand || (grab != null && grab.isSelected);

        // Vrai pendant qu'il vole vers le vivier ou l'eau : la règle ne doit pas l'attraper au passage
        public bool IgnoreBoard { get; private set; }

        public bool Measured { get; private set; }
        public M4_FishSpecies Species { get; private set; }

        // Pour la règle : distance du centre au museau, et demi-épaisseur du poisson couché
        public float NoseOffset
        {
            get
            {
                Bounds b = model.sharedMesh.bounds;
                float nose = (model.transform.localPosition + model.transform.localRotation * new Vector3(b.min.x, 0f, 0f)).z;
                return nose * transform.localScale.x;
            }
        }
        public float HalfThickness => model.sharedMesh.bounds.extents.z * transform.localScale.x;

        public void SetMeasured() { Measured = true; }

        public float ModelLength => model != null ? model.sharedMesh.bounds.size.x * model.transform.localScale.x : 1f;
        public float ScaleForLength(float meters) => meters / Mathf.Max(ModelLength, 0.001f);

        Transform hand;
        Rigidbody rb;
        bool onBoard;
        Animator swimAnim;                      // balancement de nage du modèle
        Quaternion straight;                    // orientation du modèle au repos

        // Le poisson suivant peut redémarrer proprement même si le Domain Reload est désactivé
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            Species = GetComponent<M4_FishSpecies>();
            swimAnim = model.GetComponent<Animator>();
            straight = model.transform.localRotation;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        // Appelé par la canne à la fin du combat
        public void Land(Transform leftHand)
        {
            Current = this;
            hand = leftHand;
            WaitingInHand = true;
            Measured = false;
            onBoard = true;
            Swim(false);
            gameObject.tag = "Untagged";        // le spawner ne le compte plus
            transform.SetParent(null, true);
            if (swimCollider != null) swimCollider.enabled = false;
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
            StartCoroutine(FlyToHand(ScaleForLength(Species.Length), flightTime, arcHeight));
        }

        // Il ne peut pas être gardé (pas mesuré, ou trop petit) : il revient dans la main
        void BackToHand()
        {
            grab.enabled = false;
            rb.isKinematic = true;
            WaitingInHand = true;
            StartCoroutine(FlyToHand(transform.localScale.x, 0.6f, 0.15f));
        }

        IEnumerator FlyToHand(float endScale, float time, float arc)
        {
            Vector3 start = transform.position;
            Quaternion startRot = transform.rotation;
            float startScale = transform.localScale.x;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / time;
                float k = Mathf.SmoothStep(0f, 1f, t);
                HandPose(out Vector3 end, out Quaternion endRot);
                Vector3 p = Vector3.Lerp(start, end, k);
                p.y += Mathf.Sin(k * Mathf.PI) * arc;
                transform.SetPositionAndRotation(p, Quaternion.Slerp(startRot, endRot, k) *
                                                    Quaternion.Euler(0f, Mathf.Sin(t * 30f) * 18f * (1f - k), 0f));
                transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, k);
                yield return null;
            }

            // Il devient attrapable
            if (grabCollider != null)
            {
                grabCollider.enabled = true;
                CharacterController body = FindAnyObjectByType<CharacterController>();
                if (body != null) Physics.IgnoreCollision(grabCollider, body);   // il ne pousse pas le joueur
            }
            if (grab != null) grab.enabled = true;
        }

        // Couché en travers de la main gauche (ou devant les yeux si la manette n'est pas suivie)
        void HandPose(out Vector3 pos, out Quaternion rot)
        {
            Transform t = hand;
            Vector3 offset = handOffset;
            if (t == null || !t.gameObject.activeInHierarchy)
            {
                t = Camera.main != null ? Camera.main.transform : transform;
                offset = new Vector3(-0.15f, -0.2f, 0.5f);
            }
            pos = t.TransformPoint(offset);
            rot = t.rotation * Quaternion.Euler(0f, 90f, 0f);
        }

        void LateUpdate()
        {
            if (!onBoard) return;

            // Il attend dans la main, avec de petits soubresauts
            if (WaitingInHand && grab != null && grab.enabled)
            {
                HandPose(out Vector3 p, out Quaternion r);
                float flap = Mathf.Max(0f, Mathf.Sin(Time.time * 1.7f)) * Mathf.Sin(Time.time * 22f) * 7f;
                transform.SetPositionAndRotation(p, r * Quaternion.Euler(0f, flap, 0f));
                return;
            }

            bool held = grab != null && grab.isSelected;
            if (!held && !WaitingInHand && transform.position.y < -0.15f) BackToSea();
        }

        void OnGrabbed(SelectEnterEventArgs args) { WaitingInHand = false; }

        void OnReleased(SelectExitEventArgs args)
        {
            if (args.isCanceled || !isActiveAndEnabled) return;
            StartCoroutine(AfterRelease(args.interactorObject.transform));
        }

        IEnumerator AfterRelease(Transform from)
        {
            bool aimed = AimedPlace(from, out Vector3 place);
            yield return null;                  // XRI termine d'abord son lâcher
            if (grab.isSelected)                // repris par l'autre main, ou posé sur la règle
            {
                IgnoreBoard = false;
                yield break;
            }

            if (aimed)
            {
                yield return FlyTo(place);
                IgnoreBoard = false;
                if (grab.isSelected) yield break;   // la règle ou la main l'a pris au passage
            }

            M4_FishBucket bucket = M4_FishBucket.Instance;
            if (bucket != null)
            {
                Vector3 d = transform.position - bucket.transform.position;
                float dy = d.y; d.y = 0f;
                if (d.magnitude < bucketRadius && dy > -0.1f && dy < 1.6f)
                {
                    if (Measured && Species.IsLegal)
                    {
                        Leave();
                        bucket.AddFish(gameObject, Species.speciesName);
                        if (M4_FishCatalog.Instance != null) M4_FishCatalog.Instance.Refresh();
                    }
                    else
                    {
                        if (M4_GuideNPC.Instance != null) M4_GuideNPC.Instance.FishRefused(Measured);
                        BackToHand();
                    }
                    yield break;
                }
            }

            rb.isKinematic = false;
            rb.useGravity = true;
        }

        // Où le joueur vise-t-il en lâchant ? La règle ou le vivier (le plus proche du rayon),
        // sinon l'eau. Un poisson pas encore mesuré, lâché de la main, tombe simplement sur le pont :
        // on ne le perd pas par erreur.
        bool AimedPlace(Transform from, out Vector3 place)
        {
            place = Vector3.zero;
            if (from == null) return false;
            Ray ray = new Ray(from.position, from.forward);

            if (board == null) board = FindAnyObjectByType<M4_MeasuringBoard>();

            // Tenu dans la main juste au-dessus de la règle : elle le prend, peu importe où pointe la main
            bool near = Vector3.Distance(from.position, transform.position) < farHold;
            if (near && board != null && board.socket.IsHovering(grab as IXRHoverInteractable)) return false;

            float best = aimRadius;
            bool found = false;
            if (board != null && !board.socket.hasSelection)
            {
                Vector3 p = board.transform.TransformPoint(board.zero + new Vector3(0.30f, 0.10f, 0f));
                float gap = RayGap(ray, p);
                if (gap < best) { best = gap; place = p; found = true; }
            }
            if (M4_FishBucket.Instance != null)
            {
                Vector3 p = M4_FishBucket.Instance.transform.position + Vector3.up * 0.45f;
                float gap = RayGap(ray, p);
                if (gap < best) { place = p; found = true; IgnoreBoard = true; }
            }
            if (found) return true;

            if ((near && !Measured) || ray.direction.y > -0.05f) return false;
            float d = ray.origin.y / -ray.direction.y;      // la mer est à la hauteur 0
            if (d > 10f) return false;
            foreach (RaycastHit hit in Physics.RaycastAll(ray, d, ~0, QueryTriggerInteraction.Ignore))
                if (Boat() != null && hit.collider.transform.IsChildOf(Boat())) return false;   // il vise le bateau
            place = ray.GetPoint(d);
            IgnoreBoard = true;
            return true;
        }

        // Écart entre le rayon et un point (infini s'il est derrière ou trop loin)
        float RayGap(Ray ray, Vector3 point)
        {
            float along = Vector3.Dot(point - ray.origin, ray.direction);
            if (along <= 0f || along > aimDistance) return Mathf.Infinity;
            return Vector3.Distance(ray.GetPoint(along), point);
        }

        // Petit vol en arc jusqu'à l'endroit visé
        IEnumerator FlyTo(Vector3 end)
        {
            rb.isKinematic = true;
            Vector3 start = transform.position;
            float t = 0f;
            while (t < 1f && !grab.isSelected)
            {
                t += Time.deltaTime / 0.5f;
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.position = Vector3.Lerp(start, end, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.25f);
                yield return null;
            }
        }

        // Il est relâché : il plonge et s'éloigne en nageant, puis redevient un poisson comme les autres
        void BackToSea()
        {
            if (M4_GuideNPC.Instance != null) M4_GuideNPC.Instance.FishReleased(Species.IsLegal);
            Leave();
            grab.enabled = false;
            grabCollider.enabled = false;
            rb.isKinematic = true;
            M4_SoundManager.Play(M4_Sound.Splash);
            StartCoroutine(SwimAway());
        }

        IEnumerator SwimAway()
        {
            // Direction : à l'opposé du bateau, un peu vers l'avant pour rester visible
            Transform boat = Boat();
            Vector3 away = boat != null ? transform.position - boat.position : transform.forward;
            away.y = 0f;
            Vector3 side = boat != null ? boat.right * Mathf.Sign(Vector3.Dot(away, boat.right)) : away;
            Vector3 dir = (side + (boat != null ? boat.forward * 0.7f : Vector3.zero)).normalized;

            Vector3 p = transform.position;
            Vector3 start = p;
            Quaternion q0 = transform.rotation;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / swimAwayTime;
                float k = Mathf.Clamp01(t);
                // Il hésite un instant, puis accélère et descend
                Vector3 next = start + dir * (swimAwayDistance * k * k) + Vector3.down * (0.25f * Mathf.Sqrt(k) + 2.2f * k * k);
                Vector3 look = next - p;
                p = next;
                Quaternion q = look.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(look + dir * 0.002f) : transform.rotation;
                transform.SetPositionAndRotation(p, Quaternion.Slerp(q0, q, k * 5f));
                yield return null;
            }

            if (swimCollider != null) swimCollider.enabled = true;
            gameObject.tag = "Fish";
            GetComponent<M4_FishAI>().Release(start);
        }

        static Transform Boat()
        {
            return M4_FishBucket.Instance != null ? M4_FishBucket.Instance.transform.parent : null;
        }

        // Hors de l'eau, le modèle reste droit (sinon il se tord sur la règle) ; dans l'eau, il ondule
        void Swim(bool on)
        {
            if (swimAnim != null) swimAnim.enabled = on;
            if (!on) model.transform.localRotation = straight;
        }

        // Ce n'est plus « le poisson en cours »
        void Leave()
        {
            onBoard = false;
            Swim(true);
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
            if (Current == this) Current = null;
        }
    }
}
