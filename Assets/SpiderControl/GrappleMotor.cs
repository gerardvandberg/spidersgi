using UnityEngine;

/// <summary>
/// Movimiento del jugador: combina el tirón de ambos ganchos, gravedad, arrastre y joystick.
/// Solo traslada el rig, nunca lo rota (para evitar mareo).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class GrappleMotor : MonoBehaviour
{
    // Altura (m) de la cápsula: se ajusta a la cabeza dentro de este rango
    const float AlturaMinima = 0.8f, AlturaMaxima = 2.2f;
    // Desplazamiento mínimo del joystick (0..1) para que cuente
    const float ZonaMuertaJoystick = 0.2f;
    // Pequeña velocidad hacia abajo (m/s) en el suelo para que isGrounded siga siendo fiable
    const float VelocidadPegadoSuelo = -1f;

    [Header("Referencias")]
    [SerializeField] Transform cabeza; // CenterEyeAnchor

    [Header("Física")]
    [Tooltip("Gravedad (m/s²).")]
    [SerializeField] float gravedad = 14f;
    [Tooltip("Multiplicador de gravedad mientras se está enganchado.")]
    [SerializeField, Range(0f, 1f)] float factorGravedadEnganchado = 0.35f;
    [Tooltip("Velocidad máxima (m/s) con el gatillo a intensidad normal.")]
    [SerializeField] float velocidadMaxima = 26f;
    [Tooltip("Aceleración máxima (m/s²) sumando ambas manos.")]
    [SerializeField] float aceleracionMaxima = 45f;
    [Tooltip("Rozamiento del aire: parte de la velocidad que se pierde por segundo.")]
    [SerializeField] float arrastreAire = 0.12f;
    [Tooltip("Variación máxima por segundo (m/s) del tope de velocidad al apretar o soltar el gatillo.")]
    [SerializeField] float tasaTopeVelocidad = 15f;

    [Header("Joystick izquierdo")]
    [SerializeField] bool usarJoystick = true;
    [Tooltip("Velocidad al caminar (m/s).")]
    [SerializeField] float velocidadCaminar = 3.2f;
    [Tooltip("Aceleración en el suelo (m/s²). También frena al soltar el joystick.")]
    [SerializeField] float aceleracionSuelo = 20f;
    [Tooltip("Aceleración (m/s²) con el joystick en el aire.")]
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
        foreach (var mano in manos) mano.Cancelar();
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

        // Tirón de los ganchos. Apretar más el gatillo sube tanto la aceleración como el tope de velocidad
        Vector3 aceleracion = Vector3.zero;
        bool tirando = false;
        float factorMayor = 1f;
        foreach (var mano in manos)
        {
            if (!mano.AplicaFuerza) continue;
            aceleracion += mano.CalcularAceleracion(centro, dt);
            factorMayor = Mathf.Max(factorMayor, mano.FactorTiron);
            tirando = true;
        }
        aceleracion = Vector3.ClampMagnitude(aceleracion, aceleracionMaxima * factorMayor);
        topeVelocidad = Mathf.MoveTowards(topeVelocidad, velocidadMaxima * factorMayor, tasaTopeVelocidad * dt);
        Vector3 nuevaVelocidad = velocidad + aceleracion * dt;

        // Gravedad
        bool apoyado = cc.isGrounded && !tirando;
        if (apoyado && nuevaVelocidad.y <= 0f) nuevaVelocidad.y = VelocidadPegadoSuelo;
        else nuevaVelocidad += Vector3.down * (gravedad * (tirando ? factorGravedadEnganchado : 1f) * dt);

        // Joystick: en el suelo también actúa como fricción
        Vector3 entrada = usarJoystick ? LeerJoystick() : Vector3.zero;
        if (apoyado)
        {
            Vector3 horizontal = new Vector3(nuevaVelocidad.x, 0f, nuevaVelocidad.z);
            horizontal = Vector3.MoveTowards(horizontal, entrada * velocidadCaminar, aceleracionSuelo * dt);
            nuevaVelocidad = new Vector3(horizontal.x, nuevaVelocidad.y, horizontal.z);
        }
        else
        {
            nuevaVelocidad += entrada * (controlAereo * dt);
            nuevaVelocidad /= 1f + arrastreAire * dt;
        }

        // Cuerda tensa: puede corregir la velocidad y empujar al jugador hacia el ancla
        Vector3 correccion = Vector3.zero;
        foreach (var mano in manos)
        {
            mano.AplicarCuerdaTensa(centro, ref nuevaVelocidad, dt, out Vector3 correccionMano);
            correccion += correccionMano;
        }

        velocidad = Vector3.ClampMagnitude(nuevaVelocidad, topeVelocidad);
        cc.Move(velocidad * dt + correccion);
    }

    // Alinea la cápsula con la posición real de la cabeza (Tracking Origin = Floor Level)
    void AjustarCapsula()
    {
        Vector3 cabezaLocal = transform.InverseTransformPoint(cabeza.position);
        float altura = Mathf.Clamp(cabezaLocal.y, AlturaMinima, AlturaMaxima);
        cc.height = altura;
        cc.center = new Vector3(cabezaLocal.x, altura * 0.5f, cabezaLocal.z);
    }

    // Dirección de caminar en el mundo según hacia dónde mira la cabeza
    Vector3 LeerJoystick()
    {
        Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
        if (stick.sqrMagnitude < ZonaMuertaJoystick * ZonaMuertaJoystick) return Vector3.zero;
        return Quaternion.Euler(0f, cabeza.eulerAngles.y, 0f) * new Vector3(stick.x, 0f, stick.y);
    }

    // Anula la velocidad hacia la superficie: desliza en vez de rebotar
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float haciaSuperficie = Vector3.Dot(velocidad, hit.normal);
        if (haciaSuperficie < 0f) velocidad -= hit.normal * haciaSuperficie;
    }
}
