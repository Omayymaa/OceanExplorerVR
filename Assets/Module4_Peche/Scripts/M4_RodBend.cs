using UnityEngine;

namespace OceanExplorer.Module4
{
    // Plie la canne quand le poisson tire. Le modèle a deux formes (blend shapes) :
    // « Plie_Bas » et « Plie_Cote ». Le bout de la canne (RodTip) suit la courbure.
    [DefaultExecutionOrder(-10)]            // avant la canne, qui dessine le fil au bout
    public class M4_RodBend : MonoBehaviour
    {
        public SkinnedMeshRenderer rodModel;    // Canne_Modele
        public SkinnedMeshRenderer rodGlow;     // Brillance_Canne_Modele (guidage) : plie avec la canne
        public Transform rodTip;                // RodTip
        public string downShape = "Plie_Bas";
        public string sideShape = "Plie_Cote";
        public Vector3 downOffset;              // déplacement du bout quand Plie_Bas = 100
        public Vector3 sideOffset;              // déplacement du bout quand Plie_Cote = 100
        public float responsiveness = 9f;

        int down = -1, side = -1;
        Vector3 tipRest;
        Vector2 target, current;                // x = côté, y = bas (0 à 1)

        void Awake()
        {
            if (rodTip != null) tipRest = rodTip.localPosition;
            if (rodModel == null) return;
            down = rodModel.sharedMesh.GetBlendShapeIndex(downShape);
            side = rodModel.sharedMesh.GetBlendShapeIndex(sideShape);
        }

        // worldPull = direction dans laquelle la ligne tire, amount = force (0 = droite, 1 = très pliée)
        public void SetLoad(Vector3 worldPull, float amount)
        {
            Transform space = rodTip.parent;
            Vector3 l = space.InverseTransformDirection(worldPull.normalized);
            float d = Vector3.Dot(l, downOffset.normalized);
            float s = Vector3.Dot(l, sideOffset.normalized);
            // La canne plie surtout vers le bas, même si le poisson est loin devant
            Vector2 v = new Vector2(s, Mathf.Max(d, 0.35f));
            target = v.normalized * Mathf.Clamp01(amount);
        }

        public void Release() { target = Vector2.zero; }

        void LateUpdate()
        {
            if (rodModel == null || rodTip == null || down < 0 || side < 0) return;
            if (target == Vector2.zero && current == Vector2.zero) return;

            current = Vector2.Lerp(current, target, 1f - Mathf.Exp(-responsiveness * Time.deltaTime));
            if (target == Vector2.zero && current.magnitude < 0.002f) current = Vector2.zero;

            rodModel.SetBlendShapeWeight(down, current.y * 100f);
            rodModel.SetBlendShapeWeight(side, current.x * 100f);
            if (rodGlow != null)
            {
                rodGlow.SetBlendShapeWeight(down, current.y * 100f);
                rodGlow.SetBlendShapeWeight(side, current.x * 100f);
            }
            rodTip.localPosition = tipRest + downOffset * current.y + sideOffset * current.x;
        }
    }
}
