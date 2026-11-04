using UnityEngine;

/// <summary>
/// Movimiento del jugador. Solo traslada la cámara, nunca la rota.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class GrappleMotor : MonoBehaviour
{
    // Rango de altura (m) de la cápsula
    const float AlturaMinima = 0.8f, AlturaMaxima = 2.2f;
    // Zona muerta del joystick (0..1)
    const float ZonaMuertaJoystick = 0.2f;
    // Velocidad hacia abajo (m/s) para que isGrounded sea fiable
    const float VelocidadPegadoSuelo = -1f;

    [Header("Referencias")]
    [SerializeField] Transform cabeza; // CenterEyeAnchor

    [Header("Física")]
    [Tooltip("Gravedad (m/s²).")]
    [SerializeField] float gravedad = 14f;
    [Tooltip("Multiplicador de gravedad enganchado.")]
    [SerializeField, Range(0f, 1f)] float factorGravedadEnganchado = 0.35f;
    [Tooltip("Tiempo (s) en cambiar de gravedad.")]
    [SerializeField] float tiempoCambioGravedad = 0.35f;
    [Tooltip("Multiplicador de gravedad en la cima de un salto.")]
    [SerializeField, Range(0.2f, 1f)] float factorGravedadCima = 0.6f;
    [Tooltip("Velocidad vertical (m/s) considerada cima.")]
    [SerializeField] float velocidadCima = 2.5f;
    [Tooltip("Velocidad máxima de caída (m/s).")]
    [SerializeField] float velocidadCaidaMaxima = 18f;
    [Tooltip("Velocidad máxima (m/s).")]
    [SerializeField] float velocidadMaxima = 26f;
    [Tooltip("Aceleración máxima (m/s²) sumando ambas manos.")]
    [SerializeField] float aceleracionMaxima = 45f;
    [Tooltip("Velocidad perdida por segundo en el aire.")]
    [SerializeField] float arrastreAire = 0.12f;
    [Tooltip("Variación (m/s) del tope de velocidad por segundo.")]
    [SerializeField] float tasaTopeVelocidad = 15f;

    [Header("Joystick izquierdo")]
    [SerializeField] bool usarJoystick = true;
    [Tooltip("Velocidad al caminar (m/s).")]
    [SerializeField] float velocidadCaminar = 3.2f;
    [Tooltip("Aceleración en el suelo (m/s²).")]
    [SerializeField] float aceleracionSuelo = 20f;
    [Tooltip("Aceleración en el aire (m/s²).")]
    [SerializeField] float controlAereo = 5f;

    [Header("Aceleración percibida")]
    [Tooltip("Tiempo (s) de suavizado de la aceleración.")]
    [SerializeField] float suavizadoAceleracion = 0.15f;

    [Header("Escalada")]
    [Tooltip("Multiplicador de gravedad tras impulsarse hacia arriba desde una pared.")]
    [SerializeField, Range(0f, 1f)] float factorGravedadImpulso = 0.3f;
    [Tooltip("Tiempo (s) con la gravedad reducida.")]
    [SerializeField] float tiempoIngravidez = 0.4f;

    CharacterController cc;
    GrappleHand[] manos;
    EscaladaMano[] escaladas;
    Vector3 velocidad;
    float topeVelocidad;
    Vector3 posInicio;
    float factorGravedad = 1f;
    Vector3 velocidadRealAnterior;
    Vector3 aceleracionPercibida;
    EscaladaMano manoEscalando; // la última mano que se agarró manda
    float ingravidezHasta;

    public Vector3 Velocidad => velocidad;
    public bool Escalando => manoEscalando != null;

    public void EmpezarEscalada(EscaladaMano mano)
    {
        manoEscalando = mano;
        velocidad = Vector3.zero;
        ingravidezHasta = 0f;
        // Las cuerdas no tiran en la pared: se recogen
        foreach (var gancho in manos) gancho.ForzarSoltar();
    }

    /// <summary>Sale con el impulso; hacia arriba, con gravedad reducida un momento.</summary>
    public void TerminarEscalada(EscaladaMano mano, Vector3 impulso)
    {
        if (manoEscalando != mano) return;
        manoEscalando = null;
        velocidad = impulso;
        if (impulso.y <= 0f) return;
        factorGravedad = factorGravedadImpulso;
        ingravidezHasta = Time.time + tiempoIngravidez;
    }

    public float VelocidadNormalizada => Mathf.Clamp01(velocidad.magnitude / Mathf.Max(topeVelocidad, 0.01f));
    public Vector3 CentroCuerpo => cc.bounds.center;
    /// <summary>Aceleración real suavizada (m/s²).</summary>
    public Vector3 AceleracionPercibida => aceleracionPercibida;

    /// <summary>Vuelve al punto de inicio.</summary>
    public void Reaparecer()
    {
        foreach (var mano in manos) mano.Cancelar();
        foreach (var mano in escaladas) mano.Cancelar();
        manoEscalando = null;
        ingravidezHasta = 0f;
        velocidad = Vector3.zero;
        topeVelocidad = velocidadMaxima;
        velocidadRealAnterior = Vector3.zero;
        aceleracionPercibida = Vector3.zero;

        // El CharacterController ignora la posición mientras está activo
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
        escaladas = GetComponentsInChildren<EscaladaMano>(true);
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

        // Escalada: sin gravedad ni ganchos, el cuerpo sigue a la mano agarrada
        if (manoEscalando != null)
        {
            velocidad = Vector3.zero;
            cc.Move(manoEscalando.ConsumirDesplazamiento(dt));
            MedirAceleracion(dt);
            return;
        }

        Vector3 centro = CentroCuerpo;

        // Tirón de los ganchos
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

        // Gravedad gradual, reducida en la cima
        bool apoyado = cc.isGrounded && !tirando;
        float factorObjetivo = tirando ? factorGravedadEnganchado : 1f;
        if (Time.time < ingravidezHasta) factorObjetivo = Mathf.Min(factorObjetivo, factorGravedadImpulso);
        factorGravedad = Mathf.MoveTowards(factorGravedad, factorObjetivo, dt / Mathf.Max(tiempoCambioGravedad, 0.01f));
        if (apoyado && nuevaVelocidad.y <= 0f) nuevaVelocidad.y = VelocidadPegadoSuelo;
        else
        {
            float cima = Mathf.Lerp(factorGravedadCima, 1f, Mathf.Abs(nuevaVelocidad.y) / Mathf.Max(velocidadCima, 0.01f));
            nuevaVelocidad += Vector3.down * (gravedad * factorGravedad * cima * dt);
            nuevaVelocidad.y = Mathf.Max(nuevaVelocidad.y, -velocidadCaidaMaxima);
        }

        // Joystick, también frena en el suelo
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

        // Cuerda tensa
        Vector3 correccion = Vector3.zero;
        foreach (var mano in manos)
        {
            mano.AplicarCuerdaTensa(centro, ref nuevaVelocidad, dt, out Vector3 correccionMano);
            correccion += correccionMano;
        }

        velocidad = Vector3.ClampMagnitude(nuevaVelocidad, topeVelocidad);
        cc.Move(velocidad * dt + correccion);
        MedirAceleracion(dt);
    }

    // Aceleración real (tras colisiones)
    void MedirAceleracion(float dt)
    {
        Vector3 velocidadReal = cc.velocity;
        Vector3 aceleracionReal = (velocidadReal - velocidadRealAnterior) / dt;
        velocidadRealAnterior = velocidadReal;
        float suavizado = 1f - Mathf.Exp(-dt / Mathf.Max(suavizadoAceleracion, 0.01f));
        aceleracionPercibida = Vector3.Lerp(aceleracionPercibida, aceleracionReal, suavizado);
    }

    // Alinea la cápsula con la cabeza
    void AjustarCapsula()
    {
        Vector3 cabezaLocal = transform.InverseTransformPoint(cabeza.position);
        float altura = Mathf.Clamp(cabezaLocal.y, AlturaMinima, AlturaMaxima);
        cc.height = altura;
        cc.center = new Vector3(cabezaLocal.x, altura * 0.5f, cabezaLocal.z);
    }

    // Dirección de caminar según la cabeza
    Vector3 LeerJoystick()
    {
        Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, OVRInput.Controller.LTouch);
        if (stick.sqrMagnitude < ZonaMuertaJoystick * ZonaMuertaJoystick) return Vector3.zero;
        return Quaternion.Euler(0f, cabeza.eulerAngles.y, 0f) * new Vector3(stick.x, 0f, stick.y);
    }

    // Desliza en vez de rebotar
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        float haciaSuperficie = Vector3.Dot(velocidad, hit.normal);
        if (haciaSuperficie < 0f) velocidad -= hit.normal * haciaSuperficie;
    }
}
