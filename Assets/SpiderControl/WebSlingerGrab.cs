using UnityEngine;

public class WebSlingerGrab : MonoBehaviour
{
    private Rigidbody rb;
    private bool detached = false;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    public void OnFirstGrab()
    {
        if (detached) return;
        detached = true;

    }

    public void OnRelease()
    {
        if (!detached)
        {
            return;
        }
        rb.isKinematic = true;
        rb.useGravity = true;
    }
}
