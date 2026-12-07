using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Menú "DriveLab VR > Backend": levanta y controla el backend en Docker (API, MQTT, sensor IoT y n8n)
// sin salir de Unity. La salida de cada comando se muestra en la consola y se guarda en backend/ultimo_comando.log.
public static class BackendDocker
{
    static readonly ConcurrentQueue<string> mensajes = new ConcurrentQueue<string>();
    static bool escuchando;

    static string CarpetaBackend => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "backend"));
    static string Log => Path.Combine(CarpetaBackend, "ultimo_comando.log");

    static string Docker()
    {
        string[] rutas = { @"C:\Program Files\Docker\Docker\resources\bin\docker.exe", "/usr/local/bin/docker", "/usr/bin/docker" };
        foreach (var r in rutas) if (File.Exists(r)) return r;
        return "docker";
    }

    [MenuItem("DriveLab VR/Backend/1. Levantar backend (Docker Compose)", false, 100)]
    public static void Levantar()
    {
        string env = Path.Combine(CarpetaBackend, ".env");
        if (!File.Exists(env)) File.Copy(Path.Combine(CarpetaBackend, ".env.example"), env);
        Directory.CreateDirectory(Path.Combine(CarpetaBackend, "reportes"));
        AbrirDockerDesktopSiHaceFalta();
        Ejecutar("compose up -d --build", "Levantar backend");
    }

    [MenuItem("DriveLab VR/Backend/2. Estado de los contenedores", false, 101)]
    public static void Estado() => Ejecutar("compose ps", "Estado");

    [MenuItem("DriveLab VR/Backend/3. Ejecutar pruebas de la API (CI local)", false, 102)]
    public static void Pruebas() => Ejecutar("compose run --rm --no-deps api python -m pytest -v tests", "Pruebas");

    [MenuItem("DriveLab VR/Backend/4. Ver logs (API, sensor, n8n)", false, 103)]
    public static void Logs() => Ejecutar("compose logs --tail 60 api sensor-pulso n8n", "Logs");

    // Envía una sesión de ejemplo a la API: prueba la cadena API → n8n (RPA) → IA → reporte en backend/reportes
    [MenuItem("DriveLab VR/Backend/5. Probar flujo completo (sesión de prueba)", false, 104)]
    public static async void ProbarFlujo()
    {
        Escuchar();
        var http = new System.Net.Http.HttpClient { Timeout = System.TimeSpan.FromSeconds(30) };
        var sb = new StringBuilder($"[{System.DateTime.Now:HH:mm:ss}] Prueba del flujo completo\n");
        async System.Threading.Tasks.Task Paso(string nombre, System.Func<System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage>> f)
        {
            try { var r = await f(); sb.AppendLine($"{nombre}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}"); }
            catch (System.Exception e) { sb.AppendLine($"{nombre}: ERROR {e.Message}"); }
        }
        System.Net.Http.StringContent Json(string j) => new System.Net.Http.StringContent(j, Encoding.UTF8, "application/json");
        string id = "PRUEBA-" + System.DateTime.Now.ToString("HHmmss");
        await Paso("GET /salud", () => http.GetAsync("http://localhost:8000/salud"));
        await Paso("POST /telemetria", () => http.PostAsync("http://localhost:8000/telemetria", Json("{\"sesion_id\":\"" + id + "\",\"modo\":\"escuela\",\"velocidad_kmh\":47,\"rpm\":4200,\"limite_kmh\":30}")));
        await Paso("POST /ia/radio", () => http.PostAsync("http://localhost:8000/ia/radio", Json("{\"sesion_id\":\"" + id + "\",\"modo\":\"escuela\",\"evento\":\"infraccion\",\"datos\":\"{\\\"infraccion\\\":\\\"Exceso de velocidad: 47 km/h en zona de 30\\\",\\\"limite_kmh\\\":30}\"}")));
        await Paso("POST /sesiones", () => http.PostAsync("http://localhost:8000/sesiones", Json("{\"sesion_id\":\"" + id + "\",\"alumno\":\"Alumno Demo\",\"modo\":\"escuela\",\"nota\":12,\"aprobado\":false,\"infracciones\":[\"Exceso de velocidad: 47 km/h en zona de 30\",\"Pasó la luz roja\",\"No cedió el paso al peatón\"],\"velocidad_max_kmh\":61,\"duracion_s\":184}")));
        await System.Threading.Tasks.Task.Delay(6000);
        await Paso("GET /iot/estado", () => http.GetAsync("http://localhost:8000/iot/estado"));
        await Paso("GET /telegram/estado", () => http.GetAsync("http://localhost:8000/telegram/estado"));
        string carpeta = Path.Combine(CarpetaBackend, "reportes");
        sb.AppendLine("Reportes generados por n8n:");
        if (Directory.Exists(carpeta)) foreach (var f in Directory.GetFiles(carpeta)) sb.AppendLine(" - " + Path.GetFileName(f));
        File.WriteAllText(Log, sb.ToString());
        mensajes.Enqueue("DriveLab · Prueba del flujo completo\n" + sb);
    }

    [MenuItem("DriveLab VR/Backend/Abrir dashboard de telemetría", false, 120)]
    public static void Dashboard() => Application.OpenURL("http://localhost:8000");

    [MenuItem("DriveLab VR/Backend/Abrir n8n (RPA)", false, 121)]
    public static void N8n() => Application.OpenURL("http://localhost:5678");

    [MenuItem("DriveLab VR/Backend/Abrir carpeta de reportes", false, 122)]
    public static void Reportes() => EditorUtility.RevealInFinder(Path.Combine(CarpetaBackend, "reportes"));

    [MenuItem("DriveLab VR/Backend/Detener backend", false, 140)]
    public static void Detener() => Ejecutar("compose down", "Detener");

    static void AbrirDockerDesktopSiHaceFalta()
    {
        string app = @"C:\Program Files\Docker\Docker\Docker Desktop.exe";
        if (Process.GetProcessesByName("Docker Desktop").Length == 0 && File.Exists(app))
        {
            Process.Start(new ProcessStartInfo(app) { UseShellExecute = true });
            Debug.Log("DriveLab: iniciando Docker Desktop…");
        }
    }

    static void Ejecutar(string args, string titulo)
    {
        Escuchar();
        var sb = new StringBuilder();
        File.WriteAllText(Log, $"[{System.DateTime.Now:HH:mm:ss}] docker {args}\n");
        var psi = new ProcessStartInfo(Docker(), args)
        {
            WorkingDirectory = CarpetaBackend, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        DataReceivedEventHandler h = (s, e) => { if (e.Data != null) lock (sb) { sb.AppendLine(e.Data); File.AppendAllText(Log, e.Data + "\n"); } };
        p.OutputDataReceived += h; p.ErrorDataReceived += h;
        p.Exited += (s, e) =>
        {
            string fin = $"[{System.DateTime.Now:HH:mm:ss}] FIN ({titulo}) código {p.ExitCode}";
            File.AppendAllText(Log, fin + "\n");
            lock (sb) mensajes.Enqueue($"DriveLab · {titulo} terminó con código {p.ExitCode}\n{Recorte(sb.ToString())}");
        };
        try
        {
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            Debug.Log($"DriveLab · {titulo}: docker {args} (en curso…)");
        }
        catch (System.Exception ex)
        {
            File.AppendAllText(Log, "ERROR: " + ex.Message + "\n");
            Debug.LogError("DriveLab: no se pudo ejecutar Docker. ¿Está instalado Docker Desktop? " + ex.Message);
        }
    }

    static string Recorte(string s) => s.Length > 6000 ? "…" + s.Substring(s.Length - 6000) : s;

    static void Escuchar()
    {
        if (escuchando) return;
        escuchando = true;
        EditorApplication.update += () =>
        {
            while (mensajes.TryDequeue(out var m))
                if (m.Contains("código 0")) Debug.Log(m); else Debug.LogWarning(m);
        };
    }
}
