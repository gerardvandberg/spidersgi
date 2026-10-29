using UnityEngine;

/// <summary>
/// Anima la mano (VR_Hands) con los gatillos del mando vía OVRInput.
/// Grip = gatillo lateral, Pinch = gatillo índice. Va en la raíz del prefab de la mano.
/// Si cuelga de un GrappleHand, toma su lado y cierra el puño mientras la cuerda está lanzada o enganchada.
/// </summary>
public class HandAnimation : MonoBehaviour
{
    [SerializeField] bool manoIzquierda;
    [Tooltip("Si está vacío se busca en esta mano o sus hijos.")]
    [SerializeField] Animator animator;

    [Header("Gancho")]
    [Tooltip("Cierra el puño mientras el gancho está lanzado o enganchado.")]
    [SerializeField] bool punoConGancho = true;
    [Tooltip("Velocidad de cierre/apertura del puño.")]
    [SerializeField] float velocidadPuno = 8f;

    static readonly int idGrip = Animator.StringToHash("Grip");
    static readonly int idPinch = Animator.StringToHash("Pinch");

    OVRInput.Controller mano;
    GrappleHand gancho;
    float puno;

    void Reset()
    {
        manoIzquierda = name.ToLowerInvariant().Contains("left");
    }

    void Awake()
    {
        gancho = GetComponentInParent<GrappleHand>();
        if (gancho != null) manoIzquierda = gancho.EsManoIzquierda;

        mano = manoIzquierda ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null)
            Debug.LogError("HandAnimation: no hay Animator en '" + name + "'.");
    }

    void Update()
    {
        if (animator == null) return;

        bool cuerdaFuera = punoConGancho && gancho != null &&
                           (gancho.EstadoActual == GrappleHand.Estado.Disparando || gancho.EstadoActual == GrappleHand.Estado.Enganchado);
        puno = Mathf.MoveTowards(puno, cuerdaFuera ? 1f : 0f, velocidadPuno * Time.deltaTime);

        // Con arma la mano siempre la empuña; el índice sigue al gatillo
        float grip = gancho != null && gancho.TieneArma ? 1f : OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, mano);
        animator.SetFloat(idGrip, Mathf.Max(grip, puno));
        animator.SetFloat(idPinch, Mathf.Max(OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, mano), puno));
    }
}
