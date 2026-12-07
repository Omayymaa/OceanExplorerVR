using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Ouvre les poubelles de tri : remet le couvercle ("Lid") et l'incline comme dans le prefab
/// Prefab_TrashCart_Opened du pack (ici ouvert à -95° sur X, la charnière est déjà bonne).
/// Menu : Ocean XR / Étape 2 / Ouvrir les poubelles (enlever le couvercle)
/// </summary>
public static class Step2_OpenBins
{
    static readonly Quaternion openRotation = Quaternion.Euler(-95f, 0f, 0f);

    [MenuItem("Ocean XR/Étape 2/Ouvrir les poubelles (enlever le couvercle)")]
    static void Run()
    {
        int bins = 0, lids = 0;
        foreach (SortingBin b in Object.FindObjectsByType<SortingBin>(FindObjectsSortMode.None))
        {
            bins++;
            foreach (Transform t in b.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLower();
                if (n == "lid" || n == "couvercle")
                {
                    Undo.RecordObject(t.gameObject, "Ouvrir poubelle");
                    Undo.RecordObject(t, "Ouvrir poubelle");
                    t.gameObject.SetActive(true);
                    t.localRotation = openRotation;
                    lids++;
                    Debug.Log("[Step2_OpenBins] " + b.name + " : couvercle ouvert (" + t.name + ")");
                }
            }
        }
        if (lids > 0) EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Step2_OpenBins] " + bins + " poubelles, " + lids + " couvercles ouverts.");
    }
}
