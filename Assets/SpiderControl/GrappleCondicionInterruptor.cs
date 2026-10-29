using UnityEngine;

/// <summary>
/// Condición con un interruptor por mano. Los métodos públicos se pueden enlazar desde UnityEvents.
/// </summary>
public class GrappleCondicionInterruptor : GrappleCondicion
{
    [SerializeField] bool permitirIzquierda = true;
    [SerializeField] bool permitirDerecha = true;

    public override bool PermiteDisparar(GrappleHand mano)
    {
        return mano.EsManoIzquierda ? permitirIzquierda : permitirDerecha;
    }

    public void Permitir(bool valor)
    {
        permitirIzquierda = valor;
        permitirDerecha = valor;
    }

    public void PermitirIzquierda(bool valor) { permitirIzquierda = valor; }
    public void PermitirDerecha(bool valor) { permitirDerecha = valor; }
}
