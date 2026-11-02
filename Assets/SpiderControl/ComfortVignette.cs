using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

/// <summary>
/// Viñeta de confort según la aceleración, la velocidad y el giro de cabeza.
/// </summary>
public class ComfortVignette : MonoBehaviour, ITunnelingVignetteProvider
{
    // Intensidad por debajo de la cual se desactiva
    const float IntensidadVisible = 0.01f;

    [Header("Referencias")]
    [SerializeField] GrappleMotor motor;
    [SerializeField] Transform cabeza; // CenterEyeAnchor
    [Tooltip("Si está vacío se busca en los hijos o se instancia el prefab.")]
    [SerializeField] TunnelingVignetteController controlador;
    [Tooltip("Prefab TunnelingVignette del XRI.")]
    [SerializeField] TunnelingVignetteController prefabViñeta;

    [Header("Activación por aceleración (m/s²)")]
    [Tooltip("Parte del efecto que aporta la aceleración. Solo cuenta en movimiento.")]
    [SerializeField, Range(0f, 1f)] float aporteAceleracion = 0.8f;
    [Tooltip("Aceleración a la que empieza a cerrarse. Por encima de la caída libre (gravedad × Peso Vertical).")]
    [SerializeField] float aceleracionInicio = 22f;
    [Tooltip("Aceleración a la que llega al efecto máximo.")]
    [SerializeField] float aceleracionMaximoEfecto = 60f;
    [Tooltip("Peso de la aceleración vertical frente a la horizontal.")]
    [SerializeField] float pesoVertical = 1.3f;

    [Header("Activación por velocidad (m/s)")]
    [Tooltip("Parte del efecto que aporta la velocidad.")]
    [SerializeField, Range(0f, 1f)] float aporteVelocidad = 0.4f;
    [Tooltip("Velocidad a la que empieza a cerrarse.")]
    [SerializeField] float velocidadInicio = 4f;
    [Tooltip("Velocidad a la que llega al efecto máximo.")]
    [SerializeField] float velocidadMaximoEfecto = 20f;

    [Header("Activación por giro de cabeza (grados/s)")]
    [Tooltip("Solo cuenta mientras el jugador se desplaza.")]
    [SerializeField] bool usarGiroCabeza = true;
    [SerializeField] float giroInicio = 40f;
    [SerializeField] float giroMaximoEfecto = 180f;

    [Header("Apertura")]
    [Tooltip("Apertura con efecto máximo (1 = sin viñeta).")]
    [SerializeField, Range(0f, 1f)] float aperturaCerrada = 0.4f;
    [Tooltip("Efecto máximo aplicado (1 = hasta Apertura Cerrada).")]
    [SerializeField, Range(0f, 1f)] float intensidadMaxima = 0.3f;
    [Tooltip("Tiempo (s) en cerrarse.")]
    [SerializeField] float tiempoCierre = 0.12f;
    [Tooltip("Tiempo (s) en abrirse.")]
    [SerializeField] float tiempoApertura = 0.5f;

    [Header("Aspecto")]
    [Tooltip("Suavidad del borde (0 = borde nítido).")]
    [SerializeField, Range(0f, 1f)] float difuminado = 0.25f;
    [SerializeField] Color color = Color.black;

    readonly VignetteParameters parametros = new VignetteParameters();

    float intensidad;
    float velocidadIntensidad; // estado de SmoothDamp
    Quaternion rotacionAnterior;
    bool activa;

    public VignetteParameters vignetteParameters => parametros;

    void Start()
    {
        if (motor == null) motor = GetComponentInParent<GrappleMotor>();
        if (cabeza == null)
        {
            var rig = GetComponentInChildren<OVRCameraRig>();
            if (rig != null) cabeza = rig.centerEyeAnchor;
        }
        if (controlador == null) controlador = GetComponentInChildren<TunnelingVignetteController>();
        if (controlador == null && prefabViñeta != null && cabeza != null)
        {
            controlador = Instantiate(prefabViñeta, cabeza, false);
            controlador.gameObject.layer = cabeza.gameObject.layer;
        }

        if (motor == null || cabeza == null || controlador == null)
        {
            Debug.LogError("ComfortVignette: falta GrappleMotor, la cabeza (CenterEyeAnchor) o el TunnelingVignetteController.");
            enabled = false;
            return;
        }

        // Las transiciones se gestionan aquí
        parametros.apertureSize = 1f;
        parametros.easeInTime = 0f;
        parametros.easeOutTime = 0f;
        parametros.easeOutDelayTime = 0f;
        parametros.easeInTimeLock = false;

        rotacionAnterior = cabeza.localRotation;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float velocidad = motor.Velocidad.magnitude;
        float porVelocidad = Mathf.InverseLerp(velocidadInicio, velocidadMaximoEfecto, velocidad) * aporteVelocidad;

        // La aceleración y el giro solo cuentan en movimiento: al aterrizar ya no hay nada que tapar
        float moviendose = Mathf.Clamp01(velocidad / Mathf.Max(velocidadInicio, 0.01f));

        Vector3 aceleracion = motor.AceleracionPercibida;
        float aceleracionPonderada = new Vector2(aceleracion.x, aceleracion.z).magnitude + Mathf.Abs(aceleracion.y) * pesoVertical;
        float porAceleracion = Mathf.InverseLerp(aceleracionInicio, aceleracionMaximoEfecto, aceleracionPonderada) * aporteAceleracion * moviendose;

        float porGiro = 0f;
        if (usarGiroCabeza)
        {
            float gradosPorSegundo = Quaternion.Angle(rotacionAnterior, cabeza.localRotation) / dt;
            porGiro = Mathf.InverseLerp(giroInicio, giroMaximoEfecto, gradosPorSegundo) * moviendose;
        }
        rotacionAnterior = cabeza.localRotation;

        float objetivo = Mathf.Clamp01(Mathf.Max(porAceleracion, porVelocidad, porGiro)) * intensidadMaxima;

        // Cierre rápido, apertura lenta
        float tiempo = objetivo > intensidad ? tiempoCierre : tiempoApertura;
        intensidad = Mathf.SmoothDamp(intensidad, objetivo, ref velocidadIntensidad, tiempo);

        // Suaviza el principio y el final del cierre
        parametros.apertureSize = Mathf.Lerp(1f, aperturaCerrada, Mathf.SmoothStep(0f, 1f, intensidad));
        parametros.featheringEffect = difuminado;
        parametros.vignetteColor = color;
        parametros.vignetteColorBlend = color;

        bool visible = intensidad > IntensidadVisible;
        if (visible != activa)
        {
            activa = visible;
            if (visible) controlador.BeginTunnelingVignette(this);
            else controlador.EndTunnelingVignette(this);
        }
    }

    void OnDisable()
    {
        if (activa && controlador != null) controlador.EndTunnelingVignette(this);
        activa = false;
    }
}
