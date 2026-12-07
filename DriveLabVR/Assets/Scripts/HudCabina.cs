using UnityEngine;

// Tablero dentro de la cabina: velocímetro, información del modo, radio (IA) y panel central.
public class HudCabina : MonoBehaviour
{
    public AutoController auto;
    public TelemetriaCliente telemetria;
    public TextMesh velocimetro, marcha, info, radio, alerta, centro, estadoRed, cronometro;
    public GameObject[] paneles;   // fondos del HUD que se ocultan en el menú
    public Renderer fondoCentro;
    public Transform agujaRpm;
    public Transform flecha;

    float finAlerta;

    void Update()
    {
        var g = GestorSesion.Instancia;
        if (auto != null)
        {
            if (velocimetro) velocimetro.text = $"{auto.velocidadKmh:0}";
            if (marcha) marcha.text = auto.velocidadKmh < 1f ? "N" : auto.marcha.ToString();
            if (agujaRpm) agujaRpm.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(120f, -120f, auto.rpm / 8000f));
            if (velocimetro && g != null && g.modo == GestorSesion.Modo.Escuela)
                velocimetro.color = auto.velocidadKmh > g.limiteActual + 5 ? new Color(1f, 0.25f, 0.25f) : Color.white;
            else if (velocimetro) velocimetro.color = Color.white;
        }
        if (info && g != null) info.text = g.TextoInfo();
        if (cronometro && g != null) cronometro.text = g.TextoCronometro();
        if (paneles != null && g != null)
        {
            bool enCarrera = g.modo == GestorSesion.Modo.Escuela || g.modo == GestorSesion.Modo.Pista;
            foreach (var p in paneles) if (p != null && p.activeSelf != enCarrera) p.SetActive(enCarrera);
        }
        if (flecha != null && g != null && auto != null)
        {
            Vector3? objetivo = g.ObjetivoActual();
            flecha.gameObject.SetActive(objetivo.HasValue);
            if (objetivo.HasValue)
            {
                Vector3 dir = auto.transform.InverseTransformPoint(objetivo.Value); dir.y = 0;
                if (dir.sqrMagnitude > 0.01f) flecha.localRotation = Quaternion.LookRotation(dir.normalized);
            }
        }
        if (alerta) alerta.gameObject.SetActive(Time.time < finAlerta);
        if (estadoRed && telemetria != null)
        {
            estadoRed.text = telemetria.Conectado ? "API: en línea" : "API: sin conexión";
            estadoRed.color = telemetria.Conectado ? new Color(0.3f, 1f, 0.5f) : new Color(1f, 0.6f, 0.2f);
        }
    }

    public void Centro(string texto)
    {
        if (centro) centro.text = texto;
        bool visible = !string.IsNullOrEmpty(texto);
        if (centro) centro.gameObject.SetActive(visible);
        if (fondoCentro) fondoCentro.gameObject.SetActive(visible);
    }

    public void Radio(string texto)
    {
        if (radio) radio.text = Ajustar(texto, 46);
    }

    public void Alerta(string texto)
    {
        if (alerta) { alerta.text = Ajustar(texto, 40); finAlerta = Time.time + 3.5f; }
    }

    // TextMesh no corta líneas solo: lo hacemos por palabras
    public static string Ajustar(string t, int max)
    {
        if (string.IsNullOrEmpty(t)) return "";
        var sb = new System.Text.StringBuilder();
        int largo = 0;
        foreach (var palabra in t.Split(' '))
        {
            if (largo + palabra.Length > max && largo > 0) { sb.Append('\n'); largo = 0; }
            else if (largo > 0) { sb.Append(' '); largo++; }
            sb.Append(palabra); largo += palabra.Length;
        }
        return sb.ToString();
    }
}
