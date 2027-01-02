using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Transform-based skeleton of an agent with procedural animation helpers:
    /// rest pose reset, two-bone arm IK, head look-at and jaw. Works with any skeleton
    /// (procedural mannequin or imported humanoid such as Microsoft Rocketbox) because the
    /// facing and jaw axes are measured from the rest pose instead of assuming bone axes.
    /// </summary>
    public class HumanoidRig : MonoBehaviour
    {
        public Transform hips, spine, chest, neck, head, jaw;
        public Transform leftUpperArm, leftLowerArm, leftHand;
        public Transform rightUpperArm, rightLowerArm, rightHand;
        public Transform leftUpperLeg, leftLowerLeg, leftFoot;
        public Transform rightUpperLeg, rightLowerLeg, rightFoot;
        [Tooltip("Head / torso renderers hidden when the camera is inside this agent's head (procedural agents).")]
        public Renderer[] headRenderers;
        [Tooltip("Imported characters use one skinned mesh: the head bone is collapsed instead of hiding renderers.")]
        public bool hideHeadByScale;

        Transform[] bones;
        Quaternion[] rest;
        Vector3 hipsRest;
        Vector3 faceLocal = Vector3.forward;
        Vector3 jawAxisLocal = Vector3.right;
        Vector3 headScale = Vector3.one;

        void Awake() => CaptureRest();

        // Enregistrer la position initiale du squelette
        public void CaptureRest()
        {
            bones = new[]
            {
                hips, spine, chest, neck, head, jaw,
                leftUpperArm, leftLowerArm, leftHand, rightUpperArm, rightLowerArm, rightHand,
                leftUpperLeg, leftLowerLeg, leftFoot, rightUpperLeg, rightLowerLeg, rightFoot,
            };
            rest = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) rest[i] = bones[i].localRotation;
            if (hips != null) hipsRest = hips.localPosition;
            if (head != null)
            {
                faceLocal = Quaternion.Inverse(head.rotation) * transform.forward;
                headScale = head.localScale;
            }
            if (jaw != null) jawAxisLocal = Quaternion.Inverse(jaw.rotation) * transform.right;
        }

        public void ResetPose()
        {
            if (bones == null) CaptureRest();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].localRotation = rest[i];
            if (hips != null) hips.localPosition = hipsRest;
        }

        /// <summary>Direction the face is pointing, whatever the bone axes are.</summary>
        public Vector3 HeadForward => head != null ? head.rotation * faceLocal : transform.forward;

        /// <summary>Rotates a bone around a world-space axis (axis-agnostic posing).</summary>
        public static void Rotate(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone != null && Mathf.Abs(degrees) > 1e-4f) bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }

        /// <summary>Opens the mouth (degrees). Falls back to a small head nod when the skeleton has no jaw.</summary>
        public void OpenJaw(float degrees)
        {
            if (jaw != null) jaw.rotation = jaw.rotation * Quaternion.AngleAxis(degrees, jawAxisLocal);
            else Rotate(head, transform.right, degrees * 0.15f);
        }

        public void SetHeadHidden(bool hidden)
        {
            if (head == null) return;
            if (hideHeadByScale) head.localScale = hidden ? headScale * 0.001f : headScale;
        }

        /// <summary>Analytic two-bone IK: places the hand on <paramref name="target"/>, elbow bending towards <paramref name="pole"/>.</summary>
        public static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float weight)
        {
            if (a == null || b == null || c == null || weight <= 0f) return;
            Vector3 aPos = a.position;
            float la = Vector3.Distance(aPos, b.position);
            float lb = Vector3.Distance(b.position, c.position);
            Vector3 toTarget = target - aPos;
            float d = Mathf.Clamp(toTarget.magnitude, 0.01f, (la + lb) * 0.999f);
            Vector3 dir = toTarget.normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            Vector3 poleDir = Vector3.ProjectOnPlane(pole - aPos, dir);
            if (poleDir.sqrMagnitude < 1e-6f) poleDir = Vector3.ProjectOnPlane(Vector3.down, dir);
            poleDir.Normalize();
            Vector3 elbow = aPos + dir * (la * cosA) + poleDir * (la * Mathf.Sqrt(1f - cosA * cosA));

            Quaternion qa = Quaternion.FromToRotation(b.position - aPos, elbow - aPos) * a.rotation;
            a.rotation = Quaternion.Slerp(a.rotation, qa, weight);
            Quaternion qb = Quaternion.FromToRotation(c.position - b.position, target - b.position) * b.rotation;
            b.rotation = Quaternion.Slerp(b.rotation, qb, weight);
        }

        public void SolveArm(bool left, Vector3 target, Vector3 pole, float weight)
        {
            if (left) SolveTwoBone(leftUpperArm, leftLowerArm, leftHand, target, pole, weight);
            else SolveTwoBone(rightUpperArm, rightLowerArm, rightHand, target, pole, weight);
        }

        /// <summary>Points a limb segment (bone -> child) along a world direction. Used to author poses.</summary>
        public static void AimSegment(Transform bone, Transform child, Vector3 worldDir)
        {
            if (bone == null || child == null) return;
            bone.rotation = Quaternion.FromToRotation(child.position - bone.position, worldDir) * bone.rotation;
        }

        /// <summary>Turns neck and head towards a point, limited to a natural range.</summary>
        public void LookAt(Vector3 target, float weight, float maxAngle = 75f)
        {
            if (head == null || weight <= 0f) return;
            Vector3 dir = target - head.position;
            if (dir.sqrMagnitude < 1e-4f) return;
            Vector3 clamped = Vector3.RotateTowards(transform.forward, dir.normalized, maxAngle * Mathf.Deg2Rad, 0f);
            Quaternion delta = Quaternion.FromToRotation(HeadForward, clamped);
            if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, 0.35f * weight) * neck.rotation;
            delta = Quaternion.FromToRotation(HeadForward, clamped);
            head.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * head.rotation;
        }
    }
}
