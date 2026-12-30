using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanExplorer.Module4
{
    // VR : ancrage (socket) au bout de la canne.
    // On apporte un appât TENU EN MAIN dans la zone (Sphere Collider en trigger) et on le lâche :
    // il devient l'appât de l'hameçon, puis le modèle retourne dans la boîte.
    // Un appât qui n'est pas tenu en main n'est jamais choisi (même si la canne passe tout près de la boîte).
    public class M4_BaitSocket : MonoBehaviour
    {
        public float heldMemory = 0.5f;   // l'appât compte comme « tenu » encore 0,5 s après qu'on l'a lâché

        XRSocketInteractor socket;                                         // optionnel : affiche le fantôme
        readonly List<XRGrabInteractable> allBaits = new List<XRGrabInteractable>();
        readonly Dictionary<XRGrabInteractable, float> lastHeld = new Dictionary<XRGrabInteractable, float>();
        readonly HashSet<XRGrabInteractable> inside = new HashSet<XRGrabInteractable>();     // appâts dans la zone
        readonly HashSet<XRGrabInteractable> heldInside = new HashSet<XRGrabInteractable>(); // ... tenus en main

        void Awake()
        {
            socket = GetComponent<XRSocketInteractor>();
        }

        void Start()
        {
            foreach (M4_BaitPickup p in FindObjectsByType<M4_BaitPickup>(FindObjectsSortMode.None))
            {
                XRGrabInteractable g = p.GetComponent<XRGrabInteractable>();
                if (g != null) allBaits.Add(g);
            }
        }

        void OnEnable()
        {
            if (socket != null) socket.selectEntered.AddListener(OnSocketSelected);
        }

        void OnDisable()
        {
            if (socket != null) socket.selectEntered.RemoveListener(OnSocketSelected);
        }

        static bool HeldByHand(XRGrabInteractable g)
        {
            return g != null && g.isSelected && !(g.firstInteractorSelecting is XRSocketInteractor);
        }

        bool RecentlyHeld(XRGrabInteractable g)
        {
            return g != null && lastHeld.TryGetValue(g, out float t) && Time.time - t <= heldMemory;
        }

        // Collision (trigger) : un appât entre dans la zone du bout de la canne
        void OnTriggerEnter(Collider other)
        {
            XRGrabInteractable g = other.GetComponentInParent<XRGrabInteractable>();
            if (g != null && g.GetComponent<M4_BaitPickup>() != null) inside.Add(g);
        }

        // ... ou en sort
        void OnTriggerExit(Collider other)
        {
            XRGrabInteractable g = other.GetComponentInParent<XRGrabInteractable>();
            if (g == null) return;
            inside.Remove(g);
            heldInside.Remove(g);
        }

        void Update()
        {
            // 1) Quels appâts sont tenus en main en ce moment ?
            bool anyHeld = false;
            foreach (XRGrabInteractable g in allBaits)
            {
                if (HeldByHand(g)) { lastHeld[g] = Time.time; anyHeld = true; }
            }

            // 2) Le socket ne s'active que si on tient un appât : il n'attrape plus ceux de la boîte tout seul
            if (socket != null) socket.socketActive = anyHeld || heldInside.Count > 0;

            // 3) Un appât tenu dans la zone puis lâché = appât choisi
            foreach (XRGrabInteractable g in new List<XRGrabInteractable>(inside))
            {
                if (g == null) { inside.Remove(g); continue; }

                if (HeldByHand(g))
                    heldInside.Add(g);                 // il est encore dans la main
                else if (heldInside.Contains(g))
                {
                    heldInside.Remove(g);              // la main vient de le lâcher ici
                    PlaceBait(g.transform);
                }
            }
        }

        // L'appât emboîté devient l'appât choisi, puis le modèle retourne dans sa case
        void PlaceBait(Transform bait)
        {
            M4_BaitPickup pickup = bait.GetComponent<M4_BaitPickup>();
            if (pickup != null) pickup.Pick();

            M4_BaitHome home = bait.GetComponent<M4_BaitHome>();
            if (home != null) home.ReturnHome();
        }

        // Si le XR Socket Interactor attrape lui-même l'appât : choisi seulement s'il venait de la main
        void OnSocketSelected(SelectEnterEventArgs args)
        {
            if (args.interactableObject.transform.GetComponent<M4_BaitPickup>() == null) return;
            XRGrabInteractable g = args.interactableObject.transform.GetComponent<XRGrabInteractable>();
            StartCoroutine(ReleaseNextFrame(args.interactableObject, RecentlyHeld(g)));
        }

        // On libère le socket à l'image suivante (XRI n'aime pas qu'on le fasse pendant l'événement)
        IEnumerator ReleaseNextFrame(IXRSelectInteractable interactable, bool fromHand)
        {
            yield return null;
            if (interactable == null || interactable.transform == null) yield break;

            if (socket.interactionManager != null && interactable.isSelected &&
                interactable.firstInteractorSelecting is XRSocketInteractor)
                socket.interactionManager.SelectExit((IXRSelectInteractor)socket, interactable);

            if (fromHand) PlaceBait(interactable.transform);
            else
            {
                // pas tenu en main : on le remet simplement dans sa case, sans le choisir
                M4_BaitHome home = interactable.transform.GetComponent<M4_BaitHome>();
                if (home != null) home.ReturnHome();
            }
        }
    }
}