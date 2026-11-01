using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

public class WebSlingerRecharge : MonoBehaviour
{
    [SerializeField] private float shakeSeconds = 0f;
    [SerializeField] private bool isHeld = false;
    [Tooltip("Acceleration (m/s²) relative to the player that counts as shaking.")]
    [SerializeField] private float shakeThreshold = 5f;
    [Tooltip("Pauses shorter than this keep the shake going (the hand slows down when it changes direction).")]
    [SerializeField] private float shakeGrace = 0.25f;
    [Tooltip("Energy per second (Y) after shaking for X seconds.")]
    [SerializeField] private AnimationCurve rechargeRate = new(
        new Keyframe(0f, 2f, 0f, 0f), new Keyframe(1f, 8f, 12f, 12f), new Keyframe(3f, 50f, 30f, 30f));
    [SerializeField] private XRNode grabbingHand;

    [SerializeField, Range(0f, 1f)]
    private float vibrationStrength = 0.3f;

    [Tooltip("Energy gained this frame. Connect it to WebSlingerEnergia.Sumar.")]
    public UnityEvent<float> onRecharge = new();

    private Transform player;
    private Vector3 previousPosition;
    private Vector3 previousVelocity;
    private float lastShakeTime = float.NegativeInfinity;

    public float ShakeSeconds => shakeSeconds;

    // Measured relative to the player so that swinging with the other hand does not count as shaking.
    private Vector3 LocalPosition => player ? player.InverseTransformPoint(transform.position) : transform.position;

    void Awake()
    {
        var motor = GetComponentInParent<GrappleMotor>();
        if (motor) player = motor.transform;
    }

    public void BeginGrab()
    {
        isHeld = true;
        previousPosition = LocalPosition;
        previousVelocity = Vector3.zero;
    }

    public void EndGrab()
    {
        isHeld = false;
        shakeSeconds = 0f;
    }

    private void Vibrate()
    {
        InputDevice controller =
            InputDevices.GetDeviceAtXRNode(grabbingHand);

        if (controller.isValid)
        {
            controller.SendHapticImpulse(
                0,
                vibrationStrength,
                0.05f
            );
        }
    }

    void Update()
    {
        if (!isHeld || Time.deltaTime <= 0f) return;

        Vector3 currentPosition = LocalPosition;
        Vector3 velocity = (currentPosition - previousPosition) / Time.deltaTime;
        Vector3 acceleration = (velocity - previousVelocity) / Time.deltaTime;
        previousPosition = currentPosition;
        previousVelocity = velocity;

        if (acceleration.magnitude >= shakeThreshold) lastShakeTime = Time.time;
        if (Time.time - lastShakeTime > shakeGrace)
        {
            shakeSeconds = 0f;
            return;
        }

        Vibrate();
        shakeSeconds += Time.deltaTime;
        onRecharge.Invoke(rechargeRate.Evaluate(shakeSeconds) * Time.deltaTime);
    }
}
