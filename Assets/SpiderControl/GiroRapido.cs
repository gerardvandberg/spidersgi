using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gira al jugador un ángulo fijo alrededor de su cabeza, con fundido a negro.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class GiroRapido : MonoBehaviour
{
    [SerializeField] InputActionProperty accion;
    [Tooltip("Giro (grados) por pulsación. Positivo = derecha.")]
    [SerializeField] float angulo = 180f;
    [Tooltip("CenterEyeAnchor. Si está vacío se busca.")]
    [SerializeField] Transform cabeza;
    [Tooltip("Si está vacía se busca. Sin viñeta gira al instante.")]
    [SerializeField] ComfortVignette viñeta;

    CharacterController cc;
    bool girando;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cabeza == null) cabeza = GetComponentInChildren<OVRCameraRig>()?.centerEyeAnchor;
        if (viñeta == null) viñeta = GetComponentInChildren<ComfortVignette>();
    }

    void OnEnable()
    {
        accion.action?.Enable();
        if (accion.action != null) accion.action.performed += Girar;
    }

    void OnDisable()
    {
        if (accion.action != null) accion.action.performed -= Girar;
        if (accion.reference == null) accion.action?.Disable(); // las de un asset las gestiona el Input Action Manager
    }

    void Girar(InputAction.CallbackContext _)
    {
        if (girando) return;
        girando = true;
        if (viñeta != null && viñeta.isActiveAndEnabled) viñeta.FundidoANegro(Rotar);
        else Rotar();
    }

    void Rotar()
    {
        girando = false;
        if (this == null) return;

        // CC ignora la posición mientras está activo
        cc.enabled = false;
        transform.RotateAround(cabeza != null ? cabeza.position : transform.position, Vector3.up, angulo);
        cc.enabled = true;
    }
}
