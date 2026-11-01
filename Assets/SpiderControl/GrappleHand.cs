using UnityEngine;

/// <summary>
/// Gancho de una mano (un componente por HandAnchor).
/// Inactivo -> Disparando -> Enganchado (tira mientras se mantiene el gatillo) -> Retrayendo.
/// Repartido en: GrappleHand (entrada y estados), .Fisica, .Haptica y .Visual.
/// </summary>
public partial class GrappleHand : MonoBehaviour
{
    public enum Estado { Inactivo, Disparando, Enganchado, Retrayendo }

    // Por debajo de esta distancia (m) las direcciones dejan de ser fiables
    const float DistanciaMinima = 0.01f;

    [Header("Mano")]
    [SerializeField] bool manoIzquierda;
    [Tooltip("Salida de la cuerda en coordenadas locales de la mano (m) cuando no hay Punto Salida.")]
    [SerializeField] Vector3 offsetSalida = new Vector3(0f, 0f, 0.06f);
    [Tooltip("Punto del que sale la cuerda (p. ej. la boca de un arma). Si está vacío se usa Offset Salida.")]
    [SerializeField] Transform puntoSalida;
    [Tooltip("Rotación (grados) aplicada a la dirección de apuntado.")]
    [SerializeField] Vector3 correccionApuntado = Vector3.zero;

    [Header("Puntería")]
    [SerializeField] LayerMask capasAgarrables = Physics.DefaultRaycastLayers;
    [Tooltip("Alcance de la cuerda (m).")]
    [SerializeField] float distanciaMaxima = 35f;
    [Tooltip("Radio (m) del spherecast: permite enganchar aunque no se apunte exactamente.")]
    [SerializeField] float radioAyuda = 0.3f;

    [Header("Entrada")]
    [Tooltip("Presión del gatillo (0..1) a partir de la cual se dispara.")]
    [SerializeField, Range(0.1f, 1f)] float umbralPulsar = 0.6f;
    [Tooltip("Presión del gatillo (0..1) por debajo de la cual se suelta. Más baja que Umbral Pulsar para que no parpadee.")]
    [SerializeField, Range(0.05f, 0.9f)] float umbralSoltar = 0.35f;

    [Header("Bloqueo del disparo")]
    [SerializeField] GrappleCondicion[] condiciones;
    [Tooltip("Retraer la cuerda si se bloquea estando lanzada o enganchada.")]
    [SerializeField] bool soltarSiSeBloquea = true;

    [Header("Energía")]
    [Tooltip("Debe implementar IGrappleEnergia. Si está vacío se busca en los padres.")]
    [SerializeField] MonoBehaviour fuenteEnergia;

    static readonly RaycastHit[] bufer = new RaycastHit[16];

    GrappleMotor motor;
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

        // La retracción termina cuando la cuerda ya no se ve y el tirón se ha apagado del todo
        if (estado == Estado.Retrayendo && fraccion <= 0f && rampa <= 0f) estado = Estado.Inactivo;
    }

    void LeerGatillo()
    {
        gatillo = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, mano);

        if (!gatilloPulsado && gatillo >= umbralPulsar)
        {
            // La pulsación se consume aunque esté bloqueado, para no disparar al desbloquearse
            gatilloPulsado = true;
            if (PuedeDisparar()) Disparar();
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
            bool empiezaDentro = impacto.distance <= 0.001f; // el spherecast ya tocaba ese collider al salir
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
                // La punta avanza a velocidad constante, sea cual sea la distancia al destino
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
