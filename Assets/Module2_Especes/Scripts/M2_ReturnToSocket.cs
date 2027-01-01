using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Ocean Explorer VR - Module 2
// Quand le plongeur relâche la perle, elle retourne doucement
// à sa place dans l'huître, où le socket la verrouille.
[RequireComponent(typeof(XRGrabInteractable))]
[RequireComponent(typeof(Rigidbody))]
public class M2_ReturnToSocket : MonoBehaviour
{
    [Tooltip("Le socket de l'huître (objet Socket_Perle)")]
    public XRSocketInteractor socket;

    [Tooltip("Durée du retour vers l'huître (secondes)")]
    public float returnDuration = 0.6f;

    private XRGrabInteractable grab; // composant de saisie de la perle
    private Rigidbody rb;            // physique de la perle

    void Awake()
    {
        // Récupère les composants sur la perle
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        // Écoute l'événement "la perle est relâchée"
        grab.selectExited.AddListener(OnReleased);
    }

    void OnDisable()
    {
        // Arrête d'écouter quand l'objet est désactivé
        grab.selectExited.RemoveListener(OnReleased);
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        // Si c'est le socket qui la lâche (le plongeur vient de la prendre), on ne fait rien
        if (args.interactorObject is XRSocketInteractor) return;

        // Si la sélection est annulée (ex. fin du Play), on ne fait rien
        if (args.isCanceled) return;

        // Sinon, le plongeur l'a relâchée : on la renvoie dans l'huître
        StopAllCoroutines();
        StartCoroutine(ReturnRoutine());
    }

    private IEnumerator ReturnRoutine()
    {
        // Point d'arrivée : l'Attach Transform du socket (ou le socket lui-même)
        Transform target = socket.attachTransform != null ? socket.attachTransform : socket.transform;

        // Stoppe tout mouvement, puis passe en cinématique pendant le retour
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float t = 0f;

        while (t < 1f)
        {
            // Si la perle est reprise (main ou socket) pendant le retour, on s'arrête
            if (grab.isSelected)
            {
                rb.isKinematic = false;
                yield break;
            }

            // Déplacement fluide vers l'huître
            t += Time.deltaTime / returnDuration;
            transform.SetPositionAndRotation(
                Vector3.Lerp(startPos, target.position, t),
                Quaternion.Slerp(startRot, target.rotation, t));

            yield return null;
        }

        // Arrivée : on rend la physique, le socket la détecte et la verrouille
        rb.isKinematic = false;
    }
}