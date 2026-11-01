using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Energía compartida de los lanzarredes. Disparar y tirar la gastan; Sumar() la recarga
/// (conéctalo al onRecharge de WebSlingerRecharge). Va en el Camera Rig: los GrappleHand la encuentran solos.
/// </summary>
public class WebSlingerEnergia : MonoBehaviour, IGrappleEnergia
{
    [Tooltip("Energía con la carga llena.")]
    [SerializeField] float maxima = 100f;
    [Tooltip("Energía que gasta cada disparo. Sin esta cantidad no se puede disparar.")]
    [SerializeField] float costeDisparo = 5f;
    [Tooltip("Gasto por segundo tirando con intensidad 1 (intensidad = multiplicador del gatillo × rampa del tirón).")]
    [SerializeField] float costeTiron = 8f;
    [Tooltip("Sin gasto de energía.")]
    [SerializeField] bool infinita;

    [Tooltip("Energía restante (0..1) cada vez que cambia. Conéctalo, p. ej., a Image.fillAmount de la barra.")]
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
    public bool PuedeMantener(GrappleHand mano) => infinita || actual > 0f;
    public void AlDisparar(GrappleHand mano) => Gastar(costeDisparo);
    public void AlTirar(GrappleHand mano, float intensidad, float dt) => Gastar(costeTiron * intensidad * dt);
    public void AlSoltar(GrappleHand mano) { }

    void Gastar(float cantidad)
    {
        if (!infinita) Actual -= cantidad;
    }
}
