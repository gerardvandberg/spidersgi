using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Escalada agarrando el aire: con el grip pulsado, la mano libre y tocando una superficie,
/// la mano queda fija y el cuerpo se mueve al contrario. Va junto al GrappleHand.
/// </summary>
public class EscaladaMano : MonoBehaviour
{
    // Saltos mayores (m) en un frame se ignoran (giro rápido, pérdida de tracking)
    const float SaltoMaximo = 0.5f;

    [SerializeField] bool manoIzquierda;
    [Tooltip("Acción del grip, p. ej. XRI Left Interaction/Select.")]
    [SerializeField] InputActionProperty grip;
    [Tooltip("Interactor de esta mano. Si tiene algo cogido no escala.")]
    [SerializeField] XRBaseInteractor interactor;

    [Header("Contacto")]
    [SerializeField] LayerMask capasEscalables = Physics.DefaultRaycastLayers;
    [Tooltip("Centro local (m) de la palma.")]
    [SerializeField] Vector3 offsetPalma = Vector3.zero;
    [SerializeField] float radioContacto = 0.08f;
    [Tooltip("Multiplicador del radio si la otra mano ya está agarrada.")]
    [SerializeField] float ayudaSegundaMano = 2.5f;
    [Tooltip("Agarra al tocar con el grip ya pulsado.")]
    [SerializeField] bool agarrarConGripMantenido = true;

    [Header("Impulso al soltar")]
    [SerializeField] float multiplicadorImpulso = 1.3f;
    [Tooltip("Velocidad máxima (m/s).")]
    [SerializeField] float impulsoMaximo = 9f;

    static readonly Collider[] bufer = new Collider[8];

    GrappleMotor motor;
    Vector3 palmaAnterior; // local al motor
    Vector3 velocidad;

    public bool Agarrado { get; private set; }

    Vector3 Palma => transform.TransformPoint(offsetPalma);
    bool ManoLibre => interactor == null || !interactor.hasSelection;

    void Reset() => manoIzquierda = name.ToLowerInvariant().Contains("left");

    void Awake()
    {
        motor = GetComponentInParent<GrappleMotor>();
    }

    void OnEnable() => grip.action?.Enable();

    void OnDisable()
    {
        if (Agarrado) Soltar(false);
    }

    void Update()
    {
        var accion = grip.action;
        if (accion == null || motor == null) return;
        bool pulsado = accion.IsPressed();

        if (Agarrado)
        {
            if (!pulsado || !ManoLibre) Soltar(true);
            else if (!motor.Escalando) Tomar(); // la otra mano se soltó: retoma el control
        }
        else if (pulsado && (agarrarConGripMantenido || accion.WasPressedThisFrame()) && ManoLibre && TocaSuperficie()) Agarrar();
    }

    bool TocaSuperficie()
    {
        float radio = motor.Escalando ? radioContacto * ayudaSegundaMano : radioContacto;
        int n = Physics.OverlapSphereNonAlloc(Palma, radio, bufer, capasEscalables, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!bufer[i].transform.IsChildOf(motor.transform)) return true;
        return false;
    }

    void Agarrar()
    {
        Agarrado = true;
        Tomar();
        InputDevices.GetDeviceAtXRNode(manoIzquierda ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0, 0.5f, 0.06f);
    }

    void Tomar()
    {
        palmaAnterior = motor.transform.InverseTransformPoint(Palma);
        velocidad = Vector3.zero;
        motor.EmpezarEscalada(this);
    }

    /// <summary>Suelta sin avisar al motor (reaparecer).</summary>
    public void Cancelar() => Agarrado = false;

    void Soltar(bool conImpulso)
    {
        Agarrado = false;
        motor.TerminarEscalada(this, conImpulso ? Vector3.ClampMagnitude(velocidad * multiplicadorImpulso, impulsoMaximo) : Vector3.zero);
    }

    /// <summary>Lo llama el motor: cuánto mover el cuerpo para que la mano siga fija.</summary>
    public Vector3 ConsumirDesplazamiento(float dt)
    {
        Vector3 actual = motor.transform.InverseTransformPoint(Palma);
        Vector3 desplazamiento = motor.transform.TransformVector(palmaAnterior - actual);
        palmaAnterior = actual;
        if (desplazamiento.sqrMagnitude > SaltoMaximo * SaltoMaximo) return Vector3.zero;
        if (dt > 0f) velocidad = Vector3.Lerp(velocidad, desplazamiento / dt, 1f - Mathf.Exp(-dt / 0.08f));
        return desplazamiento;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Agarrado ? Color.green : Color.cyan;
        Gizmos.DrawWireSphere(transform.TransformPoint(offsetPalma), radioContacto);
    }
}
