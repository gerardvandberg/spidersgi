using UnityEngine;

/// <summary>Tirón y cuerda tensa del gancho. GrappleMotor llama a CalcularAceleracion y AplicarCuerdaTensa.</summary>
public partial class GrappleHand
{
    [Header("Tirón")]
    [SerializeField] float aceleracionTiron = 40f;
    [Tooltip("Tiempo hasta la fuerza máxima.")]
    [SerializeField] float tiempoRampaEntrada = 0.30f;
    [SerializeField] float tiempoRampaSalida = 0.25f;
    [Tooltip("Atenuación de la aceleración vertical hacia arriba.")]
    [SerializeField, Range(0.2f, 1f)] float multiplicadorVertical = 0.8f;
    [SerializeField] float distanciaFrenado = 7f;
    [SerializeField] float distanciaSoltar = 2.2f;
    [SerializeField] bool soltarAlLlegar = true;
    [SerializeField] float giroDireccion = 10f;

    [Header("Intensidad del gatillo")]
    [SerializeField] bool intensidadPorGatillo = true;
    [SerializeField] float factorMinimo = 0.6f;
    [SerializeField] float factorMaximo = 1.6f;
    [SerializeField] float velocidadCambioFactor = 3f;

    [Header("Cuerda tensa")]
    [SerializeField] bool cuerdaTensa = true;
    [SerializeField, Range(0f, 1f)] float rigidezCuerda = 0.85f;

    float factorTiron = 1f;
    float rampa;            // intensidad del tirón (0..1)
    float longitudCuerda;
    Vector3 dirSuave;

    public float FactorTiron => factorTiron;
    public bool AplicaFuerza => huboImpacto && rampa > 0f && (estado == Estado.Enganchado || estado == Estado.Retrayendo);

    void IniciarTiron()
    {
        Vector3 haciaAncla = Destino - motor.CentroCuerpo;
        longitudCuerda = haciaAncla.magnitude;
        if (rampa <= 0.001f) dirSuave = haciaAncla.normalized;
        factorTiron = FactorObjetivo();
    }

    void ActualizarTiron(float dt)
    {
        bool tirando = estado == Estado.Enganchado;
        rampa = Mathf.MoveTowards(rampa, tirando ? 1f : 0f, dt / Mathf.Max(tirando ? tiempoRampaEntrada : tiempoRampaSalida, 0.01f));
        if (!tirando) return;
        factorTiron = Mathf.MoveTowards(factorTiron, FactorObjetivo(), velocidadCambioFactor * dt);
        Energia?.AlTirar(this, factorTiron * rampa, dt);
    }

    float FactorObjetivo() =>
        intensidadPorGatillo ? Mathf.Lerp(factorMinimo, factorMaximo, Mathf.InverseLerp(umbralSoltar, 1f, gatillo)) : 1f;

    public Vector3 CalcularAceleracion(Vector3 centro, float dt)
    {
        Vector3 haciaAncla = Destino - centro;
        float d = haciaAncla.magnitude;
        if (d < 0.01f) return Vector3.zero;

        dirSuave = Vector3.Slerp(dirSuave, haciaAncla / d, 1f - Mathf.Exp(-giroDireccion * dt)).normalized;

        float suave = Mathf.SmoothStep(0f, 1f, rampa);
        float cercania = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(distanciaSoltar, distanciaFrenado, d));
        Vector3 acel = dirSuave * (aceleracionTiron * factorTiron * suave * cercania);
        if (acel.y > 0f) acel.y *= multiplicadorVertical;
        return acel;
    }

    /// <summary>Cuerda inextensible: anula la velocidad radial hacia fuera (péndulo) y corrige el exceso de longitud.</summary>
    public void AplicarCuerdaTensa(Vector3 centro, ref Vector3 vel, float dt, out Vector3 correccion)
    {
        correccion = Vector3.zero;
        if (!cuerdaTensa || estado != Estado.Enganchado) return;

        Vector3 haciaAncla = Destino - centro;
        float d = haciaAncla.magnitude;
        if (d < 0.01f) return;
        longitudCuerda = Mathf.Min(longitudCuerda, d); // solo se acorta
        if (d <= longitudCuerda) return;

        Vector3 n = haciaAncla / d;
        float vRadial = Vector3.Dot(vel, n);
        if (vRadial < 0f) vel -= n * (vRadial * rigidezCuerda);
        correccion = n * ((d - longitudCuerda) * Mathf.Min(1f, dt * 8f));
    }
}
