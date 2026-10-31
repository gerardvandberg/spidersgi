using UnityEngine;
using UnityEngine.Events;

public class WebSlingerRecharge : MonoBehaviour
{
    [SerializeField] private float requiredShakeSeconds = 2f;
    [SerializeField] private float shakeSeconds = 0f;
    [SerializeField] private bool isHeld = false;
    [SerializeField] private float shakeThreshold = 5f;
    public UnityEvent onReloadComplete = new();

    private bool hasReloaded = false;
    private Vector3 previousPosition;
    private Vector3 previousVelocity;

    public float ShakeSeconds => shakeSeconds;

    public void BeginGrab()
    {
        isHeld = true;
        hasReloaded = false;
        previousPosition = transform.position;
        previousVelocity = Vector3.zero;
    }

    public void EndGrab()
    {
        isHeld = false;
        shakeSeconds = 0f;
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        if (!isHeld || Time.deltaTime <= 0f)
        {
            return;
        }

        Vector3 currentPosition = transform.position;

        Vector3 velocity =
            (currentPosition - previousPosition) / Time.deltaTime;

        Vector3 acceleration =
            (velocity - previousVelocity) / Time.deltaTime;

        if (!hasReloaded && acceleration.magnitude >= shakeThreshold)
        {
            shakeSeconds += Time.deltaTime;
            if  (shakeSeconds >= requiredShakeSeconds) {
                shakeSeconds = requiredShakeSeconds;
                hasReloaded = true;
                onReloadComplete.Invoke();

            }
        }

        previousPosition = currentPosition;
        previousVelocity = velocity;
    }
}
