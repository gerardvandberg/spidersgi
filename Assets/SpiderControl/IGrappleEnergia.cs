/// <summary>
/// Interfaz para un sistema de energía externo. Se asigna en el inspector, se busca en los padres
/// del GrappleHand o se asigna por código. Si no hay ninguno, el gancho no tiene límite.
/// </summary>
public interface IGrappleEnergia
{
    /// <summary>Se consulta al pulsar el gatillo.</summary>
    bool PuedeDisparar(GrappleHand mano);

    /// <summary>Se consulta cada frame con la cuerda enganchada; false = deja de tirar, pero no la suelta.</summary>
    bool PuedeMantener(GrappleHand mano);

    void AlDisparar(GrappleHand mano);

    /// <summary>Cada frame mientras está enganchado. intensidad = factor del gatillo * rampa.</summary>
    void AlTirar(GrappleHand mano, float intensidad, float dt);

    void AlSoltar(GrappleHand mano);
}
