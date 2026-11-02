using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Menú para ajustar los ganchos.
/// </summary>
public class GrappleMenu : MonoBehaviour
{
    enum Anclaje { MandoDerecho, DelanteDeLaCabeza }

    // Distancia máxima (m) del panel bajo los ojos
    const float BajadaMaximaPanel = 0.5f;
    // Longitud (m) del rayo sin panel
    const float LongitudRayo = 2f;

    [Tooltip("Abre y cierra el menú.")]
    [SerializeField] InputActionProperty accionAbrir;
    [Tooltip("Dónde aparece el panel.")]
    [SerializeField] Anclaje anclaje = Anclaje.MandoDerecho;
    [Tooltip("Posición (m) local al mando derecho.")]
    [SerializeField] Vector3 offsetMando = new Vector3(0f, 0f, 0.5f);
    [Tooltip("Posición (m) relativa a la cabeza.")]
    [SerializeField] Vector3 offsetCabeza = new Vector3(0f, -0.15f, 0.6f);

    [Header("Interfaz")]
    [SerializeField] Canvas panel;
    [SerializeField] Image muestraCuerda;
    [SerializeField] Image muestraExtremo;
    [SerializeField] TMP_Text textoLongitud;
    [SerializeField] TMP_Text textoGrosor;
    [SerializeField] TMP_Text textoEnergia;
    [SerializeField] Toggle interruptorInfinita;
    [Tooltip("Rayo del mando al panel. Opcional.")]
    [SerializeField] LineRenderer rayo;

    [Header("Ajustes")]
    [Tooltip("Longitud mínima y máxima de la cuerda (m).")]
    [SerializeField] Vector2 rangoLongitud = new Vector2(10f, 80f);
    [Tooltip("Cambio de longitud (m) por pulsación.")]
    [SerializeField] float pasoLongitud = 5f;
    [Tooltip("Grosor mínimo y máximo de la cuerda (m).")]
    [SerializeField] Vector2 rangoGrosor = new Vector2(0.005f, 0.05f);
    [Tooltip("Cambio de grosor (m) por pulsación.")]
    [SerializeField] float pasoGrosor = 0.005f;
    [Tooltip("Colores de la cuerda y el extremo.")]
    [SerializeField] Color[] paleta =
    {
        new Color(0.9f, 0.95f, 1f), new Color(0.2f, 0.9f, 1f), new Color(0.3f, 0.5f, 1f), new Color(0.3f, 1f, 0.4f),
        new Color(1f, 0.85f, 0.2f), new Color(1f, 0.5f, 0.1f), new Color(1f, 0.2f, 0.25f), new Color(1f, 0.3f, 0.9f)
    };

    [Header("Energía")]
    [Tooltip("Si está vacío se busca en el jugador.")]
    [SerializeField] WebSlingerEnergia energia;
    [Tooltip("Energía por pulsación.")]
    [SerializeField] float pasoEnergia = 10f;

    GrappleMotor motor;
    GrappleHand[] manos;
    Transform cabeza, puntero;
    int iCuerda = -1, iExtremo = -1; // -1 = color original

    // Valores iniciales para Restablecer
    Color cuerda0, extremo0;
    float longitud0, grosor0;
    bool infinita0;

    // Ambas manos comparten ajustes: se leen de la primera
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
        if (energia == null) energia = motor.GetComponentInChildren<WebSlingerEnergia>();
        infinita0 = energia != null && energia.Infinita;

        panel.worldCamera = cabeza.GetComponent<Camera>();
        panel.transform.SetParent(motor.transform, true); // se desplaza con el jugador
        var modulo = FindAnyObjectByType<OVRInputModule>();
        if (modulo == null) Debug.LogWarning("GrappleMenu: no hay un EventSystem con OVRInputModule; los botones no responderán.");
        else if (modulo.rayTransform == null) modulo.rayTransform = puntero;

        Alternar(false);
    }

    void OnEnable()
    {
        accionAbrir.action?.Enable();
        if (accionAbrir.action != null) accionAbrir.action.performed += AlPulsarAbrir;
    }

    void AlPulsarAbrir(InputAction.CallbackContext _)
    {
        if (cabeza != null) Alternar(!panel.gameObject.activeSelf); // cabeza se asigna en Start
    }

    void LateUpdate()
    {
        if (rayo == null || !rayo.enabled) return;
        Vector3 origen = puntero.position, direccion = puntero.forward;
        var planoPanel = new Plane(panel.transform.forward, panel.transform.position);
        bool apunta = planoPanel.Raycast(new Ray(origen, direccion), out float distancia) && distancia < LongitudRayo;
        rayo.SetPosition(0, origen);
        rayo.SetPosition(1, origen + direccion * (apunta ? distancia : LongitudRayo));
    }

    void OnDisable()
    {
        if (accionAbrir.action != null) accionAbrir.action.performed -= AlPulsarAbrir;
        if (accionAbrir.reference == null) accionAbrir.action?.Disable(); // las de un asset las gestiona el Input Action Manager
        if (cabeza != null && panel.gameObject.activeSelf) Alternar(false); // cabeza se asigna en Start
    }

    void Alternar(bool abrir)
    {
        if (abrir)
        {
            Vector3 posicion;
            if (anclaje == Anclaje.MandoDerecho)
            {
                posicion = puntero.TransformPoint(offsetMando);
                posicion.y = Mathf.Max(posicion.y, cabeza.position.y - BajadaMaximaPanel);
            }
            else
            {
                // Solo el giro horizontal de la cabeza
                Vector3 frente = Vector3.ProjectOnPlane(cabeza.forward, Vector3.up);
                if (frente.sqrMagnitude < 0.0001f) frente = Vector3.ProjectOnPlane(cabeza.up, Vector3.up); // mirando arriba o abajo
                posicion = cabeza.position + Quaternion.LookRotation(frente) * offsetCabeza;
            }
            // De cara a los ojos
            panel.transform.SetPositionAndRotation(posicion, Quaternion.LookRotation(posicion - cabeza.position));
            Refrescar();
        }
        panel.gameObject.SetActive(abrir);
        if (rayo != null) rayo.enabled = abrir;
        foreach (var mano in manos) mano.DisparoHabilitado = !abrir; // no dispara con el menú abierto
    }

    // ---------------------------------------------------------------- Llamados desde los botones (On Click)

    public void CambiarColorCuerda(int paso)
    {
        iCuerda = Ciclar(iCuerda, paso);
        foreach (var mano in manos) mano.ColorCuerda = paleta[iCuerda];
        Refrescar();
    }

    public void CambiarColorExtremo(int paso)
    {
        iExtremo = Ciclar(iExtremo, paso);
        foreach (var mano in manos) mano.ColorExtremo = paleta[iExtremo];
        Refrescar();
    }

    public void CambiarLongitud(int paso)
    {
        float longitud = Mathf.Clamp(Referencia.DistanciaMaxima + paso * pasoLongitud, rangoLongitud.x, rangoLongitud.y);
        foreach (var mano in manos) mano.DistanciaMaxima = longitud;
        Refrescar();
    }

    public void CambiarGrosor(int paso)
    {
        float grosor = Mathf.Clamp(Referencia.Grosor + paso * pasoGrosor, rangoGrosor.x, rangoGrosor.y);
        foreach (var mano in manos) mano.Grosor = grosor;
        Refrescar();
    }

    public void CambiarEnergia(int paso)
    {
        if (energia != null) energia.Actual += paso * pasoEnergia;
        Refrescar();
    }

    public void AlternarInfinita(bool valor)
    {
        if (energia != null) energia.Infinita = valor;
        Refrescar();
    }

    public void Restablecer()
    {
        iCuerda = iExtremo = -1;
        if (energia != null)
        {
            energia.Infinita = infinita0;
            energia.Recargar();
        }
        foreach (var mano in manos)
        {
            mano.ColorCuerda = cuerda0;
            mano.ColorExtremo = extremo0;
            mano.DistanciaMaxima = longitud0;
            mano.Grosor = grosor0;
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
        if (energia == null) return;
        if (textoEnergia != null) textoEnergia.text = energia.Infinita ? "∞" : energia.Actual.ToString("F0");
        if (interruptorInfinita != null) interruptorInfinita.SetIsOnWithoutNotify(energia.Infinita);
    }

    // Color siguiente o anterior, en bucle
    int Ciclar(int indice, int paso) => (indice + paso + paleta.Length) % paleta.Length;
}
