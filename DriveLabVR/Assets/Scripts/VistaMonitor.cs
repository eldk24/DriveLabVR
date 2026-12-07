using UnityEngine;
using UnityEngine.XR;

// Vista amplia en el monitor: muestra en la ventana Game de Unity (pantalla completa con Shift+Espacio)
// una cámara de 85° desde los ojos del piloto, como en los simuladores de carreras.
// El visor / Meta XR Simulator sigue mostrando la vista VR normal. Tecla V: activar / desactivar.
[RequireComponent(typeof(Camera))]
public class VistaMonitor : MonoBehaviour
{
    public bool activa = true;
    Camera cam;

    void Start() { cam = GetComponent<Camera>(); Aplicar(); }

    void Update()
    {
        if (EntradaTeclado.Presionar(KeyCode.V) || Mando.Presionar(Mando.Boton.Back)) { activa = !activa; Aplicar(); }
    }

    void Aplicar()
    {
        cam.enabled = activa;
        XRSettings.gameViewRenderMode = activa ? GameViewRenderMode.None : GameViewRenderMode.LeftEye;
    }

    void OnDisable() { XRSettings.gameViewRenderMode = GameViewRenderMode.LeftEye; }
}
