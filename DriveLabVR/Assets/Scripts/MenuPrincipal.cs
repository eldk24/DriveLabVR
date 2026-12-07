using UnityEngine;

// Menú principal en VR: dos tarjetas (Escuela de manejo / Pista libre) con marco de neón.
// W/S o ↑/↓ (o el stick) eligen; ENTER, ESPACIO o el botón A confirman.
public class MenuPrincipal : MonoBehaviour
{
    public GameObject contenido;
    public Transform[] tarjetas;
    public Transform marco;
    public Renderer marcoRender;
    int sel;
    float ultimoStick;
    Vector3[] escalaBase;
    float visibleDesde;

    void Start()
    {
        escalaBase = new Vector3[tarjetas.Length];
        for (int i = 0; i < tarjetas.Length; i++) escalaBase[i] = tarjetas[i].localScale;
    }

    void Update()
    {
        var g = GestorSesion.Instancia;
        bool visible = g != null && g.modo == GestorSesion.Modo.Menu;
        if (contenido.activeSelf != visible) { contenido.SetActive(visible); visibleDesde = Time.time; }
        if (!visible) return;

        float stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick).y + OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).y + Mando.StickIzqY;
        bool arriba = EntradaTeclado.Presionar(KeyCode.W) || EntradaTeclado.Presionar(KeyCode.UpArrow) || (stick > 0.6f && Time.time - ultimoStick > 0.3f);
        bool abajo = EntradaTeclado.Presionar(KeyCode.S) || EntradaTeclado.Presionar(KeyCode.DownArrow) || (stick < -0.6f && Time.time - ultimoStick > 0.3f);
        if (Mathf.Abs(stick) > 0.6f && (arriba || abajo)) ultimoStick = Time.time;
        arriba |= Mando.Presionar(Mando.Boton.Arriba);
        abajo |= Mando.Presionar(Mando.Boton.Abajo);
        if (arriba) sel = 0;
        if (abajo) sel = 1;
        bool ok = EntradaTeclado.Presionar(KeyCode.Return) || EntradaTeclado.Presionar(KeyCode.Space) ||
                  OVRInput.GetDown(OVRInput.Button.One) || OVRInput.GetDown(OVRInput.Button.Three) ||
                  Mando.Presionar(Mando.Boton.A) || Mando.Presionar(Mando.Boton.Start);
        if (ok && Time.time - visibleDesde > 0.4f) { if (sel == 0) g.IniciarEscuela(); else g.IniciarPista(); return; }

        // Animación: el marco se desliza a la tarjeta elegida y late suavemente
        float t = 1f - Mathf.Exp(-14f * Time.deltaTime);
        Vector3 destino = tarjetas[sel].localPosition; destino.z = marco.localPosition.z;
        marco.localPosition = Vector3.Lerp(marco.localPosition, destino, t);
        float pulso = 1f + 0.015f * Mathf.Sin(Time.time * 5f);
        marco.localScale = new Vector3(Mathf.Abs(marco.localScale.x), marco.localScale.y, 1f);
        for (int i = 0; i < tarjetas.Length; i++)
            tarjetas[i].localScale = Vector3.Lerp(tarjetas[i].localScale, escalaBase[i] * (i == sel ? 1.045f * pulso : 1f), t);
        if (marcoRender != null)
        {
            var c = marcoRender.material.color; c.a = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f); marcoRender.material.color = c;
        }
    }
}
