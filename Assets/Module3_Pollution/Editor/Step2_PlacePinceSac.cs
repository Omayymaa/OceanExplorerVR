#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Étape 2b (début) : place la pince et le sac du dossier Module3_Blender dans la scène, pour VÉRIFIER l'orientation.
/// - Chaque FBX est mis dans un objet "enveloppe" (comme le bateau) pour que +Z = devant (le bout de la pince) et +Y = haut.
/// - Les objets sont placés devant le joueur, à hauteur de main, sans physique (ils flottent : c'est juste un test).
/// - Ne supprime rien. Tout est annulable avec Ctrl+Z.
/// Menu : Ocean XR > Étape 2 > Placer Pince et Sac (test d'orientation)
/// </summary>
public static class Step2_PlacePinceSac
{
    const string PincePath = "Assets/Module3_Pollution/models/Module3_Blender/01_Plage/Pince_Ramassage.fbx";
    const string SacPath = "Assets/Module3_Pollution/models/Module3_Blender/01_Plage/Sac_Collecte.fbx";

    [MenuItem("Ocean XR/Étape 2/Placer Pince et Sac (test d'orientation)")]
    static void Place()
    {
        if (GameObject.Find("TEST_Pince") != null || GameObject.Find("TEST_Sac") != null)
        {
            Debug.LogWarning("[Ocean XR] TEST_Pince / TEST_Sac existent déjà : rien n'a été fait.");
            return;
        }

        var rig = GameObject.Find("XR Origin (XR Rig)");
        Vector3 basePos = rig != null ? rig.transform.position : Vector3.zero;
        Vector3 fwd = rig != null ? rig.transform.forward : Vector3.forward;
        Vector3 right = rig != null ? rig.transform.right : Vector3.right;
        Vector3 at = basePos + fwd * 0.8f + Vector3.up * 1.1f;

        // Pince : à droite. Le bout (ANC_Tip) doit pointer vers +Z de l'enveloppe.
        Make("TEST_Pince", PincePath, at + right * 0.25f, 180f);
        // Sac : à gauche. Le haut (bouche) doit pointer vers +Y.
        Make("TEST_Sac", SacPath, at - right * 0.25f, 180f);
    }

    static void Make(string name, string fbxPath, Vector3 pos, float modelYaw)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (asset == null) { Debug.LogError("[Ocean XR] FBX introuvable : " + fbxPath); return; }

        var wrapper = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(wrapper, "Créer " + name);
        wrapper.transform.position = pos;

        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        Undo.RegisterCreatedObjectUndo(model, "Instancier " + name);
        model.transform.SetParent(wrapper.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, modelYaw, 0f);

        string log = "[Ocean XR] " + name + " placé en " + pos.ToString("F2") + ".";
        foreach (var anc in new[] { "ANC_Grip", "ANC_Tip", "ANC_Mouth" })
        {
            var t = FindDeep(model.transform, anc);
            if (t != null)
                log += "\n   " + anc + " (repère de l'enveloppe) = " + wrapper.transform.InverseTransformPoint(t.position).ToString("F3");
        }
        var rends = wrapper.GetComponentsInChildren<Renderer>();
        if (rends.Length > 0)
        {
            var b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            log += "\n   Taille (m) = " + b.size.ToString("F3");
        }
        Debug.Log(log);
    }

    static Transform FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        foreach (Transform c in root)
        {
            var f = FindDeep(c, n);
            if (f != null) return f;
        }
        return null;
    }
}
#endif
