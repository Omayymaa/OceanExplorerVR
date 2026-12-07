#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Étape 5 : installe le réservoir détachable du bateau.
/// Place Reservoir_Bateau.fbx sur ANC_ReservoirSlot (Rigidbody, collider, XRGrabInteractable, ReservoirTank)
/// et crée son Socket (XRSocketInteractor) qui le tient. Annulable (Ctrl+Z). Relançable : ne fait rien s'il existe déjà.
/// </summary>
public static class Step5_InstallReservoir
{
    const string FbxPath = "Assets/Module3_Pollution/models/Module3_Blender/03_Mer/Reservoir_Bateau.fbx";

    [MenuItem("Ocean XR/Étape 5/Installer le réservoir détachable (Socket)")]
    static void Run()
    {
        if (Object.FindFirstObjectByType<ReservoirTank>(FindObjectsInactive.Include) != null)
        {
            EditorUtility.DisplayDialog("Étape 5", "Le réservoir existe déjà dans la scène : rien n'a été changé.", "OK");
            return;
        }
        GameObject slotGo = GameObject.Find("ANC_ReservoirSlot");
        if (slotGo == null)
        {
            EditorUtility.DisplayDialog("Étape 5", "ANC_ReservoirSlot introuvable dans la scène (sous Bateau).", "OK");
            return;
        }
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbx == null)
        {
            EditorUtility.DisplayDialog("Étape 5", "Modèle introuvable : " + FbxPath, "OK");
            return;
        }

        // Réservoir
        GameObject tank = (GameObject)PrefabUtility.InstantiatePrefab(fbx, slotGo.transform);
        Undo.RegisterCreatedObjectUndo(tank, "Installer le réservoir");
        tank.name = "Reservoir";
        tank.transform.localPosition = Vector3.zero;
        tank.transform.localRotation = Quaternion.identity;
        tank.transform.localScale = Vector3.one;

        Renderer[] rs = tank.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            BoxCollider col = tank.AddComponent<BoxCollider>();
            Vector3 s = tank.transform.lossyScale;
            col.center = tank.transform.InverseTransformPoint(b.center);
            col.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
            Debug.Log("[Step5] Taille du réservoir (m) : " + b.size.ToString("F2"));
        }

        Rigidbody rb = tank.AddComponent<Rigidbody>();
        rb.mass = 5f;
        rb.useGravity = true;

        XRGrabInteractable g = tank.AddComponent<XRGrabInteractable>();
        g.movementType = XRBaseInteractable.MovementType.Instantaneous;
        g.throwOnDetach = false;
        g.useDynamicAttach = false;
        Transform carry = FindDeep(tank.transform, "ANC_Carry");
        if (carry != null) g.attachTransform = carry;

        ReservoirTank tk = tank.AddComponent<ReservoirTank>();

        // Socket
        GameObject sg = new GameObject("Socket_Reservoir");
        Undo.RegisterCreatedObjectUndo(sg, "Créer le Socket du réservoir");
        sg.transform.SetParent(slotGo.transform, false);
        sg.transform.localPosition = Vector3.zero;
        sg.transform.localRotation = Quaternion.identity;
        SphereCollider sc = sg.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.45f;
        XRSocketInteractor sock = sg.AddComponent<XRSocketInteractor>();
        sock.showInteractableHoverMeshes = false;
        sock.startingSelectedInteractable = g;
        tk.socket = sock;

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(tank.scene);
        Selection.activeGameObject = tank;
        Debug.Log("[Step5] Réservoir + Socket installés sous ANC_ReservoirSlot. Enregistre la scène (Ctrl+S).");
    }

    static Transform FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        foreach (Transform c in root)
        {
            Transform r = FindDeep(c, n);
            if (r != null) return r;
        }
        return null;
    }
}
#endif
