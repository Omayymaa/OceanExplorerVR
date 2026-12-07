#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Étape 4 : installe le skimmer à l'avant du bateau.
/// Place Skimmer.fbx sous ANC_SkimmerMount, ajoute Rigidbody (kinematic), collider, XRGrabInteractable et SkimmerTool.
/// Annulable (Ctrl+Z). Relançable : ne fait rien si le skimmer existe déjà.
/// </summary>
public static class Step4_InstallSkimmer
{
    const string FbxPath = "Assets/Module3_Pollution/models/Module3_Blender/03_Mer/Skimmer.fbx";

    [MenuItem("Ocean XR/Étape 4/Installer le skimmer à l'avant du bateau")]
    static void Run()
    {
        if (Object.FindFirstObjectByType<SkimmerTool>(FindObjectsInactive.Include) != null)
        {
            EditorUtility.DisplayDialog("Étape 4", "Le skimmer existe déjà dans la scène : rien n'a été changé.", "OK");
            return;
        }

        GameObject mountGo = GameObject.Find("ANC_SkimmerMount");
        if (mountGo == null)
        {
            EditorUtility.DisplayDialog("Étape 4", "ANC_SkimmerMount introuvable dans la scène (sous Bateau).", "OK");
            return;
        }

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbx == null)
        {
            EditorUtility.DisplayDialog("Étape 4", "Modèle introuvable : " + FbxPath, "OK");
            return;
        }

        GameObject sk = (GameObject)PrefabUtility.InstantiatePrefab(fbx, mountGo.transform);
        Undo.RegisterCreatedObjectUndo(sk, "Installer le skimmer");
        sk.name = "Skimmer";
        sk.transform.localPosition = Vector3.zero;
        sk.transform.localRotation = Quaternion.identity;
        sk.transform.localScale = Vector3.one;

        // Collider qui englobe le modèle
        Renderer[] rs = sk.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            BoxCollider col = sk.AddComponent<BoxCollider>();
            Vector3 s = sk.transform.lossyScale;
            col.center = sk.transform.InverseTransformPoint(b.center);
            col.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
            Debug.Log("[Step4] Taille du skimmer (m) : " + b.size.ToString("F2"));
        }

        Rigidbody rb = sk.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.mass = 2f;

        XRGrabInteractable g = sk.AddComponent<XRGrabInteractable>();
        g.movementType = XRBaseInteractable.MovementType.Instantaneous;
        g.throwOnDetach = false;
        g.useDynamicAttach = true;

        sk.AddComponent<SkimmerTool>();

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sk.scene);
        Selection.activeGameObject = sk;
        Debug.Log("[Step4] Skimmer installé sous ANC_SkimmerMount. Enregistre la scène (Ctrl+S).");
    }
}
#endif
