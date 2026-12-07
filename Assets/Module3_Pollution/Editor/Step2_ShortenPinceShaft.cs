using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Raccourcit le tube ("Shaft") de la pince : le tube est réduit à 70 % de sa longueur, côté poignée fixe,
/// puis les mâchoires (Jaw_L, Jaw_R) et le point ANC_Tip sont rapprochés d'autant. Le collider de la pince est
/// raccourci aussi. Peut être relancé plusieurs fois (chaque fois -30 %). Annulable avec Ctrl+Z.
/// Menu : Ocean XR / Étape 2 / Raccourcir le tube de la pince
/// </summary>
public static class Step2_ShortenPinceShaft
{
    const float factor = 0.7f;

    [MenuItem("Ocean XR/Étape 2/Raccourcir le tube de la pince")]
    static void Run()
    {
        GameObject pince = GameObject.Find("TEST_Pince");
        if (pince == null) { Debug.LogWarning("[Step2_ShortenPinceShaft] TEST_Pince introuvable."); return; }

        Transform shaft = FindDeep(pince.transform, "Shaft");
        Transform jawL = FindDeep(pince.transform, "Jaw_L");
        Transform jawR = FindDeep(pince.transform, "Jaw_R");
        Transform tip = FindDeep(pince.transform, "ANC_Tip");
        if (shaft == null || jawL == null || jawR == null || tip == null)
        {
            Debug.LogWarning("[Step2_ShortenPinceShaft] Il manque Shaft, Jaw_L, Jaw_R ou ANC_Tip.");
            return;
        }
        if (jawL.IsChildOf(shaft) || jawR.IsChildOf(shaft) || tip.IsChildOf(shaft))
        {
            Debug.LogWarning("[Step2_ShortenPinceShaft] Les mâchoires sont des enfants du tube : opération annulée.");
            return;
        }
        MeshFilter mf = shaft.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) { Debug.LogWarning("[Step2_ShortenPinceShaft] Pas de mesh sur Shaft."); return; }

        Bounds b = mf.sharedMesh.bounds;
        int a = 0;
        if (b.size.y > b.size[a]) a = 1;
        if (b.size.z > b.size[a]) a = 2;

        Vector3 ax = Vector3.zero; ax[a] = b.size[a] * 0.5f;
        Vector3 endA = shaft.TransformPoint(b.center + ax);
        Vector3 endB = shaft.TransformPoint(b.center - ax);

        Vector3 jawMid = (jawL.position + jawR.position) * 0.5f;
        bool aIsJawEnd = Vector3.Distance(endA, jawMid) < Vector3.Distance(endB, jawMid);
        Vector3 jawEndOld = aIsJawEnd ? endA : endB;
        Vector3 handleEndOld = aIsJawEnd ? endB : endA;

        Undo.RecordObject(shaft, "Raccourcir le tube de la pince");
        Vector3 sc = shaft.localScale;
        sc[a] *= factor;
        shaft.localScale = sc;

        Vector3 newA = shaft.TransformPoint(b.center + ax);
        Vector3 newB = shaft.TransformPoint(b.center - ax);
        Vector3 handleEndNew = aIsJawEnd ? newB : newA;
        shaft.position += handleEndOld - handleEndNew;      // le côté poignée ne bouge pas

        Vector3 jawEndNew = aIsJawEnd ? shaft.TransformPoint(b.center + ax) : shaft.TransformPoint(b.center - ax);
        Vector3 delta = jawEndNew - jawEndOld;

        foreach (Transform t in new[] { jawL, jawR, tip })
        {
            Undo.RecordObject(t, "Raccourcir le tube de la pince");
            t.position += delta;
        }

        BoxCollider box = pince.GetComponent<BoxCollider>();
        if (box != null)
        {
            Undo.RecordObject(box, "Raccourcir le tube de la pince");
            Vector3 dl = pince.transform.InverseTransformVector(delta);
            int i = 0;
            if (Mathf.Abs(dl.y) > Mathf.Abs(dl[i])) i = 1;
            if (Mathf.Abs(dl.z) > Mathf.Abs(dl[i])) i = 2;
            Vector3 size = box.size; size[i] = Mathf.Max(0.05f, size[i] - Mathf.Abs(dl[i])); box.size = size;
            box.center += dl * 0.5f;
        }

        EditorSceneManager.MarkSceneDirty(pince.scene);
        Debug.Log("[Step2_ShortenPinceShaft] Tube raccourci à " + (factor * 100f) + " % (axe " + a + "), mâchoires déplacées de " + delta.magnitude.ToString("F3") + " m.");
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
