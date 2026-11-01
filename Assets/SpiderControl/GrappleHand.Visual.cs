using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Dibujo de la cuerda (LineRenderer con onda helicoidal) y del marcador del extremo.</summary>
public partial class GrappleHand
{
    // Longitud de cuerda (m) a partir de la cual la onda tiene su amplitud completa
    const float LongitudOndaCompleta = 8f;
    // Rapidez (1/s) con la que el marcador vuelve a su tamaño tras el pulso de enganche
    const float RecuperacionPulsoVisual = 4f;

    [Header("Visual de la cuerda")]
    [Tooltip("Velocidad (m/s) a la que avanza la punta al disparar.")]
    [SerializeField] float velocidadDisparo = 140f;
    [Tooltip("Tiempo (s) que tarda la cuerda en recogerse.")]
    [SerializeField] float tiempoRetraccion = 0.15f;
    [Tooltip("Grosor de la cuerda (m).")]
    [SerializeField] float grosor = 0.02f;
    [SerializeField] Color colorCuerda = new Color(0.9f, 0.95f, 1f, 1f);
    [SerializeField] Material materialCuerda;
    [Tooltip("Puntos del LineRenderer. Más = onda más suave.")]
    [SerializeField] int segmentos = 24;
    [Tooltip("Amplitud de la onda (m) mientras la cuerda vuela.")]
    [SerializeField] float amplitudOnda = 0.25f;
    [Tooltip("Vueltas de la onda a lo largo de la cuerda.")]
    [SerializeField] float frecuenciaOnda = 3f;
    [Tooltip("Velocidad de giro de la onda (rad/s).")]
    [SerializeField] float velocidadOnda = 30f;
    [Tooltip("Tiempo (s) en que la onda se reduce tras engancharse.")]
    [SerializeField] float tiempoAmortiguacionOnda = 0.35f;

    [Header("Extremo de la cuerda")]
    [Tooltip("Grosor del último tramo de la cuerda respecto al resto.")]
    [SerializeField] float multiplicadorGrosorExtremo = 3f;
    [SerializeField] Color colorExtremo = new Color(1f, 0.85f, 0.2f, 1f);
    [Tooltip("Tamaño del marcador (m) con la cuerda a 0 m.")]
    [SerializeField] float tamanoMarcador = 0.10f;
    [Tooltip("Tamaño extra del marcador (m) por metro de distancia, para que se vea igual de lejos.")]
    [SerializeField] float tamanoPorMetro = 0.012f;
    [Tooltip("Aumento de tamaño del marcador al engancharse (0.6 = +60 %).")]
    [SerializeField] float pulsoMarcador = 0.6f;

    LineRenderer cuerda;
    Transform marcador;
    Material materialMarcador;
    Material materialCuerdaPropio; // solo si no se asignó Material Cuerda
    float pulsoVisual;

    public float Grosor { get => grosor; set { grosor = Mathf.Max(0.001f, value); AplicarAspecto(); } }
    public Color ColorCuerda { get => colorCuerda; set { colorCuerda = value; AplicarAspecto(); } }
    public Color ColorExtremo { get => colorExtremo; set { colorExtremo = value; AplicarAspecto(); } }

    void LateUpdate() => DibujarCuerda(); // con la pose del mando ya actualizada

    void OnDestroy()
    {
        if (materialMarcador != null) Destroy(materialMarcador);
        if (materialCuerdaPropio != null) Destroy(materialCuerdaPropio);
    }

    void CrearVisual()
    {
        string lado = manoIzquierda ? "Izq" : "Der";

        cuerda = new GameObject("Cuerda_" + lado).AddComponent<LineRenderer>();
        cuerda.transform.SetParent(transform, false);
        cuerda.useWorldSpace = true;
        cuerda.numCapVertices = 4;
        cuerda.numCornerVertices = 2;
        cuerda.shadowCastingMode = ShadowCastingMode.Off;
        cuerda.receiveShadows = false;
        if (materialCuerda == null) materialCuerdaPropio = new Material(Shader.Find("Sprites/Default"));
        cuerda.sharedMaterial = materialCuerda != null ? materialCuerda : materialCuerdaPropio;
        cuerda.positionCount = segmentos;
        // Grosor normal hasta el 80 % de la cuerda; el último tramo engorda hacia el extremo
        cuerda.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, Mathf.Max(1f, multiplicadorGrosorExtremo)));
        cuerda.enabled = false;

        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.name = "Marcador_" + lado;
        Destroy(esfera.GetComponent<Collider>()); // no debe tapar el spherecast
        esfera.transform.SetParent(transform, false);
        materialMarcador = new Material(Shader.Find("Sprites/Default"));
        var render = esfera.GetComponent<MeshRenderer>();
        render.sharedMaterial = materialMarcador;
        render.shadowCastingMode = ShadowCastingMode.Off;
        render.receiveShadows = false;
        marcador = esfera.transform;
        esfera.SetActive(false);

        AplicarAspecto();
    }

    void AplicarAspecto()
    {
        if (cuerda == null) return;

        cuerda.widthMultiplier = grosor;
        // Color de la cuerda hasta el 60 % y transición al color del extremo
        var degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(colorCuerda, 0f), new GradientColorKey(colorCuerda, 0.6f), new GradientColorKey(colorExtremo, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        cuerda.colorGradient = degradado;
        materialMarcador.color = colorExtremo;
    }

    void DibujarCuerda()
    {
        bool visible = estado != Estado.Inactivo && fraccion > 0.001f;
        cuerda.enabled = visible;
        marcador.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 origen = Origen;
        Vector3 punta = Vector3.Lerp(origen, Destino, fraccion);
        Vector3 tramo = punta - origen;
        float largo = tramo.magnitude;
        Vector3 direccion = largo > 0.001f ? tramo / largo : transform.forward;

        // Dos ejes perpendiculares a la cuerda para trazar la onda helicoidal alrededor de ella
        Vector3 lado = Vector3.Cross(direccion, Vector3.up);
        if (lado.sqrMagnitude < 0.001f) lado = Vector3.Cross(direccion, Vector3.right); // cuerda vertical
        lado.Normalize();
        Vector3 arriba = Vector3.Cross(lado, direccion);

        float amortiguacion = estado == Estado.Enganchado ? Mathf.Exp(-tiempoEnganchado / Mathf.Max(tiempoAmortiguacionOnda, 0.01f)) : 1f;
        float amplitud = amplitudOnda * amortiguacion * Mathf.Clamp01(largo / LongitudOndaCompleta);

        for (int i = 0; i < segmentos; i++)
        {
            float t = i / (segmentos - 1f); // 0 en el origen, 1 en la punta
            float fase = t * frecuenciaOnda * Mathf.PI * 2f - Time.time * velocidadOnda;
            float envolvente = Mathf.Sin(t * Mathf.PI); // la onda es 0 en los extremos y máxima en el centro
            Vector3 onda = (lado * Mathf.Sin(fase) + arriba * Mathf.Cos(fase)) * (amplitud * envolvente);
            cuerda.SetPosition(i, origen + tramo * t + onda);
        }

        marcador.position = punta;
        pulsoVisual = Mathf.MoveTowards(pulsoVisual, 0f, Time.deltaTime * RecuperacionPulsoVisual);
        float distanciaJugador = Vector3.Distance(motor.CentroCuerpo, punta);
        float tamano = (tamanoMarcador + distanciaJugador * tamanoPorMetro) * (1f + pulsoVisual * pulsoMarcador);
        marcador.localScale = Vector3.one * (tamano / Mathf.Max(transform.lossyScale.x, 0.0001f)); // compensa la escala del padre
    }
}
