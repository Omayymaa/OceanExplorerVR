#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Étape 2c (début) : rend TEST_Sac prenable à la main gauche : BoxCollider + Rigidbody + XRGrabInteractable
/// (vient directement dans la main) + script SacCollecte. Ne supprime rien. Annulable avec Ctrl+Z.
/// Menu : Ocean XR > Étape 2 > Rendre le sac prenable (main gauche)
/// </summary>
public static class Step2_MakeSacGrabbable
{
    [MenuItem("Ocean XR/Étape 2/Rendre le sac prenable (main gauche)")]
    static void Make()
    {
        var go = GameObject.Find("TEST_Sac");
        if (go == null) { Debug.LogError("[Ocean XR] TEST_Sac introuvable (lance d'abord 'Placer Pince et Sac')."); return; }
        if (go.GetComponent<XRGrabInteractable>() != null) { Debug.LogWarning("[Ocean XR] TEST_Sac est déjà prenable : rien n'a été fait."); return; }

        // Collider : corps du sac + anses (repère de l'enveloppe, avant échelle : hauteur 0,74 m, largeur 0,40 m)
        var box = Undo.AddComponent<BoxCollider>(go);
        box.center = new Vector3(0f, 0.37f, 0f);
        box.size = new Vector3(0.40f, 0.74f, 0.40f);

        var rb = Undo.AddComponent<Rigidbody>(go);
        rb.mass = 0.5f;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Point de prise = sommet des anses (ANC_Grip) : le sac pend sous la main.
        var attach = new GameObject("AttachPoint");
        Undo.RegisterCreatedObjectUndo(attach, "Créer AttachPoint");
        attach.transform.SetParent(go.transform, false);
        attach.transform.localPosition = new Vector3(0f, 0.74f, 0f);
        attach.transform.localRotation = Quaternion.identity;

        var grab = Undo.AddComponent<XRGrabInteractable>(go);
        grab.attachTransform = attach.transform;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.farAttachMode = InteractableFarAttachMode.Near;   // vient directement dans la main (seulement ce sac)

        Undo.AddComponent<SacCollecte>(go);

        Debug.Log("[Ocean XR] TEST_Sac est prenable (main gauche) : BoxCollider + Rigidbody + XRGrabInteractable + SacCollecte ajoutés.");
    }
}
#endif
