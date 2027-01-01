using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;

// Ocean Explorer VR - Module 2  (version 2)
// À placer sur Point_Herbier, À CÔTÉ du composant Teleportation Anchor (on le garde !).
//
// Principe :
//  - Le Teleportation Anchor pointe vers "Anchor_Stay", un objet vide qui reste toujours
//    sous le plongeur : la téléportation classique ne le fait donc pas bouger (aucun saut).
//  - Dès que la téléportation est déclenchée, ce script fait VOYAGER le plongeur
//    progressivement jusqu'à Destination_Herbier, sur une trajectoire courbe.
//  - Un tracé lumineux montre le chemin quand on vise la plaque.
//  - À l'arrivée, la vue s'oriente comme Destination_Herbier.
public class M2_TravelPoint : MonoBehaviour
{
    [Header("Objets à relier")]
    [Tooltip("Point d'arrivée dans la zone herbier")]
    public Transform destination;

    [Tooltip("Objet vide Anchor_Stay (aussi mis dans 'Teleport Anchor Transform' du Teleportation Anchor)")]
    public Transform stayAnchor;

    [Header("Voyage")]
    [Tooltip("Durée du trajet en secondes")]
    public float duration = 5f;

    [Tooltip("Hauteur de la courbe du trajet (mètres). 0 = ligne droite")]
    public float arcHeight = 2f;

    [Tooltip("Orienter la vue comme Destination_Herbier à l'arrivée")]
    public bool alignToDestination = true;

    [Header("Tracé du trajet")]
    [Tooltip("Laisse vide : un tracé est créé automatiquement")]
    public LineRenderer pathLine;
    public Color pathColor = new Color(0f, 1f, 1f, 0.8f);
    public float pathWidth = 0.15f;
    public int pathPoints = 40;

    [Header("Références (trouvées automatiquement si vides)")]
    public XROrigin xrOrigin;
    public OceanExplorer.Module2.M2_Diver diver;

    private XRBaseInteractable interactable; // le Teleportation Anchor de la plaque
    private Rigidbody diverBody;             // physique du plongeur
    private bool traveling;                  // vrai pendant le voyage

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();

        if (xrOrigin == null) xrOrigin = FindFirstObjectByType<XROrigin>();
        if (diver == null) diver = FindFirstObjectByType<OceanExplorer.Module2.M2_Diver>();
        if (diver != null) diverBody = diver.GetComponent<Rigidbody>();

        if (pathLine == null) pathLine = CreatePathLine();
        pathLine.enabled = false;
    }

    void OnEnable()
    {
        interactable.hoverEntered.AddListener(OnHoverEntered);
        interactable.hoverExited.AddListener(OnHoverExited);
        interactable.selectExited.AddListener(OnSelectExited);
    }

    void OnDisable()
    {
        interactable.hoverEntered.RemoveListener(OnHoverEntered);
        interactable.hoverExited.RemoveListener(OnHoverExited);
        interactable.selectExited.RemoveListener(OnSelectExited);
    }

    // Garde Anchor_Stay sous les pieds du plongeur : la téléportation "classique" ne bouge donc pas
    void LateUpdate()
    {
        if (traveling || stayAnchor == null || xrOrigin == null) return;

        Camera cam = xrOrigin.Camera;
        Vector3 feet = new Vector3(cam.transform.position.x, xrOrigin.transform.position.y, cam.transform.position.z);
        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.001f) fwd = xrOrigin.transform.forward;

        stayAnchor.SetPositionAndRotation(feet, Quaternion.LookRotation(fwd, Vector3.up));
    }

    // On vise la plaque : on affiche le chemin
    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (traveling || destination == null || xrOrigin == null) return;
        Camera cam = xrOrigin.Camera;
        DrawPath(cam.transform.position, CameraEndPoint(cam));
    }

    // On ne vise plus la plaque : on cache le chemin
    private void OnHoverExited(HoverExitEventArgs args)
    {
        if (!traveling) pathLine.enabled = false;
    }

    // La téléportation est déclenchée (relâchement) : le voyage commence
    private void OnSelectExited(SelectExitEventArgs args)
    {
        if (args.isCanceled || traveling) return;
        if (destination == null || xrOrigin == null || diverBody == null) return;
        StartCoroutine(TravelRoutine());
    }

    private IEnumerator TravelRoutine()
    {
        traveling = true;

        Camera cam = xrOrigin.Camera;
        Vector3 start = cam.transform.position;
        Vector3 end = CameraEndPoint(cam);
        Vector3 control = (start + end) * 0.5f + Vector3.up * arcHeight; // sommet de la courbe

        // Angle total à tourner pour finir face à Destination_Herbier
        float totalAngle = 0f;
        if (alignToDestination)
        {
            Vector3 camFwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            Vector3 destFwd = Vector3.ProjectOnPlane(destination.forward, Vector3.up);
            if (camFwd.sqrMagnitude > 0.001f && destFwd.sqrMagnitude > 0.001f)
                totalAngle = Vector3.SignedAngle(camFwd, destFwd, Vector3.up);
        }

        // Attend une image : la téléportation "classique" (sans effet) se termine d'abord
        yield return null;

        // Le script de déplacement du plongeur est mis en pause pendant le voyage
        diver.enabled = false;
        diverBody.linearVelocity = Vector3.zero;
        diverBody.isKinematic = true;

        // Le point de départ réel après la micro-téléportation
        start = cam.transform.position;
        control = (start + end) * 0.5f + Vector3.up * arcHeight;
        DrawPath(start, end);

        float t = 0f;
        float appliedAngle = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.1f, duration);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)); // départ et arrivée en douceur

            // On déplace le plongeur (parent du rig) pour que la caméra suive la courbe
            Vector3 wanted = Bezier(start, control, end, e);
            diver.transform.position += wanted - cam.transform.position;

            // Rotation progressive autour de la caméra
            if (alignToDestination)
            {
                float targetAngle = totalAngle * e;
                xrOrigin.RotateAroundCameraUsingOriginUp(targetAngle - appliedAngle);
                appliedAngle = targetAngle;
            }

            yield return null;
        }

        // Arrivée : on rend la main au plongeur
        diverBody.isKinematic = false;
        diverBody.linearVelocity = Vector3.zero;
        diver.enabled = true;

        pathLine.enabled = false;
        traveling = false;
    }

    // Arrivée de la caméra : au-dessus de Destination_Herbier, à la hauteur des yeux
    private Vector3 CameraEndPoint(Camera cam)
    {
        float eyeHeight = cam.transform.position.y - xrOrigin.transform.position.y;
        return destination.position + Vector3.up * eyeHeight;
    }

    // Courbe de Bézier à 3 points
    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    // Dessine le tracé du trajet
    private void DrawPath(Vector3 start, Vector3 end)
    {
        Vector3 control = (start + end) * 0.5f + Vector3.up * arcHeight;
        pathLine.positionCount = pathPoints;
        for (int i = 0; i < pathPoints; i++)
            pathLine.SetPosition(i, Bezier(start, control, end, i / (float)(pathPoints - 1)));
        pathLine.enabled = true;
    }

    // Crée un tracé lumineux simple
    private LineRenderer CreatePathLine()
    {
        GameObject go = new GameObject("TrajetHerbier");
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.startWidth = pathWidth;
        lr.endWidth = pathWidth * 0.4f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = pathColor;
        lr.endColor = new Color(pathColor.r, pathColor.g, pathColor.b, 0.1f);
        lr.numCapVertices = 4;
        return lr;
    }
}