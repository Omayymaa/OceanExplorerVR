using UnityEngine;
using UnityEngine.InputSystem;

// Chapitre 6, 1.1 C : ferme les doigts selon la valeur du grip (ce n'est pas du hand tracking).
public class ControllerHandAnimator : MonoBehaviour
{
    [SerializeField] private Animator handAnimator;
    [SerializeField] private InputActionReference gripValue;
    private static readonly int Grip = Animator.StringToHash("Grip");

    private void Awake()
    {
        if (handAnimator == null)
            handAnimator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (handAnimator == null || gripValue == null || gripValue.action == null)
            return;

        float value = Mathf.Clamp01(gripValue.action.ReadValue<float>());
        handAnimator.SetFloat(Grip, value, 0.08f, Time.deltaTime);
    }
}
