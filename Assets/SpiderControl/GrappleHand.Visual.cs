using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Dibujo de la cuerda (LineRenderer con onda helicoidal) y del marcador del extremo.</summary>
public partial class GrappleHand
{
    [Header("Visual de la cuerda")]
    [SerializeField] float velocidadDisparo = 140f;
    [SerializeField] float tiempoRetraccion = 0.15f;
    [SerializeField] float grosor = 0.02f;
    [SerializeField] Color colorCuerda = new Color(0.9f, 0.95f, 1f, 1f);
    [SerializeField] Material materialCuerda;
    [SerializeField] int segmentos = 24;
    [SerializeField] float amplitudOnda = 0.25f;
    [SerializeField] float frecuenciaOnda = 3f;
    [SerializeField] float velocidadOnda = 30f;
    [SerializeField] float tiempoAmortiguacionOnda = 0.35f;

    [Header("Extremo de la cuerda")]
    [SerializeField] float multiplicadorGrosorExtremo = 3f;
    [SerializeField] Color colorExtremo = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] float tamanoMarcador = 0.10f;
    [Tooltip("Tamaño extra del marcador por metro de distancia.")]
    [SerializeField] float tamanoPorMetro = 0.012f;
    [SerializeField] float pulsoMarcador = 0.6f;

    LineRenderer cuerda;
    Transform marcador;
    Material materialMarcador;
    float pulsoVisual;

    public float Grosor { get => grosor; set { grosor = Mathf.Max(0.001f, value); AplicarAspecto(); } }
    public Color ColorCuerda { get => colorCuerda; set { colorCuerda = value; AplicarAspecto(); } }
    public Color ColorExtremo { get => colorExtremo; set { colorExtremo = value; AplicarAspecto(); } }

    void LateUpdate() => DibujarCuerda(); // con la pose del mando ya actualizada

    void OnDestroy()
    {
        if (materialMarcador != null) Destroy(materialMarcador);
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
        cuerda.material = materialCuerda != null ? materialCuerda : new Material(Shader.Find("Sprites/Default"));
        cuerda.positionCount = segmentos;
        cuerda.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, Mathf.Max(1f, multiplicadorGrosorExtremo)));
        cuerda.enabled = false;

        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.name = "Marcador_" + lado;
        Destroy(esfera.GetComponent<Collider>()); // no debe tapar el spherecast
        esfera.transform.SetParent(transform, false);
        materialMarcador = new Material(Shader.Find("Sprites/Default"));
        var r = esfera.GetComponent<MeshRenderer>();
        r.sharedMaterial = materialMarcador;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        marcador = esfera.transform;
        esfera.SetActive(false);

        AplicarAspecto();
    }

    void AplicarAspecto()
    {
        if (cuerda == null) return;

        cuerda.widthMultiplier = grosor;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(colorCuerda, 0f), new GradientColorKey(colorCuerda, 0.6f), new GradientColorKey(colorExtremo, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        cuerda.colorGradient = g;
        materialMarcador.color = colorExtremo;
    }

    void DibujarCuerda()
    {
        bool visible = estado != Estado.Inactivo && fraccion > 0.001f;
        cuerda.enabled = visible;
        marcador.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 o = Origen;
        Vector3 punta = Vector3.Lerp(o, Destino, fraccion);
        Vector3 eje = punta - o;
        float largo = eje.magnitude;
        Vector3 dir = largo > 0.001f ? eje / largo : transform.forward;

        // Base ortonormal para la onda helicoidal
        Vector3 lado = Vector3.Cross(dir, Vector3.up);
        if (lado.sqrMagnitude < 0.001f) lado = Vector3.Cross(dir, Vector3.right);
        lado.Normalize();
        Vector3 arriba = Vector3.Cross(lado, dir);

        float amortiguacion = estado == Estado.Enganchado ? Mathf.Exp(-tiempoEnganchado / Mathf.Max(tiempoAmortiguacionOnda, 0.01f)) : 1f;
        float amp = amplitudOnda * amortiguacion * Mathf.Clamp01(largo / 8f);

        for (int i = 0; i < segmentos; i++)
        {
            float t = i / (segmentos - 1f);
            float fase = t * frecuenciaOnda * Mathf.PI * 2f - Time.time * velocidadOnda;
            Vector3 onda = (lado * Mathf.Sin(fase) + arriba * Mathf.Cos(fase)) * (amp * Mathf.Sin(t * Mathf.PI));
            cuerda.SetPosition(i, o + eje * t + onda);
        }

        marcador.position = punta;
        pulsoVisual = Mathf.MoveTowards(pulsoVisual, 0f, Time.deltaTime * 4f);
        float tam = (tamanoMarcador + Vector3.Distance(motor.CentroCuerpo, punta) * tamanoPorMetro) * (1f + pulsoVisual * pulsoMarcador);
        marcador.localScale = Vector3.one * (tam / Mathf.Max(transform.lossyScale.x, 0.0001f)); // compensa la escala del padre
    }
}
