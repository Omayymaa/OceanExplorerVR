#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Étape 3 : ajoute dans la mer une zone de déchets flottants PLASTIQUE uniquement (Zone_MerPlastique).
/// Reprend les 4 entrées plastique de Zone_LaisseDeMer. Relançable : ne crée rien si la zone existe déjà.
/// </summary>
public static class Step3_AddSeaPlastic
{
    [MenuItem("Ocean XR/Étape 3/Ajouter les déchets plastique flottants en mer")]
    static void Run()
    {
        if (GameObject.Find("Zone_MerPlastique") != null)
        {
            EditorUtility.DisplayDialog("Étape 3", "Zone_MerPlastique existe déjà : rien n'a été changé.", "OK");
            return;
        }

        GameObject src = GameObject.Find("Zone_LaisseDeMer");
        WasteZone srcZone = src != null ? src.GetComponent<WasteZone>() : null;
        if (srcZone == null || srcZone.entries == null)
        {
            EditorUtility.DisplayDialog("Étape 3", "Zone_LaisseDeMer (WasteZone) introuvable : impossible de copier les prefabs plastique.", "OK");
            return;
        }

        var list = new System.Collections.Generic.List<WasteZone.Entry>();
        foreach (var e in srcZone.entries)
        {
            if (e.prefab == null || e.type != WasteType.Plastique || e.decorative) continue;
            list.Add(new WasteZone.Entry { prefab = e.prefab, type = e.type, displayName = e.displayName.Trim(), decorative = false });
        }
        if (list.Count == 0)
        {
            EditorUtility.DisplayDialog("Étape 3", "Aucune entrée plastique trouvée dans Zone_LaisseDeMer.", "OK");
            return;
        }

        GameObject go = new GameObject("Zone_MerPlastique");
        Undo.RegisterCreatedObjectUndo(go, "Ajouter déchets plastique en mer");
        go.transform.position = new Vector3(0f, 0.15f, 72f);

        WasteZone z = go.AddComponent<WasteZone>();
        z.mode = WasteZone.Mode.Floating;
        z.terrain = srcZone.terrain;
        z.entries = list.ToArray();
        z.count = 6;
        z.lineLength = 50f;   // largeur de la zone en X (-25..25)
        z.radius = 10f;       // profondeur en Z (62..82)
        z.seaLevel = 0.15f;
        z.minScale = 1.5f;
        z.maxScale = 2f;
        z.seed = 7;

        EditorSceneManager_MarkDirty();
        Selection.activeGameObject = go;
        Debug.Log("[Step3] Zone_MerPlastique créée : 6 déchets plastique flottants (zone x -25..25, z 62..82). Enregistre la scène (Ctrl+S).");
    }

    static void EditorSceneManager_MarkDirty()
    {
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
}
#endif
