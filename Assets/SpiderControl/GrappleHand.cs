using UnityEngine;

/// <summary>
/// Gancho de una mano: Inactivo -> Disparando -> Enganchado -> Retrayendo.
/// </summary>
public partial class GrappleHand : MonoBehaviour
{
    public enum Estado { Inactivo, Disparando, Enganchado, Retrayendo }

    // Distancia (m) mínima para direcciones fiables
    const float DistanciaMinima = 0.01f;

    [Header("Mano")]
    [SerializeField] bool manoIzquierda;
    [Tooltip("Salida local de la cuerda (m) sin Punto Salida.")]
    [SerializeField] Vector3 offsetSalida = new Vector3(0f, 0f, 0.06f);
    [Tooltip("Punto del que sale la cuerda. Opcional.")]
    [SerializeField] Transform puntoSalida;
    [Tooltip("Rotación (grados) del apuntado.")]
    [SerializeField] Vector3 correccionApuntado = Vector3.zero;

    [Header("Puntería")]
    [SerializeField] LayerMask capasAgarrables = Physics.DefaultRaycastLayers;
    [Tooltip("Alcance de la cuerda (m).")]
    [SerializeField] float distanciaMaxima = 35f;
    [Tooltip("Radio (m) del spherecast.")]
    [SerializeField] float radioAyuda = 0.3f;

    [Header("Entrada")]
    [Tooltip("Presión del gatillo (0..1) para disparar.")]
    [SerializeField, Range(0.1f, 1f)] float umbralPulsar = 0.6f;
    [Tooltip("Presión del gatillo (0..1) para soltar.")]
    [SerializeField, Range(0.05f, 0.9f)] float umbralSoltar = 0.35f;

    [Header("Bloqueo del disparo")]
    [SerializeField] GrappleCondicion[] condiciones;
    [Tooltip("Retraer la cuerda al bloquearse.")]
    [SerializeField] bool soltarSiSeBloquea = true;

    [Header("Energía")]
    [Tooltip("Debe implementar IGrappleEnergia. Opcional.")]
    [SerializeField] MonoBehaviour fuenteEnergia;

    static readonly RaycastHit[] bufer = new RaycastHit[16];

    GrappleMotor motor;
    EscaladaMano escalada;
    OVRInput.Controller mano;
    Estado estado;
    bool gatilloPulsado;
    float gatillo;
    float fraccion;         // parte visible de la cuerda (0..1)
    bool huboImpacto;
    Transform objetivo;     // permite engancharse a objetos móviles
    Vector3 puntoLocal;
    Vector3 destinoMundo;
    float tiempoEnganchado;

    public Estado EstadoActual => estado;
    public bool EstaEnganchado => estado == Estado.Enganchado;
    public bool TieneArma => puntoSalida != null;
    public bool EsManoIzquierda => manoIzquierda;
    public bool DisparoHabilitado { get; set; } = true;
    public IGrappleEnergia Energia { get; set; }
    public float DistanciaMaxima { get => distanciaMaxima; set => distanciaMaxima = Mathf.Max(1f, value); }

    public bool PuedeDisparar() => CondicionesPermiten() && (Energia == null || Energia.PuedeDisparar(this));

    public void ForzarSoltar() => Retraer();

    /// <summary>Suelta al instante, sin animación de retracción ni rampa de salida.</summary>
    public void Cancelar()
    {
        Retraer();
        estado = Estado.Inactivo;
        rampa = fraccion = 0f;
    }

    bool Lanzada => estado == Estado.Disparando || estado == Estado.Enganchado;
    Vector3 Origen => puntoSalida != null ? puntoSalida.position : transform.TransformPoint(offsetSalida);
    Vector3 Direccion => transform.rotation * Quaternion.Euler(correccionApuntado) * Vector3.forward;
    Vector3 Destino => objetivo != null ? objetivo.TransformPoint(puntoLocal) : destinoMundo;

    void Reset() => manoIzquierda = name.ToLowerInvariant().Contains("left");

    void OnValidate()
    {
        if (fuenteEnergia == null || fuenteEnergia is IGrappleEnergia) return;
        Debug.LogWarning("GrappleHand: el componente asignado a 'Fuente Energia' no implementa IGrappleEnergia.", this);
        fuenteEnergia = null;
    }

    void Awake()
    {
        mano = manoIzquierda ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        motor = GetComponentInParent<GrappleMotor>();
        escalada = GetComponent<EscaladaMano>();
        Energia = fuenteEnergia != null ? fuenteEnergia as IGrappleEnergia : GetComponentInParent<IGrappleEnergia>();

        if (motor == null) Debug.LogError("GrappleHand: no hay un GrappleMotor en los padres de este objeto.");
        if (fuenteEnergia != null && Energia == null) Debug.LogError("GrappleHand: '" + fuenteEnergia.name + "' no implementa IGrappleEnergia.");
        CrearVisual();
    }

    void Update()
    {
        if (motor == null) return;
        float dt = Time.deltaTime;

        LeerGatillo();
        ActualizarEstado(dt);
        ActualizarTiron(dt);
        ActualizarVibracion();

        // Termina sin cuerda visible ni tirón
        if (estado == Estado.Retrayendo && fraccion <= 0f && rampa <= 0f) estado = Estado.Inactivo;
    }

    void LeerGatillo()
    {
        gatillo = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, mano);

        // Escalando, la mano de la pared no dispara y la otra espera a que te sueltes
        bool enPared = escalada != null && escalada.Agarrado;
        if (!gatilloPulsado && gatillo >= umbralPulsar && (enPared || !motor.Escalando))
        {
            // Se consume aunque esté bloqueado
            gatilloPulsado = true;
            if (!enPared && PuedeDisparar()) Disparar();
        }
        else if (gatilloPulsado && gatillo <= umbralSoltar)
        {
            gatilloPulsado = false;
            Retraer();
        }

        if (Lanzada && soltarSiSeBloquea && !CondicionesPermiten()) Retraer();
    }

    bool CondicionesPermiten()
    {
        if (!DisparoHabilitado) return false;
        if (condiciones != null)
            foreach (var condicion in condiciones)
                if (condicion != null && condicion.isActiveAndEnabled && !condicion.PermiteDisparar(this)) return false;
        return true;
    }

    void Disparar()
    {
        if (Lanzada) return;

        Vector3 origen = Origen, direccion = Direccion;
        huboImpacto = BuscarImpacto(origen, direccion, out RaycastHit impacto);
        objetivo = huboImpacto ? impacto.collider.transform : null;
        destinoMundo = huboImpacto ? impacto.point : origen + direccion * distanciaMaxima;
        if (huboImpacto) puntoLocal = objetivo.InverseTransformPoint(impacto.point);

        estado = Estado.Disparando;
        fraccion = 0f;
        PulsoDisparo();
        Energia?.AlDisparar(this);
    }

    void Enganchar()
    {
        estado = Estado.Enganchado;
        tiempoEnganchado = 0f;
        IniciarTiron();
        PulsoEnganche();
        pulsoVisual = 1f;
    }

    void Retraer()
    {
        if (!Lanzada) return;
        estado = Estado.Retrayendo;
        Energia?.AlSoltar(this);
    }

    // El impacto más cercano que no sea el propio jugador
    bool BuscarImpacto(Vector3 origen, Vector3 direccion, out RaycastHit mejor)
    {
        mejor = default;
        mejor.distance = float.MaxValue;

        int numImpactos = Physics.SphereCastNonAlloc(origen, radioAyuda, direccion, bufer, distanciaMaxima, capasAgarrables, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < numImpactos; i++)
        {
            RaycastHit impacto = bufer[i];
            bool empiezaDentro = impacto.distance <= 0.001f; // ya tocaba al salir
            bool esJugador = impacto.collider.transform.IsChildOf(motor.transform);
            if (!empiezaDentro && !esJugador && impacto.distance < mejor.distance) mejor = impacto;
        }
        return mejor.distance < float.MaxValue;
    }

    void ActualizarEstado(float dt)
    {
        switch (estado)
        {
            case Estado.Disparando:
                // La punta avanza a velocidad constante
                fraccion += velocidadDisparo * dt / Mathf.Max(Vector3.Distance(Origen, Destino), DistanciaMinima);
                if (fraccion < 1f) break;
                fraccion = 1f;
                if (huboImpacto) Enganchar(); else Retraer();
                break;

            case Estado.Enganchado:
                tiempoEnganchado += dt;
                bool objetivoDestruido = objetivo == null;
                bool llegoAlAncla = soltarAlLlegar && Vector3.Distance(motor.CentroCuerpo, Destino) < distanciaSoltar;
                if (objetivoDestruido || llegoAlAncla) Retraer();
                break;

            case Estado.Retrayendo:
                fraccion = Mathf.Max(0f, fraccion - dt / tiempoRetraccion);
                break;
        }
    }
}
