using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Envía la telemetría del auto a la API (FastAPI en Docker) y los resultados de cada sesión.
public class TelemetriaCliente : MonoBehaviour
{
    public string apiUrl = "http://localhost:8000";
    public float intervalo = 0.5f;
    public AutoController auto;

    public bool Conectado { get; private set; }
    float proximoIntento;

    [System.Serializable]
    class Lectura
    {
        public string sesion_id, modo, fuente = "unity";
        public float t, velocidad_kmh, rpm, acelerador, freno, volante, x, z;
        public int marcha, vuelta, limite_kmh;
    }

    void Start() { StartCoroutine(Bucle()); }

    public void NuevaSesion() { proximoIntento = 0; }

    IEnumerator Bucle()
    {
        var espera = new WaitForSeconds(intervalo);
        while (true)
        {
            yield return espera;
            var g = GestorSesion.Instancia;
            if (g == null || auto == null) continue;
            if (g.modo != GestorSesion.Modo.Escuela && g.modo != GestorSesion.Modo.Pista) continue;
            if (!Conectado && Time.time < proximoIntento) continue;

            var l = new Lectura
            {
                sesion_id = g.sesionId, modo = g.modo == GestorSesion.Modo.Escuela ? "escuela" : "pista",
                t = Time.time, velocidad_kmh = auto.velocidadKmh, rpm = auto.rpm, acelerador = auto.acelerador,
                freno = auto.freno, volante = auto.volante, x = auto.transform.position.x, z = auto.transform.position.z,
                marcha = auto.marcha, vuelta = g.VueltaActual, limite_kmh = g.limiteActual
            };
            yield return Post("/telemetria", JsonUtility.ToJson(l), null);
        }
    }

    public void EnviarResultado(string json) { StartCoroutine(Post("/sesiones", json, null)); }

    public IEnumerator Post(string ruta, string json, System.Action<string> alResponder)
    {
        using (var req = new UnityWebRequest(apiUrl + ruta, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = ruta.StartsWith("/ia") ? 15 : 2;
            yield return req.SendWebRequest();
            bool ok = req.result == UnityWebRequest.Result.Success;
            Conectado = ok;
            if (!ok) proximoIntento = Time.time + 5f;
            alResponder?.Invoke(ok ? req.downloadHandler.text : null);
        }
    }
}
