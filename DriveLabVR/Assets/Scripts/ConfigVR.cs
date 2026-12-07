using UnityEngine;

// Ajustes de VR al iniciar: la cabeza parte desde la posición del asiento y se baja la resolución
// del ojo para mantener buenos FPS en laptops sin tarjeta gráfica dedicada.
public class ConfigVR : MonoBehaviour
{
    [Range(0.5f, 1f)] public float escalaResolucion = 0.75f;

    void Start()
    {
        if (OVRManager.instance != null)
            OVRManager.instance.trackingOriginType = OVRManager.TrackingOrigin.EyeLevel;
        UnityEngine.XR.XRSettings.eyeTextureResolutionScale = escalaResolucion;
        Invoke(nameof(Recentrar), 0.5f);
    }

    void Recentrar()
    {
        if (OVRManager.display != null) OVRManager.display.RecenterPose();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.C) || OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick)) Recentrar();
    }
}
