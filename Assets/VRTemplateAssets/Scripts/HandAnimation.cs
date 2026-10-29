using UnityEngine;
using UnityEngine.InputSystem;

public class HandAnimation : MonoBehaviour
{
    [SerializeField] private InputActionReference gripActionReference;
    [SerializeField] private InputActionReference pinchActionReference;
    [SerializeField] private OVRInput.Controller controller;
    private Animator animator;

    private void Start() {
        animator = GetComponent<Animator>();
        if (animator == null) {
            Debug.LogError("Animator component not found on the GameObject");
        }
    }

    void Update()
    {
        if (animator == null) {
            return;
        }
       // float objTrigger = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger,)
        float gripValue = gripActionReference.action.ReadValue<float>();
        float pinchValue = pinchActionReference.action.ReadValue<float>();
        animator.SetFloat("Grip", gripValue);
        animator.SetFloat("Pinch", pinchValue);
    }
}
