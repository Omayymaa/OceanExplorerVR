#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Étape 2b : rend TEST_Pince prenable (XRGrabInteractable) avec Rigidbody + BoxCollider + point de prise,
/// et ajoute le script PinceRamassage. Ne supprime rien. Annulable avec Ctrl+Z.
/// Menu : Ocean XR > Étape 2 > Rendre la pince prenable (main droite)
/// </summary>
public static class Step2_MakePinceGrabbable
{
    [MenuItem("Ocean XR/Étape 2/Rendre la pince prenable (main droite)")]
    static void Make()
    {
        var go = GameObject.Find("TEST_Pince");
        if (go == null) { Debug.LogError("[Ocean XR] TEST_Pince introuvable (lance d'abord 'Placer Pince et Sac')."); return; }
        if (go.GetComponent<XRGrabInteractable>() != null) { Debug.LogWarning("[Ocean XR] TEST_Pince est déjà prenable : rien n'a été fait."); return; }

        // Collider qui englobe poignée + manche (repère de l'enveloppe : +Z = bout, -Y = poignée)
        var box = Undo.AddComponent<BoxCollider>(go);
        box.center = new Vector3(0f, -0.05f, 0.43f);
        box.size = new Vector3(0.10f, 0.18f, 0.90f);

        var rb = Undo.AddComponent<Rigidbody>(go);
        rb.mass = 0.3f;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Point de prise = poignée pistolet (ANC_Grip), même orientation que l'enveloppe
        var attach = new GameObject("AttachPoint");
        Undo.RegisterCreatedObjectUndo(attach, "Créer AttachPoint");
        attach.transform.SetParent(go.transform, false);
        attach.transform.localPosition = new Vector3(0f, -0.06f, 0.045f);
        attach.transform.localRotation = Quaternion.identity;

        var grab = Undo.AddComponent<XRGrabInteractable>(go);
        grab.attachTransform = attach.transform;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;

        Undo.AddComponent<PinceRamassage>(go);

        Debug.Log("[Ocean XR] TEST_Pince est prenable : BoxCollider + Rigidbody + XRGrabInteractable + PinceRamassage ajoutés.");
    }
}
#endif
