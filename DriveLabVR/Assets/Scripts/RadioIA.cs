using UnityEngine;

// Pide a la API (que llama a OpenAI) el mensaje del instructor o del ingeniero de pista.
// Si la API no responde, muestra un mensaje local para que la demo nunca se quede muda.
public class RadioIA : MonoBehaviour
{
    public TelemetriaCliente cliente;
    public HudCabina hud;
    public AudioSource pitido;

    [System.Serializable] class Pedido { public string sesion_id, modo, evento, datos; }
    [System.Serializable] class Respuesta { public string mensaje; }

    int pedidoActual;

    public void Pedir(string evento, string datosJson, string mensajeLocal)
    {
        var g = GestorSesion.Instancia;
        if (!string.IsNullOrEmpty(mensajeLocal)) Mostrar(mensajeLocal);
        if (cliente == null) return;

        int id = ++pedidoActual;
        string modo = evento.Contains("escuela") || evento == "infraccion" ? "escuela" : "pista";
        if (g != null && g.modo == GestorSesion.Modo.Escuela) modo = "escuela";
        var p = new Pedido { sesion_id = g != null ? g.sesionId : "", modo = modo, evento = evento, datos = datosJson };
        StartCoroutine(cliente.Post("/ia/radio", JsonUtility.ToJson(p), texto =>
        {
            if (string.IsNullOrEmpty(texto) || id != pedidoActual) return;
            var r = JsonUtility.FromJson<Respuesta>(texto);
            if (r != null && !string.IsNullOrEmpty(r.mensaje))
                Mostrar((modo == "escuela" ? "Instructor IA: " : "Ingeniero IA: ") + r.mensaje);
        }));
    }

    void Mostrar(string texto)
    {
        hud?.Radio(texto);
        if (pitido != null) pitido.Play();
    }
}
