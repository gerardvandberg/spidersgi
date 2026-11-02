using UnityEngine;

/// <summary>
/// Condición que puede bloquear el disparo de un GrappleHand.
/// </summary>
public abstract class GrappleCondicion : MonoBehaviour
{
    public abstract bool PermiteDisparar(GrappleHand mano);
}
