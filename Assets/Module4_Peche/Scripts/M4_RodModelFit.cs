using UnityEngine;

namespace OceanExplorer.Module4
{
    // Place automatiquement un vrai modèle de canne (FishingRod.fbx) sur la canne VR :
    // la poignée dans la main, le bout de la canne sur RodTip. À mettre sur le modèle, enfant de Canne_VR.
    // Utilisation : clic droit sur le titre du composant → « Aligner sur la canne ».
    public class M4_RodModelFit : MonoBehaviour
    {
        public Transform rodTip;            // RodTip (le bout de la canne, où pend l'appât)
        public GameObject placeholder;      // Rod (l'ancien cylindre) : il sera caché
        public bool flip = false;           // cocher si la canne est à l'envers (poignée au bout)
        public float handleBehind = 0.1f;   // la poignée dépasse un peu derrière la main (en mètres)
        public float roll = 0f;             // rotation autour de la canne (pour mettre le moulinet en bas)

        [ContextMenu("Aligner sur la canne")]
        void Fit()
        {
            Transform parent = transform.parent;
            if (parent == null || rodTip == null) { Debug.LogWarning("[Canne] Mets ce modèle dans Canne_VR et remplis Rod Tip."); return; }

            // 1) On repart de zéro
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            // 2) Taille du modèle, vue depuis Canne_VR
            Renderer[] rends = GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) { Debug.LogWarning("[Canne] Aucun modèle 3D trouvé."); return; }
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (Renderer r in rends)
            {
                Bounds b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                                            (i & 2) == 0 ? b.min.y : b.max.y,
                                            (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 l = parent.InverseTransformPoint(c);
                    min = Vector3.Min(min, l); max = Vector3.Max(max, l);
                }
            }

            // 3) L'axe le plus long = la canne
            Vector3 size = max - min, mid = (min + max) * 0.5f;
            int k = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            Vector3 endA = mid, endB = mid;
            endA[k] = min[k]; endB[k] = max[k];

            // La poignée = l'extrémité la plus proche de l'origine du modèle (sauf si Flip)
            bool aIsHandle = endA.sqrMagnitude <= endB.sqrMagnitude;
            if (flip) aIsHandle = !aIsHandle;
            Vector3 handle = aIsHandle ? endA : endB;
            Vector3 tip = aIsHandle ? endB : endA;

            // 4) Où doivent aller la poignée et le bout
            Vector3 tipTarget = parent.InverseTransformPoint(rodTip.position);
            Vector3 dir = tipTarget.normalized;
            Vector3 handleTarget = -dir * handleBehind;

            Vector3 modelAxis = tip - handle;
            Vector3 targetAxis = tipTarget - handleTarget;
            Quaternion q = Quaternion.AngleAxis(roll, targetAxis) * Quaternion.FromToRotation(modelAxis, targetAxis);
            float s = targetAxis.magnitude / Mathf.Max(modelAxis.magnitude, 0.0001f);

            transform.localRotation = q;
            transform.localScale = Vector3.one * s;
            transform.localPosition = handleTarget - q * (handle * s);

            // 5) Pas de collider sur le modèle (il gênerait les rayons), et on cache l'ancien cylindre
            foreach (Collider c in GetComponentsInChildren<Collider>()) DestroyImmediate(c);
            if (placeholder != null) placeholder.SetActive(false);

            Debug.Log("[Canne] Modèle aligné : longueur " + targetAxis.magnitude.ToString("0.00") + " m.");
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }
    }
}
