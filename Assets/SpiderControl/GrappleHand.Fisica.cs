using UnityEngine;

/// <summary>Tirón y cuerda tensa del gancho. GrappleMotor llama a CalcularAceleracion y AplicarCuerdaTensa.</summary>
public partial class GrappleHand
{
    // Parte del exceso de longitud de la cuerda que se corrige por segundo (1/s)
    const float VelocidadCorreccionCuerda = 8f;

    [Header("Tirón")]
    [Tooltip("Aceleración del tirón (m/s²) con el gatillo a intensidad normal.")]
    [SerializeField] float aceleracionTiron = 40f;
    [Tooltip("Tiempo (s) hasta alcanzar la fuerza máxima al engancharse.")]
    [SerializeField] float tiempoRampaEntrada = 0.30f;
    [Tooltip("Tiempo (s) que tarda el tirón en apagarse al soltar.")]
    [SerializeField] float tiempoRampaSalida = 0.25f;
    [Tooltip("Multiplicador de la aceleración hacia arriba (1 = sin atenuar).")]
    [SerializeField, Range(0.2f, 1f)] float multiplicadorVertical = 0.8f;
    [Tooltip("Distancia al ancla (m) a partir de la cual el tirón empieza a reducirse.")]
    [SerializeField] float distanciaFrenado = 7f;
    [Tooltip("Distancia al ancla (m) en la que el tirón llega a 0 y, con Soltar Al Llegar, se suelta.")]
    [SerializeField] float distanciaSoltar = 2.2f;
    [SerializeField] bool soltarAlLlegar = true;
    [Tooltip("Rapidez (1/s) con la que la dirección del tirón sigue al ancla. Más alto = cambios más bruscos.")]
    [SerializeField] float giroDireccion = 10f;

    [Header("Intensidad del gatillo")]
    [SerializeField] bool intensidadPorGatillo = true;
    [Tooltip("Multiplicador del tirón con el gatillo justo por encima de Umbral Soltar.")]
    [SerializeField] float factorMinimo = 0.6f;
    [Tooltip("Multiplicador del tirón con el gatillo a fondo.")]
    [SerializeField] float factorMaximo = 1.6f;
    [Tooltip("Variación máxima del multiplicador por segundo, para evitar cambios bruscos.")]
    [SerializeField] float velocidadCambioFactor = 3f;

    [Header("Cuerda tensa")]
    [SerializeField] bool cuerdaTensa = true;
    [Tooltip("0 = cuerda elástica, 1 = cuerda rígida.")]
    [SerializeField, Range(0f, 1f)] float rigidezCuerda = 0.85f;

    float factorTiron = 1f;
    float rampa;                // intensidad del tirón (0..1)
    float longitudCuerda;
    Vector3 direccionSuavizada; // dirección del tirón, que sigue al ancla con retraso

    public float FactorTiron => factorTiron;

    // También durante Retrayendo, para que el tirón se apague suavemente al soltar
    public bool AplicaFuerza => huboImpacto && rampa > 0f && (estado == Estado.Enganchado || estado == Estado.Retrayendo);

    void IniciarTiron()
    {
        Vector3 haciaAncla = Destino - motor.CentroCuerpo;
        longitudCuerda = haciaAncla.magnitude;
        if (rampa <= 0.001f) direccionSuavizada = haciaAncla.normalized; // si no venía de otro tirón, sin retraso
        factorTiron = FactorObjetivo();
    }

    void ActualizarTiron(float dt)
    {
        // Sin energía la cuerda sigue enganchada, pero deja de tirar
        bool tirando = estado == Estado.Enganchado && (Energia == null || Energia.PuedeMantener(this));
        float tiempoRampa = Mathf.Max(tirando ? tiempoRampaEntrada : tiempoRampaSalida, 0.01f);
        rampa = Mathf.MoveTowards(rampa, tirando ? 1f : 0f, dt / tiempoRampa);
        if (!tirando) return;

        factorTiron = Mathf.MoveTowards(factorTiron, FactorObjetivo(), velocidadCambioFactor * dt);
        Energia?.AlTirar(this, factorTiron * rampa, dt);
    }

    // Lleva la presión del gatillo (de Umbral Soltar a 1) al rango Factor Minimo..Factor Maximo
    float FactorObjetivo() =>
        intensidadPorGatillo ? Mathf.Lerp(factorMinimo, factorMaximo, Mathf.InverseLerp(umbralSoltar, 1f, gatillo)) : 1f;

    public Vector3 CalcularAceleracion(Vector3 centro, float dt)
    {
        Vector3 haciaAncla = Destino - centro;
        float distancia = haciaAncla.magnitude;
        if (distancia < DistanciaMinima) return Vector3.zero;

        // Suavizado exponencial: el resultado es independiente del framerate.
        float suavizado = 1f - Mathf.Exp(-giroDireccion * dt);
        direccionSuavizada = Vector3.Slerp(direccionSuavizada, haciaAncla / distancia, suavizado).normalized;

        float entrada = Mathf.SmoothStep(0f, 1f, rampa);
        // 0 a Distancia Soltar del ancla, 1 a partir de Distancia Frenado
        float lejania = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(distanciaSoltar, distanciaFrenado, distancia));

        Vector3 aceleracion = direccionSuavizada * (aceleracionTiron * factorTiron * entrada * lejania);
        if (aceleracion.y > 0f) aceleracion.y *= multiplicadorVertical;
        return aceleracion;
    }

    /// <summary>Cuerda inextensible: anula la velocidad radial hacia fuera (péndulo) y corrige el exceso de longitud.</summary>
    public void AplicarCuerdaTensa(Vector3 centro, ref Vector3 velocidad, float dt, out Vector3 correccion)
    {
        correccion = Vector3.zero;
        if (!cuerdaTensa || estado != Estado.Enganchado) return;

        Vector3 haciaAncla = Destino - centro;
        float distancia = haciaAncla.magnitude;
        if (distancia < DistanciaMinima) return;
        longitudCuerda = Mathf.Min(longitudCuerda, distancia); // solo se acorta
        if (distancia <= longitudCuerda) return;

        Vector3 direccionCuerda = haciaAncla / distancia;
        float velocidadRadial = Vector3.Dot(velocidad, direccionCuerda); // negativa = alejándose del ancla
        if (velocidadRadial < 0f) velocidad -= direccionCuerda * (velocidadRadial * rigidezCuerda);

        float exceso = distancia - longitudCuerda;
        correccion = direccionCuerda * (exceso * Mathf.Min(1f, dt * VelocidadCorreccionCuerda));
    }
}
