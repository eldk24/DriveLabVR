using UnityEngine;

// Cabeza del piloto: la cámara queda fija en el asiento (no avanza ni retrocede) y solo gira
// a la izquierda / derecha con las flechas, como cuando el piloto voltea la cabeza.
public class CabezaPiloto : MonoBehaviour
{
    public bool bloquearSeguimiento = true;   // en un visor real se puede desactivar para mirar libremente
    public float giroMaximo = 95f;
    public float velocidadGiro = 140f;
    public float suavizado = 10f;
    float objetivo, actual;
    Transform espacio;

    void Start()
    {
        var rig = GetComponentInChildren<OVRCameraRig>();
        if (rig != null) espacio = rig.trackingSpace;
        if (bloquearSeguimiento && OVRManager.instance != null)
        {
            OVRManager.instance.usePositionTracking = false;
            OVRManager.instance.useRotationTracking = false;
        }
    }

    bool conStick;

    void Update()
    {
        float d = 0f;
        if (EntradaTeclado.Mantener(KeyCode.LeftArrow)) d -= 1f;
        if (EntradaTeclado.Mantener(KeyCode.RightArrow)) d += 1f;
        if (d != 0f) objetivo = Mathf.Clamp(objetivo + d * velocidadGiro * Time.deltaTime, -giroMaximo, giroMaximo);
        else if (EntradaTeclado.Mantener(KeyCode.UpArrow) || EntradaTeclado.Mantener(KeyCode.DownArrow)) objetivo = 0f;   // mirar al frente
        // Mando: el stick derecho mueve la cabeza (al soltarlo vuelve al frente); R3 mira al frente
        float rx = Mando.StickDerX;
        if (Mathf.Abs(rx) > 0.01f) { objetivo = rx * giroMaximo; conStick = true; }
        else if (conStick) { objetivo = 0f; conStick = false; }
        if (Mando.Presionar(Mando.Boton.R3)) objetivo = 0f;
        actual = Mathf.Lerp(actual, objetivo, 1f - Mathf.Exp(-suavizado * Time.deltaTime));
        transform.localRotation = Quaternion.Euler(0f, actual, 0f);
    }

    void LateUpdate()
    {
        // Si el simulador aún mueve la cabeza, se cancela ese movimiento para que la vista quede fija en el asiento
        if (!bloquearSeguimiento || espacio == null) return;
        var rig = espacio.parent != null ? espacio.parent.GetComponent<OVRCameraRig>() : null;
        if (rig == null || rig.centerEyeAnchor == null) return;
        Quaternion inv = Quaternion.Inverse(rig.centerEyeAnchor.localRotation);
        espacio.localRotation = inv;
        espacio.localPosition = -(inv * rig.centerEyeAnchor.localPosition);
    }
}
