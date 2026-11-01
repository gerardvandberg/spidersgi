using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Vibración del mando: pulsos al disparar/enganchar y vibración continua según la velocidad al tirar.
/// Usa la API de XR de Unity, que funciona con cualquier runtime OpenXR (OVRInput solo vibra con el runtime de Meta).
/// </summary>
public partial class GrappleHand
{
    // Amplitud (0..1) y duración (s) de cada pulso
    const float AmplitudPulsoDisparo = 0.25f, DuracionPulsoDisparo = 0.08f;
    const float AmplitudPulsoEnganche = 0.8f, DuracionPulsoEnganche = 0.1f;

    // Vibración continua al tirar: de parado a velocidad máxima
    const float AmplitudTironMinima = 0.04f, AmplitudTironMaxima = 0.3f;

    float pulsoHasta;

    InputDevice Mando => InputDevices.GetDeviceAtXRNode(manoIzquierda ? XRNode.LeftHand : XRNode.RightHand);

    void PulsoDisparo() => Pulso(AmplitudPulsoDisparo, DuracionPulsoDisparo);
    void PulsoEnganche() => Pulso(AmplitudPulsoEnganche, DuracionPulsoEnganche);

    void Pulso(float amplitud, float duracion)
    {
        Mando.SendHapticImpulse(0, amplitud, duracion);
        pulsoHasta = Time.time + duracion;
    }

    void ActualizarVibracion()
    {
        // Cada impulso sustituye al anterior: no se pisa un pulso mientras dura
        if (Time.time < pulsoHasta || rampa <= 0.01f) return;
        float amplitud = Mathf.Lerp(AmplitudTironMinima, AmplitudTironMaxima, motor.VelocidadNormalizada) * rampa;
        Mando.SendHapticImpulse(0, amplitud, Time.deltaTime * 2f); // dura hasta el siguiente frame
    }

    void OnDisable() => Mando.StopHaptics();
}
