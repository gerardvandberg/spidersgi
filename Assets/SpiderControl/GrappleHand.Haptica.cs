using UnityEngine;

/// <summary>Vibración del mando: pulsos al disparar/enganchar y vibración continua según la velocidad al tirar.</summary>
public partial class GrappleHand
{
    bool vibrando;
    float pulsoHasta;
    float pulsoAmplitud;

    void Pulso(float amplitud, float duracion)
    {
        pulsoAmplitud = amplitud;
        pulsoHasta = Time.time + duracion;
    }

    void ActualizarVibracion()
    {
        float amp = Time.time < pulsoHasta ? pulsoAmplitud
                  : rampa > 0.01f ? Mathf.Lerp(0.04f, 0.3f, motor.VelocidadNormalizada) * rampa
                  : 0f;

        if (amp <= 0f && !vibrando) return;
        OVRInput.SetControllerVibration(amp > 0f ? 0.6f : 0f, amp, mano);
        vibrando = amp > 0f;
    }

    void OnDisable()
    {
        if (vibrando) OVRInput.SetControllerVibration(0f, 0f, mano);
        vibrando = false;
    }
}
