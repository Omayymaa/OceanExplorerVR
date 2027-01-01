using UnityEngine;

// Pose un NPC sur un siege (transat) a partir d'un decalage LOCAL au siege.
// Si seat est vide, le script ne deplace rien (comportement precedent).
[RequireComponent(typeof(Animator))]
public class NPCPose : MonoBehaviour
{
    public bool lying = false;
    public bool sitting = false;

    [Header("Placement sur le siege (optionnel)")]
    public Transform seat;
    public Vector3 localPosition = new Vector3(0f, 0.25f, -0.36f);
    public Vector3 localEuler = new Vector3(0f, 0f, 20f);

    void Awake()
    {
        ApplySeat();
        Animator animator = GetComponent<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
            {
            animator.SetBool("Lying", lying);
            animator.SetBool("Sitting", sitting);
        }
    }

    [ContextMenu("Appliquer le placement")]
    public void ApplySeat()
    {
        if (seat == null) return;
        transform.SetPositionAndRotation(
            seat.TransformPoint(localPosition),
            seat.rotation * Quaternion.Euler(localEuler));
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!Application.isPlaying) ApplySeat();
    }
#endif
}
