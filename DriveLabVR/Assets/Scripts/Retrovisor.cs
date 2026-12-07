using UnityEngine;

// Espejo retrovisor interior: una cámara mira hacia atrás y dibuja en una textura de baja resolución.
// Se actualiza un cuadro sí y otro no para cuidar el rendimiento en VR.
[RequireComponent(typeof(Camera))]
public class Retrovisor : MonoBehaviour
{
    public Renderer espejo;
    public int ancho = 320, alto = 96;
    public int cadaNCuadros = 2;
    Camera cam;
    RenderTexture rt;

    void Start()
    {
        cam = GetComponent<Camera>();
        rt = new RenderTexture(ancho, alto, 16) { name = "Retrovisor" };
        cam.targetTexture = rt;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        if (espejo != null) espejo.material.mainTexture = rt;
    }

    void LateUpdate()
    {
        cam.enabled = Time.frameCount % Mathf.Max(1, cadaNCuadros) == 0;
    }

    void OnDestroy() { if (rt != null) rt.Release(); }
}
