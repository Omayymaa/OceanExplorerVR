using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Étape 3 (1/2) : arc de visée depuis la manette DROITE.
/// - L'arc apparaît seul quand le joueur est à bord ET que le moteur est démarré (BoatController.Driving).
/// - L'arc détecte les déchets flottants (WasteItem avec inSea = true) et permet de CHOISIR un déchet précis.
/// - Marqueur VERT = déchet valide ; ROUGE = non sélectionnable (eau, déchet de plage, hors zone, trop loin...).
/// - Le bateau ne bouge JAMAIS parce que l'arc touche un déchet : il faut appuyer sur la gâchette droite
///   (BoatAutoApproach.GoTo est appelé seulement à ce moment-là).
/// Le script se crée tout seul au lancement de la scène (rien à ajouter dans la Hierarchy).
/// </summary>
public class BoatTargetArc : MonoBehaviour
{
    [Header("Entrée")]
    public InputActionProperty confirm = new InputActionProperty(
        new InputAction("Confirmer cap", InputActionType.Button, "<XRController>{RightHand}/{Trigger}"));
    [Range(0.1f, 1f)] public float triggerThreshold = 0.5f;

    [Header("Arc")]
    public float arcSpeed = 18f;
    public float arcGravity = 4f;
    public int maxSteps = 90;
    public float stepTime = 0.04f;
    [Tooltip("Rayon de détection autour de l'arc (m) : plus grand = plus facile de viser un petit déchet.")]
    public float hitRadius = 0.45f;

    [Header("Étape 1 : avancer avant de pouvoir viser")]
    [Tooltip("Distance (m) à parcourir avec le joystick depuis le démarrage du moteur avant que l'arc détecte les déchets.")]
    public float minDistanceFromStart = 3f;

    [Header("Validité")]
    public float maxTargetDistance = 45f;
    public float seaLevel = 0.15f;

    LineRenderer line;
    Transform marker;
    Renderer markerRend;
    Transform lockRing;
    Material lineMat, markerMat, lockMat;
    XRBaseInputInteractor rightHand;
    WasteItem hovered;
    bool hoveredValid;
    bool triggerWasDown;
    bool wasDriving;
    bool armed;
    bool hintShown;
    Vector3 startPos;

    // Fin du ramassage en mer : quand il ne reste plus aucun déchet flottant, l'arc est retiré définitivement.
    bool allCollected;
    float nextSeaCheck;
    const float seaCheckInterval = 0.5f;

    static readonly Color green = new Color(0.1f, 1f, 0.3f, 0.9f);
    static readonly Color red = new Color(1f, 0.15f, 0.1f, 0.9f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindAnyObjectByType<BoatController>() == null) return;
        if (FindAnyObjectByType<BoatTargetArc>() != null) return;
        GameObject go = new GameObject("BoatTargetArc (auto)");
        go.AddComponent<BoatTargetArc>();
        go.AddComponent<BoatAutoApproach>();
    }

    void OnEnable() { if (confirm.action != null) confirm.action.Enable(); }
    void OnDisable() { if (confirm.action != null) confirm.action.Disable(); }

    void Start()
    {
        Shader sh = Shader.Find("Sprites/Default");
        lineMat = new Material(sh);
        markerMat = new Material(sh);
        lockMat = new Material(sh);

        GameObject l = new GameObject("Arc");
        l.transform.SetParent(transform, false);
        line = l.AddComponent<LineRenderer>();
        line.material = lineMat;
        line.widthMultiplier = 0.03f;
        line.useWorldSpace = true;
        line.numCapVertices = 4;
        line.enabled = false;

        marker = MakeDisc("Marqueur visée", markerMat, 0.7f, out markerRend);
        Renderer r2;
        lockRing = MakeDisc("Cible confirmée", lockMat, 1.1f, out r2);
        lockMat.color = new Color(1f, 0.85f, 0.1f, 0.8f);
        marker.gameObject.SetActive(false);
        lockRing.gameObject.SetActive(false);
    }

    Transform MakeDisc(string n, Material m, float size, out Renderer rend)
    {
        GameObject d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        d.name = n;
        Destroy(d.GetComponent<Collider>());
        d.transform.SetParent(transform, false);
        d.transform.localScale = new Vector3(size, 0.01f, size);
        rend = d.GetComponent<Renderer>();
        rend.sharedMaterial = m;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return d.transform;
    }

    XRBaseInputInteractor FindRightHand()
    {
        foreach (var i in FindObjectsByType<XRBaseInputInteractor>(FindObjectsSortMode.None))
            if (i.handedness == InteractorHandedness.Right && i.isActiveAndEnabled) return i;
        return null;
    }

    void Update()
    {
        UpdateLockRing();

        // La gâchette est lue à chaque image (même arc caché) : seul un NOUVEL appui compte.
        // Ainsi, une gâchette déjà enfoncée quand la visée s'active ne déclenche jamais l'approche.
        bool downNow = confirm.action != null && confirm.action.ReadValue<float>() >= triggerThreshold;
        bool pressedEdge = downNow && !triggerWasDown;
        triggerWasDown = downNow;

        bool driving = BoatController.Driving;
        if (driving && !wasDriving && BoatController.Instance != null)
        {
            // Moteur démarré : on mémorise le point de départ. Il faudra avancer de 'minDistanceFromStart' m.
            startPos = BoatController.Instance.transform.position;
            armed = false;
            hintShown = false;
        }
        wasDriving = driving;

        if (!driving)
        {
            Hide();
            return;
        }

        // Tous les déchets de la mer sont ramassés : on retire l'arc (et on ne le réaffiche plus).
        if (!allCollected && Time.time >= nextSeaCheck)
        {
            nextSeaCheck = Time.time + seaCheckInterval;
            if (CountFloatingWaste() == 0)
            {
                allCollected = true;
                Debug.Log("[BoatTargetArc] Plus aucun déchet en mer : arc de visée retiré");
                HUDMessage.ShowTimed("Tous les déchets de la mer sont ramassés !", 3f);
            }
        }
        if (allCollected)
        {
            Hide();
            if (lockRing != null) lockRing.gameObject.SetActive(false);
            return;
        }

        if (!armed && BoatController.Instance != null)
        {
            Vector3 d = BoatController.Instance.transform.position - startPos;
            d.y = 0f;
            if (d.magnitude >= minDistanceFromStart)
            {
                armed = true;
                AudioGuide.Play("guide_08_visee");
                Debug.Log("[BoatTargetArc] Visée activée (le bateau a avancé de " + d.magnitude.ToString("F1") + " m)");
                HUDMessage.ShowTimed("Visée activée : vise un déchet flottant", 3f);
            }
        }

        if (!armed)
        {
            Hide();      // avant les 3 m : l'arc n'est pas visible, on pilote librement
            if (!hintShown) { hintShown = true; HUDMessage.Secondary("Avance d'environ " + minDistanceFromStart.ToString("F0") + " m avec le joystick droit pour activer la visée", 3f); }
            return;
        }

        if (rightHand == null) rightHand = FindRightHand();
        if (rightHand == null) { Hide(); return; }

        Aim(rightHand.transform.position, rightHand.transform.forward);

        // Confirmation : seulement sur le front montant de la gâchette, et seulement si le marqueur est vert.
        if (pressedEdge)
        {
            if (!armed)
                HUDMessage.ShowTimed("Avance d'abord d'environ " + minDistanceFromStart.ToString("F0") + " m avec le joystick droit", 2f);
            else if (hovered != null && hoveredValid && BoatAutoApproach.Instance != null)
                BoatAutoApproach.Instance.GoTo(hovered);
            else
                HUDMessage.Secondary("Vise un déchet flottant (marqueur vert) puis appuie sur la gâchette", 2f);
        }
    }

    void Hide()
    {
        if (line != null) line.enabled = false;
        if (marker != null) marker.gameObject.SetActive(false);
        hovered = null;
        hoveredValid = false;
    }

    void UpdateLockRing()
    {
        if (lockRing == null) return;
        WasteItem t = BoatAutoApproach.Instance != null ? BoatAutoApproach.Instance.Target : null;
        if (t == null || !BoatController.Driving) { lockRing.gameObject.SetActive(false); return; }
        lockRing.gameObject.SetActive(true);
        lockRing.position = new Vector3(t.transform.position.x, seaLevel + 0.03f, t.transform.position.z);
    }

    void Aim(Vector3 origin, Vector3 dir)
    {
        Vector3 vel = dir.normalized * arcSpeed;
        Vector3 pos = origin;
        var pts = new System.Collections.Generic.List<Vector3>(maxSteps + 1) { pos };

        WasteItem hit = null;
        Vector3 endPoint = pos;
        bool ended = false;

        for (int i = 0; i < maxSteps && !ended; i++)
        {
            Vector3 nvel = vel + Vector3.down * arcGravity * stepTime;
            Vector3 npos = pos + vel * stepTime + 0.5f * Vector3.down * arcGravity * stepTime * stepTime;
            Vector3 seg = npos - pos;
            float len = seg.magnitude;

            // Déchet touché sur ce segment (le plus proche de l'origine du segment).
            if (len > 0.0001f)
            {
                RaycastHit[] hits = Physics.SphereCastAll(pos, hitRadius, seg / len, len, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                foreach (RaycastHit h in hits)
                {
                    WasteItem w = h.collider.GetComponentInParent<WasteItem>();
                    if (w == null) continue;
                    float d = h.distance;
                    if (d < best) { best = d; hit = w; endPoint = w.transform.position; }
                }
                if (hit != null)
                {
                    pts.Add(pos + (seg / len) * Mathf.Min(best, len));
                    ended = true;
                    break;
                }
            }

            // Surface de l'eau traversée ?
            if (npos.y <= seaLevel && pos.y > seaLevel)
            {
                float k = (pos.y - seaLevel) / Mathf.Max(0.0001f, pos.y - npos.y);
                endPoint = Vector3.Lerp(pos, npos, k);
                pts.Add(endPoint);
                ended = true;
                break;
            }

            pts.Add(npos);
            pos = npos;
            vel = nvel;
            endPoint = pos;
        }

        if (!armed) hit = null;   // avant les 3 m : aucun déchet n'est détecté, l'arc reste rouge
        hovered = hit;
        hoveredValid = hit != null && IsValid(hit);

        Color c = hoveredValid ? green : red;
        line.enabled = true;
        line.positionCount = pts.Count;
        line.SetPositions(pts.ToArray());
        line.startColor = c;
        line.endColor = c;

        marker.gameObject.SetActive(true);
        Vector3 mp = hit != null ? hit.transform.position : endPoint;
        marker.position = new Vector3(mp.x, seaLevel + 0.04f, mp.z);
        markerMat.color = c;
    }

    /// <summary>Nombre de déchets encore en mer (flottants, pas encore ramassés).</summary>
    int CountFloatingWaste()
    {
        int n = 0;
        foreach (WasteItem w in FindObjectsByType<WasteItem>(FindObjectsSortMode.None))
            if (w.inSea && !w.sorted && w.gameObject.activeInHierarchy) n++;
        return n;
    }

    /// <summary>Un déchet est sélectionnable s'il flotte en mer, n'est pas déjà ramassé, et est dans la zone de navigation.</summary>
    bool IsValid(WasteItem w)
    {
        if (w == null || !w.inSea || w.sorted) return false;
        BoatController b = BoatController.Instance;
        if (b == null) return false;
        Vector3 p = w.transform.position;
        if (p.x < b.limitX.x || p.x > b.limitX.y || p.z < b.limitZ.x || p.z > b.limitZ.y) return false;
        Vector3 d = p - b.transform.position;
        d.y = 0f;
        return d.magnitude <= maxTargetDistance;
    }
}
