using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

/// <summary>
/// Viñeta de confort: reduce el campo de visión periférico con la velocidad y el giro de cabeza
/// para disminuir el mareo. Controla la Tunneling Vignette por defecto del XR Interaction Toolkit
/// actuando como proveedor propio (el GrappleMotor no es un LocomotionProvider).
/// </summary>
public class ComfortVignette : MonoBehaviour, ITunnelingVignetteProvider
{
    [Header("Referencias")]
    [SerializeField] GrappleMotor motor;
    [SerializeField] Transform cabeza; // CenterEyeAnchor
    [Tooltip("Controlador de la viñeta. Si está vacío se busca en los hijos o se instancia el prefab.")]
    [SerializeField] TunnelingVignetteController controlador;
    [Tooltip("Prefab TunnelingVignette del sample Starter Assets del XRI. Se instancia bajo la cabeza si no hay controlador.")]
    [SerializeField] TunnelingVignetteController prefabViñeta;

    [Header("Activación por velocidad (m/s)")]
    [SerializeField] float velocidadInicio = 4f;
    [SerializeField] float velocidadMaximoEfecto = 20f;

    [Header("Activación por giro de cabeza (grados/s)")]
    [SerializeField] bool usarGiroCabeza = true;
    [SerializeField] float giroInicio = 40f;
    [SerializeField] float giroMaximoEfecto = 180f;

    [Header("Apertura")]
    [Tooltip("Apertura con efecto máximo (1 = sin viñeta).")]
    [SerializeField, Range(0f, 1f)] float aperturaCerrada = 0.4f;
    [SerializeField, Range(0f, 1f)] float intensidadMaxima = 0.4f;
    [SerializeField] float tiempoCierre = 0.12f;
    [SerializeField] float tiempoApertura = 0.5f;

    [Header("Aspecto")]
    [SerializeField, Range(0f, 1f)] float difuminado = 0.25f;
    [SerializeField] Color color = Color.black;

    readonly VignetteParameters parametros = new VignetteParameters();

    float intensidad;
    float velIntensidad;
    Quaternion rotPrevia;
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

        // Los tiempos de transición los gestionamos aquí; el controlador aplica la apertura tal cual.
        parametros.apertureSize = 1f;
        parametros.easeInTime = 0f;
        parametros.easeOutTime = 0f;
        parametros.easeOutDelayTime = 0f;
        parametros.easeInTimeLock = false;

        rotPrevia = cabeza.rotation;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float vel = motor.Velocidad.magnitude;
        float porVelocidad = Mathf.InverseLerp(velocidadInicio, velocidadMaximoEfecto, vel);

        // El giro solo cuenta si el jugador se está desplazando
        float porGiro = 0f;
        if (usarGiroCabeza)
        {
            float giro = Quaternion.Angle(rotPrevia, cabeza.rotation) / dt;
            float moviendose = Mathf.Clamp01(vel / Mathf.Max(velocidadInicio, 0.01f));
            porGiro = Mathf.InverseLerp(giroInicio, giroMaximoEfecto, giro) * moviendose;
        }
        rotPrevia = cabeza.rotation;

        float objetivo = Mathf.Clamp01(Mathf.Max(porVelocidad, porGiro)) * intensidadMaxima;

        // Cierre rápido, apertura lenta
        float tiempo = objetivo > intensidad ? tiempoCierre : tiempoApertura;
        intensidad = Mathf.SmoothDamp(intensidad, objetivo, ref velIntensidad, tiempo);

        parametros.apertureSize = Mathf.Lerp(1f, aperturaCerrada, Mathf.SmoothStep(0f, 1f, intensidad));
        parametros.featheringEffect = difuminado;
        parametros.vignetteColor = color;
        parametros.vignetteColorBlend = color;

        bool visible = intensidad > 0.01f;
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
