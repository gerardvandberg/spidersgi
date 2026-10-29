using UnityEngine;

/// <summary>
/// Movimiento del jugador: combina el tirón de ambos ganchos, gravedad, arrastre y joystick.
/// Solo traslada el rig, nunca lo rota (para evitar mareo).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class GrappleMotor : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform cabeza; // CenterEyeAnchor

    [Header("Física")]
    [SerializeField] float gravedad = 14f;
    [Tooltip("Multiplicador de gravedad mientras se está enganchado.")]
    [SerializeField, Range(0f, 1f)] float factorGravedadEnganchado = 0.35f;
    [SerializeField] float velocidadMaxima = 26f;
    [Tooltip("Aceleración máxima sumando ambas manos.")]
    [SerializeField] float aceleracionMaxima = 45f;
    [SerializeField] float arrastreAire = 0.12f;
    [Tooltip("Variación máxima por segundo del tope de velocidad.")]
    [SerializeField] float tasaTopeVelocidad = 15f;

    [Header("Joystick izquierdo")]
    [SerializeField] bool usarJoystick = true;
    [SerializeField] float velocidadCaminar = 3.2f;
    [SerializeField] float aceleracionSuelo = 20f;
    [SerializeField] float controlAereo = 5f;

    CharacterController cc;
    GrappleHand[] manos;
    Vector3 velocidad;
    float topeVelocidad;
    Vector3 posInicio;

    public Vector3 Velocidad => velocidad;
    public float VelocidadNormalizada => Mathf.Clamp01(velocidad.magnitude / Mathf.Max(topeVelocidad, 0.01f));
    public Vector3 CentroCuerpo => cc.bounds.center;

    /// <summary>Vuelve al punto de inicio, parado y con los ganchos soltados.</summary>
    public void Reaparecer()
    {
        foreach (var m in manos) m.Cancelar();
        velocidad = Vector3.zero;
        topeVelocidad = velocidadMaxima;

        // El CharacterController ignora los cambios directos de posición mientras está activo
        cc.enabled = false;
        transform.position = posInicio;
        cc.enabled = true;
    }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        cc.minMoveDistance = 0f;
        topeVelocidad = velocidadMaxima;
        manos = GetComponentsInChildren<GrappleHand>(true);
        posInicio = transform.position;
    }

    void Start()
    {
        if (cabeza == null) cabeza = GetComponentInChildren<OVRCameraRig>()?.centerEyeAnchor;
        if (cabeza != null) return;
        Debug.LogError("GrappleMotor: no se encontró la cabeza (CenterEyeAnchor). Asígnala en el inspector.");
        enabled = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        AjustarCapsula();
        Vector3 centro = CentroCuerpo;

        // Tirón de los ganchos
        Vector3 acel = Vector3.zero;
        bool tirando = false;
        float factor = 1f;
        foreach (var m in manos)
        {
            if (!m.AplicaFuerza) continue;
            acel += m.CalcularAceleracion(centro, dt);
            factor = Mathf.Max(factor, m.FactorTiron);
            tirando = true;
        }
        acel = Vector3.ClampMagnitude(acel, aceleracionMaxima * factor);
        topeVelocidad = Mathf.MoveTowards(topeVelocidad, velocidadMaxima * factor, tasaTopeVelocidad * dt);
        Vector3 v = velocidad + acel * dt;

        // Gravedad
        bool apoyado = cc.isGrounded && !tirando;
        if (apoyado && v.y <= 0f) v.y = -1f;
        else v += Vector3.down * (gravedad * (tirando ? factorGravedadEnganchado : 1f) * dt);

        // Joystick: en el suelo también actúa como fricción
        Vector3 entrada = usarJoystick ? LeerJoystick() : Vector3.zero;
        if (apoyado)
        {
            Vector3 h = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), entrada * velocidadCaminar, aceleracionSuelo * dt);
            v = new Vector3(h.x, v.y, h.z);
        }
        else
        {
            v += entrada * (controlAereo * dt);
            v /= 1f + arrastreAire * dt;
        }

        // Cuerda tensa
        Vector3 correccion = Vector3.zero;
        foreach (var m in manos)
        {
            m.AplicarCuerdaTensa(centro, ref v, dt, out Vector3 c);
            correccion += c;
        }

        velocidad = Vector3.ClampMagnitude(v, topeVelocidad);
        cc.Move(velocidad * dt + correccion);
    }

    // Alinea la cámara con la posición real de la cabeza (Tracking Origin = Floor Level)
    void AjustarCapsula()
    {
        Vector3 local = transform.InverseTransformPoint(cabeza.position);
        float altura = Mathf.Clamp(local.y, 0.8f, 2.2f);
        cc.height = altura;
        cc.center = new Vector3(local.x, altura * 0.5f, local.z);
    }

    Vector3 LeerJoystick()
    {
        Vector2 s = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
        if (s.sqrMagnitude < 0.04f) return Vector3.zero; // zona muerta
        return Quaternion.Euler(0f, cabeza.eulerAngles.y, 0f) * new Vector3(s.x, 0f, s.y);
    }

    // Anula la velocidad hacia la superficie: desliza en vez de rebotar
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float entra = Vector3.Dot(velocidad, hit.normal);
        if (entra < 0f) velocidad -= hit.normal * entra;
    }
}
