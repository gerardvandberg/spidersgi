using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Menú para ajustar los ganchos (colores, longitud, grosor, energía). El botón Menú del mando izquierdo lo abre/cierra.
/// La interfaz es un Canvas en world space con OVRRaycaster; se pulsa con el OVRInputModule del EventSystem.
/// Los botones del Canvas llaman a los métodos públicos desde su On Click.
/// </summary>
public class GrappleMenu : MonoBehaviour
{
    enum Anclaje { MandoDerecho, DelanteDeLaCabeza }

    [SerializeField] OVRInput.Button botonAbrir = OVRInput.Button.Start;
    [Tooltip("Dónde aparece el panel al abrirlo.")]
    [SerializeField] Anclaje anclaje = Anclaje.MandoDerecho;
    [Tooltip("Posición en coordenadas locales del mando derecho (z = hacia donde apunta).")]
    [SerializeField] Vector3 offsetMando = new Vector3(0f, 0f, 0.5f);
    [Tooltip("Posición relativa a la cabeza, solo con su giro horizontal (z = delante, y = arriba).")]
    [SerializeField] Vector3 offsetCabeza = new Vector3(0f, -0.15f, 0.6f);

    [Header("Interfaz")]
    [SerializeField] Canvas panel;
    [SerializeField] Image muestraCuerda;
    [SerializeField] Image muestraExtremo;
    [SerializeField] TMP_Text textoLongitud;
    [SerializeField] TMP_Text textoGrosor;
    [SerializeField] TMP_Text textoEnergia;
    [SerializeField] Toggle interruptorInfinita;
    [Tooltip("Rayo visible desde el mando derecho hasta el panel. Opcional.")]
    [SerializeField] LineRenderer rayo;

    [Header("Ajustes")]
    [SerializeField] Vector2 rangoLongitud = new Vector2(10f, 80f);
    [SerializeField] float pasoLongitud = 5f;
    [SerializeField] Vector2 rangoGrosor = new Vector2(0.005f, 0.05f);
    [SerializeField] float pasoGrosor = 0.005f;
    [Tooltip("Colores para la cuerda y el extremo, en orden cíclico.")]
    [SerializeField] Color[] paleta =
    {
        new Color(0.9f, 0.95f, 1f), new Color(0.2f, 0.9f, 1f), new Color(0.3f, 0.5f, 1f), new Color(0.3f, 1f, 0.4f),
        new Color(1f, 0.85f, 0.2f), new Color(1f, 0.5f, 0.1f), new Color(1f, 0.2f, 0.25f), new Color(1f, 0.3f, 0.9f)
    };

    [Header("Energía")]
    [Tooltip("Aún no hay sistema de energía: una implementación de IGrappleEnergia puede leer Energia y EnergiaInfinita.")]
    [SerializeField] float energia = 100f;
    [SerializeField] Vector2 rangoEnergia = new Vector2(0f, 200f);
    [SerializeField] float pasoEnergia = 10f;
    [SerializeField] bool energiaInfinita;

    GrappleMotor motor;
    GrappleHand[] manos;
    Transform cabeza, puntero;
    int iCuerda = -1, iExtremo = -1;

    // Valores iniciales para Restablecer
    Color cuerda0, extremo0;
    float longitud0, grosor0, energia0;
    bool infinita0;

    public float Energia => energia;
    public bool EnergiaInfinita => energiaInfinita;
    GrappleHand Referencia => manos[0];

    void Start()
    {
        motor = GetComponentInParent<GrappleMotor>();
        if (motor == null) motor = FindAnyObjectByType<GrappleMotor>();
        var rig = motor != null ? motor.GetComponentInChildren<OVRCameraRig>() : null;
        manos = motor != null ? motor.GetComponentsInChildren<GrappleHand>(true) : new GrappleHand[0];
        if (rig == null || manos.Length == 0 || panel == null)
        {
            Debug.LogError("GrappleMenu: falta el panel o un GrappleMotor con OVRCameraRig y GrappleHands.");
            enabled = false;
            return;
        }
        cabeza = rig.centerEyeAnchor;
        puntero = rig.rightHandAnchor;

        cuerda0 = Referencia.ColorCuerda;
        extremo0 = Referencia.ColorExtremo;
        longitud0 = Referencia.DistanciaMaxima;
        grosor0 = Referencia.Grosor;
        energia0 = energia;
        infinita0 = energiaInfinita;

        panel.worldCamera = cabeza.GetComponent<Camera>();
        panel.transform.SetParent(motor.transform, true); // se desplaza con el jugador
        var modulo = FindAnyObjectByType<OVRInputModule>();
        if (modulo == null) Debug.LogWarning("GrappleMenu: no hay un EventSystem con OVRInputModule; los botones no responderán.");
        else if (modulo.rayTransform == null) modulo.rayTransform = puntero;

        Alternar(false);
    }

    void Update()
    {
        if (OVRInput.GetDown(botonAbrir)) Alternar(!panel.gameObject.activeSelf);
    }

    void LateUpdate()
    {
        if (rayo == null || !rayo.enabled) return;
        Vector3 o = puntero.position, d = puntero.forward;
        bool apunta = new Plane(panel.transform.forward, panel.transform.position).Raycast(new Ray(o, d), out float t) && t < 2f;
        rayo.SetPosition(0, o);
        rayo.SetPosition(1, o + d * (apunta ? t : 2f));
    }

    void OnDisable()
    {
        if (panel != null && panel.gameObject.activeSelf) Alternar(false);
    }

    void Alternar(bool abrir)
    {
        if (abrir)
        {
            Vector3 pos;
            if (anclaje == Anclaje.MandoDerecho)
            {
                pos = puntero.TransformPoint(offsetMando);
                pos.y = Mathf.Max(pos.y, cabeza.position.y - 0.5f);
            }
            else
            {
                // Solo el giro horizontal de la cabeza, para que no acabe en el suelo o el cielo
                Vector3 frente = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up);
                if (frente.sqrMagnitude < 0.0001f) frente = Vector3.ProjectOnPlane(cabeza.up, Vector3.up);
                pos = cabeza.position + Quaternion.LookRotation(frente) * offsetCabeza;
            }
            panel.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - cabeza.position));
            Refrescar();
        }
        panel.gameObject.SetActive(abrir);
        if (rayo != null) rayo.enabled = abrir;
        foreach (var m in manos) m.DisparoHabilitado = !abrir; // el gatillo no dispara con el menú abierto
    }

    // ---------------------------------------------------------------- Llamados desde los botones (On Click)

    public void CambiarColorCuerda(int paso)
    {
        iCuerda = Ciclar(iCuerda, paso);
        foreach (var m in manos) m.ColorCuerda = paleta[iCuerda];
        Refrescar();
    }

    public void CambiarColorExtremo(int paso)
    {
        iExtremo = Ciclar(iExtremo, paso);
        foreach (var m in manos) m.ColorExtremo = paleta[iExtremo];
        Refrescar();
    }

    public void CambiarLongitud(int paso)
    {
        float v = Mathf.Clamp(Referencia.DistanciaMaxima + paso * pasoLongitud, rangoLongitud.x, rangoLongitud.y);
        foreach (var m in manos) m.DistanciaMaxima = v;
        Refrescar();
    }

    public void CambiarGrosor(int paso)
    {
        float v = Mathf.Clamp(Referencia.Grosor + paso * pasoGrosor, rangoGrosor.x, rangoGrosor.y);
        foreach (var m in manos) m.Grosor = v;
        Refrescar();
    }

    public void CambiarEnergia(int paso)
    {
        energia = Mathf.Clamp(energia + paso * pasoEnergia, rangoEnergia.x, rangoEnergia.y);
        Refrescar();
    }

    public void AlternarInfinita(bool valor)
    {
        energiaInfinita = valor;
        Refrescar();
    }

    public void Restablecer()
    {
        iCuerda = iExtremo = -1;
        energia = energia0;
        energiaInfinita = infinita0;
        foreach (var m in manos)
        {
            m.ColorCuerda = cuerda0;
            m.ColorExtremo = extremo0;
            m.DistanciaMaxima = longitud0;
            m.Grosor = grosor0;
        }
        Refrescar();
    }

    public void Reaparecer()
    {
        Alternar(false);
        motor.Reaparecer();
    }

    // ----------------------------------------------------------------

    void Refrescar()
    {
        if (muestraCuerda != null) muestraCuerda.color = Referencia.ColorCuerda;
        if (muestraExtremo != null) muestraExtremo.color = Referencia.ColorExtremo;
        if (textoLongitud != null) textoLongitud.text = Referencia.DistanciaMaxima.ToString("F0") + " m";
        if (textoGrosor != null) textoGrosor.text = (Referencia.Grosor * 100f).ToString("F1") + " cm";
        if (textoEnergia != null) textoEnergia.text = energiaInfinita ? "∞" : energia.ToString("F0");
        if (interruptorInfinita != null) interruptorInfinita.SetIsOnWithoutNotify(energiaInfinita);
    }

    int Ciclar(int i, int paso) => (i + paso + paleta.Length) % paleta.Length;
}
