using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public class WebSlingerGrab : MonoBehaviour, IXRSelectFilter
{
    [SerializeField] bool returnToWristOnRelease = true;
    Rigidbody body;
    XRGrabInteractable grab;
    Transform wristMount;
    Transform owningHand;
    Vector3 mountedPosition;
    Quaternion mountedRotation;
    Vector3 mountedScale;
    bool mounted = true;
    bool releasePending;

    public bool canProcess => isActiveAndEnabled;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        wristMount = transform.parent;
        mountedPosition = transform.localPosition;
        mountedRotation = transform.localRotation;
        mountedScale = transform.localScale;
        var hand = GetComponentInParent<GrappleHand>();
        owningHand = hand ? hand.transform : wristMount;
        // A wrist-mounted Rigidbody must follow its tracked parent without interpolation.
        body.interpolation = RigidbodyInterpolation.None;
        body.isKinematic = true;
        body.useGravity = false;
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(Selected);
        grab.selectExited.AddListener(Released);
        grab.selectFilters.Add(this);
    }

    void OnDisable()
    {
        if (!grab) return;
        grab.selectEntered.RemoveListener(Selected);
        grab.selectExited.RemoveListener(Released);
        grab.selectFilters.Remove(this);
    }

    // A mounted slinger is picked up with the other hand.
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        return !mounted || !owningHand || !interactor.transform.IsChildOf(owningHand);
    }

    void Selected(SelectEnterEventArgs args) => OnFirstGrab();
    void Released(SelectExitEventArgs args) => OnRelease();

    public void OnFirstGrab()
    {
        // Physics smoothing is safe after XRI detaches the slinger from its wrist.
        body.interpolation = grab.movementType == XRBaseInteractable.MovementType.Instantaneous
            ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        mounted = false;
        releasePending = false;
    }

    public void OnRelease() => releasePending = true;

    void LateUpdate()
    {
        // XRI finishes restoring its Rigidbody settings during deselection first.
        if (!releasePending || grab.isSelected) return;
        releasePending = false;
        if (returnToWristOnRelease && wristMount)
        {
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;
            transform.SetParent(wristMount, false);
            transform.SetLocalPositionAndRotation(mountedPosition, mountedRotation);
            transform.localScale = mountedScale;
            mounted = true;
        }
        else
        {
            transform.SetParent(null, true);
            foreach (var collider in grab.colliders) collider.isTrigger = false;
            body.isKinematic = false;
            body.useGravity = true;
        }
    }
}


