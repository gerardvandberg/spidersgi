using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Energía compartida de los lanzarredes.
/// </summary>
public class WebSlingerEnergia : MonoBehaviour, IGrappleEnergia
{
    [Tooltip("Energía máxima.")]
    [SerializeField] float maxima = 100f;
    [Tooltip("Energía por disparo.")]
    [SerializeField] float costeDisparo = 4f;
    [Tooltip("Gasto por segundo al tirar.")]
    [SerializeField] float costeTiron = 2f;
    [Tooltip("Sin gasto de energía.")]
    [SerializeField] bool infinita;

    [Tooltip("Energía restante (0..1) al cambiar.")]
    public UnityEvent<float> alCambiar = new();
    public UnityEvent alRecargar = new();
    public UnityEvent alAgotarse = new();

    float actual;

    public float Maxima => maxima;
    public float Normalizada => infinita ? 1f : actual / maxima;

    public float Actual
    {
        get => actual;
        set
        {
            float anterior = actual;
            actual = Mathf.Clamp(value, 0f, maxima);
            alCambiar.Invoke(Normalizada);
            if (anterior > 0f && actual <= 0f) alAgotarse.Invoke();
        }
    }

    public bool Infinita
    {
        get => infinita;
        set { infinita = value; alCambiar.Invoke(Normalizada); }
    }

    void Start() => Actual = maxima;

    public void Recargar()
    {
        Actual = maxima;
        alRecargar.Invoke();
    }

    public void Sumar(float cantidad) => Actual += cantidad;

    public bool PuedeDisparar(GrappleHand mano) => infinita || actual >= costeDisparo;
    public void AlDisparar(GrappleHand mano) => Gastar(costeDisparo);
    public void AlTirar(GrappleHand mano, float intensidad, float dt) => Gastar(costeTiron * intensidad * dt);
    public void AlSoltar(GrappleHand mano) { }

    void Gastar(float cantidad)
    {
        if (!infinita) Actual -= cantidad;
    }
}
