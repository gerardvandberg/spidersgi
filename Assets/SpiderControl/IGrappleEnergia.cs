/// <summary>
/// Sistema de energía de los ganchos. Sin él no hay límite.
/// </summary>
public interface IGrappleEnergia
{
    /// <summary>Se consulta al pulsar el gatillo.</summary>
    bool PuedeDisparar(GrappleHand mano);

    void AlDisparar(GrappleHand mano);

    /// <summary>Cada frame enganchado.</summary>
    void AlTirar(GrappleHand mano, float intensidad, float dt);

    void AlSoltar(GrappleHand mano);
}
