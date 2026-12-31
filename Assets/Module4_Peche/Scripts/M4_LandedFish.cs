using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace OceanExplorer.Module4
{
    // Poisson remonté : il sort de l'eau, arrive dans la main gauche, puis devient un objet attrapable.
    // - lâché au-dessus du seau : il est gardé
    // - lâché ailleurs sur le bateau : il tombe sur le pont, on peut le reprendre
    // - tombé à l'eau : il repart en nageant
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
        public float bucketRadius = 0.40f;      // distance au seau pour le garder

        // Vrai tant que le joueur ne l'a pas encore pris lui-même
        public bool WaitingInHand { get; private set; }
        public bool InHand => WaitingInHand || (grab != null && grab.isSelected);

        public float ModelLength => model != null ? model.sharedMesh.bounds.size.x * model.transform.localScale.x : 1f;
        public float ScaleForLength(float meters) => meters / Mathf.Max(ModelLength, 0.001f);

        Transform hand;
        Rigidbody rb;
        string species;
        bool onBoard;

        // Le poisson suivant peut redémarrer proprement même si le Domain Reload est désactivé
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; }

        void Awake() { rb = GetComponent<Rigidbody>(); }

        void OnDestroy() { if (Current == this) Current = null; }

        // Appelé par la canne à la fin du combat
        public void Land(Transform leftHand, float length, string speciesName)
        {
            Current = this;
            hand = leftHand;
            species = speciesName;
            WaitingInHand = true;
            onBoard = true;
            gameObject.tag = "Untagged";        // le spawner ne le compte plus
            transform.SetParent(null, true);
            if (swimCollider != null) swimCollider.enabled = false;
            StartCoroutine(FlyToHand(ScaleForLength(length)));
        }

        IEnumerator FlyToHand(float endScale)
        {
            Vector3 start = transform.position;
            Quaternion startRot = transform.rotation;
            float startScale = transform.localScale.x;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / flightTime;
                float k = Mathf.SmoothStep(0f, 1f, t);
                HandPose(out Vector3 end, out Quaternion endRot);
                Vector3 p = Vector3.Lerp(start, end, k);
                p.y += Mathf.Sin(k * Mathf.PI) * arcHeight;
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
            if (grab != null)
            {
                grab.enabled = true;
                grab.selectEntered.AddListener(OnGrabbed);
                grab.selectExited.AddListener(OnReleased);
            }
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
            StartCoroutine(AfterRelease());
        }

        IEnumerator AfterRelease()
        {
            yield return null;                  // XRI termine d'abord son lâcher
            if (grab.isSelected) yield break;   // repris tout de suite par l'autre main

            M4_FishBucket bucket = M4_FishBucket.Instance;
            if (bucket != null)
            {
                Vector3 d = transform.position - bucket.transform.position;
                float dy = d.y; d.y = 0f;
                if (d.magnitude < bucketRadius && dy > -0.1f && dy < 1.6f)
                {
                    Leave();
                    bucket.AddFish(gameObject, species);
                    yield break;
                }
            }

            rb.isKinematic = false;
            rb.useGravity = true;
        }

        // Il retombe à l'eau : il retrouve sa taille et repart
        void BackToSea()
        {
            Leave();
            grab.enabled = false;
            grabCollider.enabled = false;
            rb.isKinematic = true;
            if (swimCollider != null) swimCollider.enabled = true;
            gameObject.tag = "Fish";
            M4_SoundManager.Play(M4_Sound.Splash);
            GetComponent<M4_FishAI>().Release(transform.position);
        }

        // Ce n'est plus « le poisson en cours »
        void Leave()
        {
            onBoard = false;
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
            if (Current == this) Current = null;
        }
    }
}
