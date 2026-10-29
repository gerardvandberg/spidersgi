using UnityEngine;

/// <summary>
/// Condición que puede bloquear el disparo de un GrappleHand.
/// Si alguna condición activa devuelve false, la mano no puede disparar.
/// </summary>
public abstract class GrappleCondicion : MonoBehaviour
{
    public abstract bool PermiteDisparar(GrappleHand mano);
}
