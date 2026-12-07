#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Étape 1 - Décision 2 : crée HUD_Canvas (World Space + LazyFollow) et y déplace "Message".
/// Ne supprime rien. Tout est annulable avec Ctrl+Z.
/// Menu : Ocean XR > Étape 1 > Créer HUD_Canvas (Message)
/// </summary>
public static class Step1_CreateHUDCanvas
{
    [MenuItem("Ocean XR/Étape 1/Créer HUD_Canvas (Message)")]
    static void Create()
    {
        if (GameObject.Find("HUD_Canvas") != null)
        {
            Debug.LogWarning("[Ocean XR] HUD_Canvas existe déjà : rien n'a été fait.");
            return;
        }

        var hud = Object.FindAnyObjectByType<HUDMessage>(FindObjectsInactive.Include);
        if (hud == null)
        {
            Debug.LogError("[Ocean XR] Aucun HUDMessage trouvé dans la scène.");
            return;
        }

        // 1) Le canvas en World Space : 800 x 300 pixels x échelle 0.001 = 0.8 m x 0.3 m
        var go = new GameObject("HUD_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(go, "Créer HUD_Canvas");

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(800f, 300f);
        rt.localScale = Vector3.one * 0.001f;
        rt.position = Camera.main != null ? Camera.main.transform.position + Camera.main.transform.forward * 1.5f : new Vector3(0f, 1.6f, 1.5f);

        // 2) Suit doucement la tête, 1.5 m devant, un peu plus bas que les yeux
        var lf = go.AddComponent<LazyFollow>();
        lf.targetOffset = new Vector3(0f, -0.25f, 1.5f);
        lf.positionFollowMode = LazyFollow.PositionFollowMode.Follow;
        lf.rotationFollowMode = LazyFollow.RotationFollowMode.LookAtWithWorldUp;
        lf.movementSpeed = 4f;

        // 3) On DÉPLACE le Message (avec ses scripts) dans le nouveau canvas
        var msg = hud.GetComponent<RectTransform>();
        Undo.SetTransformParent(msg, go.transform, "Déplacer Message dans HUD_Canvas");
        msg.anchorMin = msg.anchorMax = new Vector2(0.5f, 0.5f);
        msg.pivot = new Vector2(0.5f, 0.5f);
        msg.anchoredPosition = Vector2.zero;
        msg.sizeDelta = new Vector2(780f, 280f);
        msg.localScale = Vector3.one;
        msg.localRotation = Quaternion.identity;
        msg.localPosition = new Vector3(msg.localPosition.x, msg.localPosition.y, 0f);

        Selection.activeGameObject = go;
        Debug.Log("[Ocean XR] HUD_Canvas créé. Message y a été déplacé. L'ancien Canvas n'est PAS supprimé.");
    }

    [MenuItem("Ocean XR/Étape 1/Déplacer Compteur dans HUD_Canvas")]
    static void MoveCompteur()
    {
        var hud = GameObject.Find("HUD_Canvas");
        if (hud == null) { Debug.LogError("[Ocean XR] HUD_Canvas introuvable : crée-le d'abord."); return; }

        // Compteur est dans l'ancien Canvas ; on le cherche même s'il est inactif.
        RectTransform cpt = null;
        foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include))
            if (rt.name == "Compteur") { cpt = rt; break; }
        if (cpt == null) { Debug.LogError("[Ocean XR] Compteur introuvable."); return; }
        if (cpt.parent == hud.transform) { Debug.LogWarning("[Ocean XR] Compteur est déjà dans HUD_Canvas."); return; }

        Undo.SetTransformParent(cpt, hud.transform, "Déplacer Compteur dans HUD_Canvas");
        cpt.anchorMin = cpt.anchorMax = new Vector2(0.5f, 0f);   // bas, centré
        cpt.pivot = new Vector2(0.5f, 0.5f);
        cpt.sizeDelta = new Vector2(780f, 60f);
        cpt.anchoredPosition = new Vector2(0f, 30f);
        cpt.localScale = Vector3.one;
        cpt.localRotation = Quaternion.identity;
        cpt.localPosition = new Vector3(cpt.localPosition.x, cpt.localPosition.y, 0f);

        Selection.activeGameObject = cpt.gameObject;
        Debug.Log("[Ocean XR] Compteur déplacé dans HUD_Canvas (bas du panneau). L'ancien Canvas n'est PAS supprimé.");
    }
}
#endif
