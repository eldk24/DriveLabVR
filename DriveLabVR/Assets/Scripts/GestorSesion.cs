using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Controla el menú, el modo Escuela de Manejo, el modo Pista y los resultados de cada sesión.
public class GestorSesion : MonoBehaviour
{
    public static GestorSesion Instancia;
    public enum Modo { Menu, Escuela, Pista, Resultados }

    [Header("Referencias")]
    public AutoController auto;
    public HudCabina hud;
    public RadioIA radio;
    public TelemetriaCliente telemetria;
    public Fantasma fantasma;
    public Iluminacion iluminacion;
    public Light[] farosAuto;
    public Transform posicionMenu, salidaEscuela, salidaPista;
    public PuntoControl[] rutaEscuela;
    public GameObject[] marcadoresRuta;

    [Header("Reglas")]
    public string alumno = "Alumno DriveLab";
    public int limiteBaseEscuela = 50;
    public int notaMaxima = 20;
    public int notaAprobatoria = 14;
    public int vueltasSesion = 2;
    public int sectoresPista = 3;

    [Header("Estado")]
    public Modo modo = Modo.Menu;
    public string sesionId = "";
    public int limiteActual;

    // Escuela
    int siguientePunto;
    readonly List<string> infracciones = new List<string>();
    int puntosPerdidos;
    ZonaVelocidad zonaActual;
    float tiempoExceso, ultimaMultaVelocidad = -99f, ultimoChoque = -99f;

    // Pista
    int vuelta, sectorEsperado;
    float inicioVuelta, inicioSector;
    float[] sectoresVuelta, mejoresSectores;
    readonly List<float> tiemposVuelta = new List<float>();
    float mejorVuelta = float.MaxValue, ultimaVuelta;
    int contactosMuro;

    // Comunes
    float inicioSesion, velocidadMax;
    Modo ultimoModo = Modo.Escuela;

    void Awake() { Instancia = this; }

    void Start()
    {
        IrAlMenu();
        if (auto != null) auto.AlChocar += AlChocar;
    }

    void Update()
    {
        // ---- Teclas generales (el menú principal tiene su propio script) ----
        bool menu = EntradaTeclado.Presionar(KeyCode.Escape) || EntradaTeclado.Presionar(KeyCode.M) || OVRInput.GetDown(OVRInput.Button.Start) || Mando.Presionar(Mando.Boton.Start);
        bool reiniciar = EntradaTeclado.Presionar(KeyCode.R) || OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick) || Mando.Presionar(Mando.Boton.Y);

        if (modo == Modo.Menu) return;
        if (modo == Modo.Resultados)
        {
            if (reiniciar) { if (ultimoModo == Modo.Escuela) IniciarEscuela(); else IniciarPista(); }
            else if (menu || EntradaTeclado.Presionar(KeyCode.Return) || EntradaTeclado.Presionar(KeyCode.Space) || OVRInput.GetDown(OVRInput.Button.One) || Mando.Presionar(Mando.Boton.A)) IrAlMenu();
            return;
        }
        if (menu) { IrAlMenu(); return; }
        if (reiniciar) { if (modo == Modo.Escuela) IniciarEscuela(); else IniciarPista(); return; }

        velocidadMax = Mathf.Max(velocidadMax, auto.velocidadKmh);
        if (modo == Modo.Escuela) ControlVelocidad();
    }

    // ================= MENÚ =================
    public void IrAlMenu()
    {
        modo = Modo.Menu;
        if (fantasma != null) fantasma.Detener();
        auto.Teletransportar(posicionMenu.position, posicionMenu.rotation);
        auto.controlHabilitado = false;
        MostrarRuta(-1);
        hud.Centro("");
        iluminacion?.Aplicar(true);
        hud.Radio("Bienvenido a DriveLab VR. Elige un modo para empezar.");
    }

    void NuevaSesion(Modo m)
    {
        modo = m; ultimoModo = m;
        sesionId = System.DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + (m == Modo.Escuela ? "ESC" : "PIS");
        inicioSesion = Time.time;
        velocidadMax = 0;
        auto.controlHabilitado = true;
        hud.Centro("");
        if (telemetria != null) telemetria.NuevaSesion();
    }

    // ================= ESCUELA DE MANEJO =================
    public void IniciarEscuela()
    {
        if (fantasma != null) fantasma.Detener();
        auto.Teletransportar(salidaEscuela.position, salidaEscuela.rotation);
        auto.velocidadMaxKmh = 80f;
        iluminacion?.Aplicar(false);
        NuevaSesion(Modo.Escuela);
        siguientePunto = 0; infracciones.Clear(); puntosPerdidos = 0;
        zonaActual = null; tiempoExceso = 0;
        MostrarRuta(0);
        hud.Radio("Instructor: Sigue los arcos verdes. W acelera, S frena, A/D giras y E retrocede.");
        radio?.Pedir("inicio_escuela", "{\"ruta\":" + rutaEscuela.Length + "}", null);
    }

    void ControlVelocidad()
    {
        limiteActual = zonaActual != null ? zonaActual.limiteKmh : limiteBaseEscuela;
        if (auto.velocidadKmh > limiteActual + 5f) tiempoExceso += Time.deltaTime;
        else tiempoExceso = 0;
        if (tiempoExceso > 1.5f && Time.time - ultimaMultaVelocidad > 8f)
        {
            ultimaMultaVelocidad = Time.time;
            RegistrarInfraccion($"Exceso de velocidad: {auto.velocidadKmh:0} km/h en zona de {limiteActual}", 2);
        }
    }

    public void EntrarZona(ZonaVelocidad z)
    {
        if (modo != Modo.Escuela) return;
        zonaActual = z;
        hud.Radio($"Instructor: Entras a {z.nombre}. Límite {z.limiteKmh} km/h.");
    }
    public void SalirZona(ZonaVelocidad z) { if (zonaActual == z) zonaActual = null; }

    public void RegistrarInfraccion(string texto, int penalidad)
    {
        if (modo != Modo.Escuela) return;
        infracciones.Add(texto);
        puntosPerdidos += penalidad;
        Mando.Vibrar(0.35f + penalidad * 0.06f, 0.3f);
        hud.Alerta("INFRACCIÓN: " + texto + $"  (-{penalidad})");
        string datos = JsonUtility.ToJson(new EventoInfraccion { infraccion = texto, penalidad = penalidad, velocidad_kmh = auto.velocidadKmh, limite_kmh = limiteActual, total_infracciones = infracciones.Count });
        radio?.Pedir("infraccion", datos, "Instructor: " + texto + ". Ten más cuidado.");
    }

    void AlChocar(Collision c)
    {
        if (c.relativeVelocity.magnitude > 2f) Mando.Vibrar(Mathf.Clamp01(c.relativeVelocity.magnitude / 15f), 0.35f);
        if (c.collider.GetComponentInParent<Peaton>() != null) return;   // lo registra el peatón
        if (modo == Modo.Escuela && Time.time - ultimoChoque > 2.5f)
        {
            ultimoChoque = Time.time;
            RegistrarInfraccion("Choque contra " + c.collider.name, 3);
        }
        else if (modo == Modo.Pista && Time.time - ultimoChoque > 1f)
        {
            ultimoChoque = Time.time;
            contactosMuro++;
        }
    }

    void FinalizarEscuela()
    {
        modo = Modo.Resultados;
        auto.controlHabilitado = false;
        MostrarRuta(-1);
        int nota = Mathf.Max(0, notaMaxima - puntosPerdidos);
        bool aprobado = nota >= notaAprobatoria;
        var r = BaseResultado("escuela");
        r.nota = nota; r.aprobado = aprobado; r.infracciones = infracciones.ToArray();
        string lista = infracciones.Count == 0 ? "Sin infracciones" : string.Join("\n", infracciones.Take(6).Select(i => "- " + i));
        hud.Centro($"SIMULACRO TERMINADO\n\nNota: {nota}/20  {(aprobado ? "APROBADO" : "DESAPROBADO")}\n\n{lista}\n\n[ENTER] Menú principal   [R] Repetir");
        EnviarResultado(r, aprobado ? "Instructor: ¡Felicitaciones, aprobaste el simulacro!" : "Instructor: Debes practicar más antes del examen.");
    }

    // ================= PISTA =================
    public void IniciarPista()
    {
        auto.Teletransportar(salidaPista.position, salidaPista.rotation);
        auto.velocidadMaxKmh = 230f;
        iluminacion?.Aplicar(true);
        NuevaSesion(Modo.Pista);
        vuelta = 0; sectorEsperado = 0; contactosMuro = 0; ultimaVuelta = 0;
        tiemposVuelta.Clear();
        sectoresVuelta = new float[sectoresPista];
        if (mejoresSectores == null || mejoresSectores.Length != sectoresPista)
            mejoresSectores = Enumerable.Repeat(float.MaxValue, sectoresPista).ToArray();
        MostrarRuta(-1);
        hud.Radio("Ingeniero: Bienvenido a Las Vegas. Cruza la meta para iniciar la vuelta 1.");
        radio?.Pedir("inicio_pista", "{\"vueltas\":" + vueltasSesion + "}", null);
    }

    public void CruzoPunto(PuntoControl p)
    {
        if (p.tipo == PuntoControl.Tipo.RutaEscuela && modo == Modo.Escuela)
        {
            if (p.indice != siguientePunto) return;
            siguientePunto++;
            if (siguientePunto >= rutaEscuela.Length) { FinalizarEscuela(); return; }
            MostrarRuta(siguientePunto);
            hud.Radio($"Instructor: Bien. Punto {siguientePunto}/{rutaEscuela.Length}. Continúa al siguiente arco.");
        }
        else if (p.tipo == PuntoControl.Tipo.SectorPista && modo == Modo.Pista)
        {
            if (p.indice != sectorEsperado) return;
            float ahora = Time.time;
            if (p.indice == 0)
            {
                if (vuelta > 0) CerrarVuelta(ahora);
                if (modo != Modo.Pista) return;
                vuelta++;
                inicioVuelta = ahora; inicioSector = ahora;
                fantasma?.IniciarVuelta();
                if (vuelta == 1) hud.Radio("Ingeniero: ¡Vuelta 1 en marcha! Empuja.");
            }
            else
            {
                sectoresVuelta[p.indice - 1] = ahora - inicioSector;
                inicioSector = ahora;
            }
            sectorEsperado = (p.indice + 1) % sectoresPista;
        }
    }

    void CerrarVuelta(float ahora)
    {
        float t = ahora - inicioVuelta;
        sectoresVuelta[sectoresPista - 1] = ahora - inicioSector;
        tiemposVuelta.Add(t); ultimaVuelta = t;
        bool mejor = t < mejorVuelta;
        if (mejor) mejorVuelta = t;
        int peorSector = 0; float perdida = -1;
        for (int i = 0; i < sectoresPista; i++)
        {
            float d = sectoresVuelta[i] - mejoresSectores[i];
            if (mejoresSectores[i] < float.MaxValue && d > perdida) { perdida = d; peorSector = i; }
            mejoresSectores[i] = Mathf.Min(mejoresSectores[i], sectoresVuelta[i]);
        }
        fantasma?.TerminarVuelta(mejor);

        var ev = new EventoVuelta
        {
            vuelta = vuelta, tiempo_s = t, mejor_vuelta_s = mejorVuelta, es_mejor = mejor,
            sectores_s = (float[])sectoresVuelta.Clone(), sector_mas_lento = peorSector + 1,
            perdida_s = Mathf.Max(0, perdida), velocidad_max_kmh = velocidadMax, contactos_muro = contactosMuro
        };
        string local = mejor ? $"Ingeniero: ¡Vuelta rápida! {Formato(t)}." :
            $"Ingeniero: {Formato(t)}. Pierdes {Mathf.Max(0, perdida):0.00}s en el sector {peorSector + 1}.";
        radio?.Pedir("vuelta", JsonUtility.ToJson(ev), local);
        hud.Alerta($"VUELTA {vuelta}: {Formato(t)}{(mejor ? "  ¡MEJOR!" : "")}");

        if (vuelta >= vueltasSesion) FinalizarPista();
    }

    void FinalizarPista()
    {
        modo = Modo.Resultados;
        auto.controlHabilitado = false;
        fantasma?.Detener();
        var r = BaseResultado("pista");
        r.tiempos_vuelta = tiemposVuelta.ToArray();
        r.mejor_vuelta_s = mejorVuelta;
        r.mejores_sectores_s = (float[])mejoresSectores.Clone();
        r.contactos_muro = contactosMuro;
        string vueltas = string.Join("\n", tiemposVuelta.Select((t, i) => $"V{i + 1}: {Formato(t)}"));
        hud.Centro($"SESIÓN TERMINADA\n\n{vueltas}\n\nMejor vuelta: {Formato(mejorVuelta)}\nContactos con el muro: {contactosMuro}\n\n[ENTER] Menú principal   [R] Repetir");
        EnviarResultado(r, $"Ingeniero: Sesión cerrada. Tu mejor vuelta fue {Formato(mejorVuelta)}.");
    }

    // ================= Comunes =================
    ResultadoSesion BaseResultado(string m) => new ResultadoSesion
    {
        sesion_id = sesionId, alumno = alumno, modo = m,
        duracion_s = Time.time - inicioSesion, velocidad_max_kmh = velocidadMax,
        fecha = System.DateTime.Now.ToString("s")
    };

    void EnviarResultado(ResultadoSesion r, string mensajeLocal)
    {
        string json = JsonUtility.ToJson(r);
        telemetria?.EnviarResultado(json);
        radio?.Pedir("fin_" + r.modo, json, mensajeLocal);
    }

    void MostrarRuta(int activo)
    {
        if (marcadoresRuta == null) return;
        for (int i = 0; i < marcadoresRuta.Length; i++)
            if (marcadoresRuta[i] != null) marcadoresRuta[i].SetActive(i == activo);
    }

    public string TextoInfo()
    {
        switch (modo)
        {
            case Modo.Escuela:
                return $"LÍMITE  {limiteActual} km/h\nPUNTO   {Mathf.Min(siguientePunto + 1, rutaEscuela.Length)} / {rutaEscuela.Length}\nFALTAS  {infracciones.Count}\nNOTA    {Mathf.Max(0, notaMaxima - puntosPerdidos)} / 20";
            case Modo.Pista:
                return $"POSICIÓN  1 / 1\nVUELTA    {Mathf.Clamp(vuelta, 1, vueltasSesion)} / {vueltasSesion}\nMEJOR   {Formato(mejorVuelta)}\nÚLTIMA  {(ultimaVuelta > 0 ? Formato(ultimaVuelta) : "--:--.---")}";
            default: return "";
        }
    }

    // Cronómetro grande arriba al centro (como en Gran Turismo)
    public string TextoCronometro()
    {
        if (modo == Modo.Pista) return vuelta > 0 ? Formato(Time.time - inicioVuelta) : "0:00.000";
        if (modo == Modo.Escuela) return Formato(Time.time - inicioSesion);
        return "";
    }

    public int VueltaActual => vuelta;

    // Siguiente punto de la ruta (para la flecha guía); en pista no hay flecha
    public Vector3? ObjetivoActual()
    {
        if (modo == Modo.Escuela && rutaEscuela != null && siguientePunto < rutaEscuela.Length)
            return rutaEscuela[siguientePunto].transform.position;
        return null;
    }
    public static string Formato(float s) => s >= float.MaxValue ? "--:--.---" : $"{(int)(s / 60)}:{s % 60:00.000}";
}

[System.Serializable]
public class ResultadoSesion
{
    public string sesion_id, alumno, modo, fecha;
    public float duracion_s, velocidad_max_kmh;
    public int nota; public bool aprobado; public string[] infracciones = new string[0];
    public float[] tiempos_vuelta = new float[0]; public float mejor_vuelta_s; public float[] mejores_sectores_s = new float[0];
    public int contactos_muro;
}

[System.Serializable]
public class EventoInfraccion { public string infraccion; public int penalidad; public float velocidad_kmh; public int limite_kmh; public int total_infracciones; }

[System.Serializable]
public class EventoVuelta
{
    public int vuelta; public float tiempo_s, mejor_vuelta_s; public bool es_mejor;
    public float[] sectores_s; public int sector_mas_lento; public float perdida_s, velocidad_max_kmh; public int contactos_muro;
}
