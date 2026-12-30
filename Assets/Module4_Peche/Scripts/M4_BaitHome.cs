using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanExplorer.Module4
{
    [RequireComponent(typeof(XRGrabInteractable))]
    public class M4_BaitHome : MonoBehaviour
    {
        [Tooltip("Délai avant que l'appât revienne dans la boîte")]
        public float returnDelay = 0.4f;

        [Tooltip("Distance max au bout de la canne pour que l'appât soit choisi")]
        public float snapDistance = 0.6f;

        [Tooltip("Bout de la canne (laisser vide = trouvé automatiquement)")]
        public Transform rodTipPoint;

        Transform homeParent;
        Vector3 homePos;
        Quaternion homeRot;
        XRGrabInteractable grab;
        Collider col;

        void Awake()
        {
            homeParent = transform.parent;
            homePos = transform.localPosition;
            homeRot = transform.localRotation;
            grab = GetComponent<XRGrabInteractable>();
            col = GetComponent<Collider>();
        }

        void Start()
        {
            if (rodTipPoint == null)
            {
                M4_BaitSocket socket = FindFirstObjectByType<M4_BaitSocket>();
                if (socket != null) rodTipPoint = socket.transform;
            }
        }

        void OnEnable()
        {
            grab.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            grab.selectExited.RemoveListener(OnReleased);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;

            CancelInvoke(nameof(ReturnHome));

            if (IsNearRodTip())
            {
                M4_BaitPickup pickup = GetComponent<M4_BaitPickup>();
                if (pickup != null) pickup.Pick();
                ReturnHome();
                return;
            }

            Invoke(nameof(ReturnHome), returnDelay);
        }

        bool IsNearRodTip()
        {
            if (rodTipPoint == null) return false;
            Vector3 center = col != null ? col.bounds.center : transform.position;
            return Vector3.Distance(center, rodTipPoint.position) <= snapDistance;
        }

        public void ReturnHome()
        {
            if (grab != null && grab.isSelected) return;

            transform.SetParent(homeParent);
            transform.localPosition = homePos;
            transform.localRotation = homeRot;

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}