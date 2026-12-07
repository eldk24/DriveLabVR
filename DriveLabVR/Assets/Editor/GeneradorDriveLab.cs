using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Genera la escena completa de DriveLab VR: ciudad de la Escuela de Manejo, circuito de Pista,
// el auto con su cabina VR, el HUD y los gestores. Menú: DriveLab VR > Generar escena completa.
public static class GeneradorDriveLab
{
    const string RutaEscena = "Assets/Scenes/DriveLab.unity";
    static readonly Vector3 OrigenPista = new Vector3(520f, 0f, 0f);
    static Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Font fuente;
    static Material matTexto, matTextoHud;
    internal static List<Vector3> puntosPistaMundo = new List<Vector3>();
    static List<Vector3> rutaEscuelaMundo = new List<Vector3>();

    [MenuItem("DriveLab VR/Generar escena completa")]
    public static void Generar()
    {
        cache.Clear();
        ConfigurarTexturas();
        fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        System.IO.Directory.CreateDirectory("Assets/Materiales");
        matTexto = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Texto3D.mat");
        if (matTexto == null) { matTexto = new Material(Shader.Find("DriveLab/Texto3D")); AssetDatabase.CreateAsset(matTexto, "Assets/Materiales/Texto3D.mat"); }
        matTexto.mainTexture = fuente.material.mainTexture; matTexto.SetFloat("_ZTest", 4f); matTexto.renderQueue = 3000;
        matTextoHud = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/TextoHUD.mat");
        if (matTextoHud == null) { matTextoHud = new Material(Shader.Find("DriveLab/Texto3D")); AssetDatabase.CreateAsset(matTextoHud, "Assets/Materiales/TextoHUD.mat"); }
        matTextoHud.mainTexture = fuente.material.mainTexture; matTextoHud.SetFloat("_ZTest", 8f); matTextoHud.renderQueue = 4001;
        EditorUtility.SetDirty(matTexto); EditorUtility.SetDirty(matTextoHud);
        var escena = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var camPorDefecto = Camera.main; if (camPorDefecto) Object.DestroyImmediate(camPorDefecto.gameObject);

        Ambiente();
        var raizEscuela = new GameObject("Escuela de Manejo").transform;
        var gestorGO = new GameObject("DriveLab");
        var gestor = gestorGO.AddComponent<GestorSesion>();
        Escuela(raizEscuela, gestor);
        var raizPista = new GameObject("Circuito Las Vegas").transform;
        puntosPistaMundo = CircuitoVegas.Construir(raizPista, gestor);
        Menu(gestor);
        Auto(gestor);

        foreach (var r in new[] { raizEscuela, raizPista })
            foreach (var t in r.GetComponentsInChildren<Transform>())
                if (t.GetComponent<Peaton>() == null && t.GetComponentInParent<Peaton>() == null &&
                    t.GetComponentInParent<Semaforo>() == null && t.GetComponentInParent<PuntoControl>() == null && t.GetComponentInParent<PantallaGigante>() == null)
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        ConfigProyecto();
        Cielos(gestor);
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(escena, RutaEscena);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(RutaEscena, true) };
        Debug.Log("DriveLab VR: escena generada en " + RutaEscena);
    }

    // ------------------------------------------------------------------ Ambiente
    static void Ambiente()
    {
        var luz = Object.FindObjectOfType<Light>();
        luz.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        luz.intensity = 1.15f; luz.shadows = LightShadows.Hard; luz.color = new Color(1f, 0.96f, 0.88f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 140f; RenderSettings.fogEndDistance = 420f;
        RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.92f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.5f, 0.52f, 0.5f);
        RenderSettings.ambientGroundColor = new Color(0.28f, 0.3f, 0.25f);

        var suelo = GameObject.CreatePrimitive(PrimitiveType.Plane);
        suelo.name = "Suelo";
        suelo.transform.position = new Vector3(0f, 0.015f, 0f);
        suelo.transform.localScale = new Vector3(30f, 1f, 30f);
        suelo.GetComponent<Renderer>().sharedMaterial = Mat("Cesped", new Color(0.33f, 0.52f, 0.25f));
        GameObjectUtility.SetStaticEditorFlags(suelo, StaticEditorFlags.BatchingStatic);
    }

    // ------------------------------------------------------------------ Escuela de manejo
    static void Escuela(Transform raiz, GestorSesion g)
    {
        var asfalto = Mat("Asfalto", new Color(0.2f, 0.2f, 0.22f));
        var amarillo = Mat("LineaAmarilla", new Color(1f, 0.82f, 0.1f));
        var blanco = Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f));
        var vereda = Mat("Vereda", new Color(0.72f, 0.71f, 0.68f));
        float[] ejes = { -60f, 0f, 60f };

        // Calles (sin collider: el auto rueda sobre el suelo)
        foreach (float z in ejes) Cubo("Calle Este-Oeste z" + z, raiz, new Vector3(0, 0.02f, z), new Vector3(130f, 0.04f, 10f), asfalto, false);
        foreach (float x in ejes) Cubo("Calle Norte-Sur x" + x, raiz, new Vector3(x, 0.021f, 0), new Vector3(10f, 0.04f, 130f), asfalto, false);
        // Líneas discontinuas centrales
        foreach (float z in ejes)
            for (float x = -62f; x <= 62f; x += 6f)
                if (!CercaDeCruce(x)) Cubo("Linea", raiz, new Vector3(x, 0.045f, z), new Vector3(3f, 0.01f, 0.15f), amarillo, false);
        foreach (float x in ejes)
            for (float z = -62f; z <= 62f; z += 6f)
                if (!CercaDeCruce(z)) Cubo("Linea", raiz, new Vector3(x, 0.046f, z), new Vector3(0.15f, 0.01f, 3f), amarillo, false);

        // Manzanas con veredas y edificios
        var rnd = new System.Random(7);
        Color[] colores = { new Color(0.85f, 0.75f, 0.6f), new Color(0.7f, 0.78f, 0.85f), new Color(0.9f, 0.88f, 0.82f),
                            new Color(0.78f, 0.6f, 0.55f), new Color(0.65f, 0.72f, 0.65f), new Color(0.88f, 0.8f, 0.55f) };
        var vidrio = Mat("Ventanas", new Color(0.35f, 0.5f, 0.65f));
        foreach (float cx in new[] { -30f, 30f })
            foreach (float cz in new[] { -30f, 30f })
            {
                Cubo("Vereda", raiz, new Vector3(cx, 0.09f, cz), new Vector3(49f, 0.18f, 49f), vereda, true);
                bool colegio = cx > 0 && cz < 0;
                if (colegio) { Colegio(raiz, new Vector3(cx, 0, cz)); continue; }
                foreach (float dx in new[] { -11f, 11f })
                    foreach (float dz in new[] { -11f, 11f })
                    {
                        float h = 8f + (float)rnd.NextDouble() * 22f;
                        var c = colores[rnd.Next(colores.Length)];
                        var e = Cubo("Edificio", raiz, new Vector3(cx + dx, 0.18f + h / 2f, cz + dz), new Vector3(16f, h, 16f), Mat("Edif" + c, c), true);
                        for (float y = 3f; y < h - 1f; y += 3.2f)
                            Cubo("Ventanas", e.transform.parent, new Vector3(cx + dx, 0.18f + y, cz + dz), new Vector3(16.1f, 1.2f, 16.1f), vidrio, false);
                    }
                for (float t = -20f; t <= 20f; t += 13.3f)
                {
                    Arbol(raiz, new Vector3(cx + t, 0.18f, cz - 22.5f));
                    Arbol(raiz, new Vector3(cx + t, 0.18f, cz + 22.5f));
                }
            }

        // Semáforos en el cruce central (Norte-Sur contra Este-Oeste)
        var grupoNS = 0f; var grupoEO = 11.5f;
        CrearSemaforo(raiz, new Vector3(6.2f, 0, -7f), 180f, grupoNS, new Vector3(0, 1, -6f), new Vector3(10, 4, 1.5f), Vector3.forward);
        CrearSemaforo(raiz, new Vector3(-6.2f, 0, 7f), 0f, grupoNS, new Vector3(0, 1, 6f), new Vector3(10, 4, 1.5f), Vector3.back);
        CrearSemaforo(raiz, new Vector3(-7f, 0, -6.2f), 270f, grupoEO, new Vector3(-6f, 1, 0), new Vector3(1.5f, 4, 10), Vector3.right);
        CrearSemaforo(raiz, new Vector3(7f, 0, 6.2f), 90f, grupoEO, new Vector3(6f, 1, 0), new Vector3(1.5f, 4, 10), Vector3.left);
        foreach (var p in new[] { new Vector3(0, 0.047f, -5.6f), new Vector3(0, 0.047f, 5.6f) })
            Cubo("Linea de pare", raiz, p, new Vector3(10f, 0.01f, 0.4f), blanco, false);
        foreach (var p in new[] { new Vector3(-5.6f, 0.047f, 0), new Vector3(5.6f, 0.047f, 0) })
            Cubo("Linea de pare", raiz, p, new Vector3(0.4f, 0.01f, 10f), blanco, false);

        // Zona escolar (30 km/h) en la calle sur entre x=0 y x=60
        var zona = new GameObject("Zona escolar 30");
        zona.transform.SetParent(raiz); zona.transform.position = new Vector3(32f, 1.5f, -60f);
        var bz = zona.AddComponent<BoxCollider>(); bz.isTrigger = true; bz.size = new Vector3(52f, 3f, 10f);
        var zv = zona.AddComponent<ZonaVelocidad>(); zv.limiteKmh = 30; zv.nombre = "la zona escolar";
        Senal(raiz, new Vector3(6.5f, 0, -54.2f), 90f, "ZONA\nESCOLAR\n30", new Color(1f, 0.85f, 0.1f));
        Senal(raiz, new Vector3(57.5f, 0, -65.8f), 270f, "ZONA\nESCOLAR\n30", new Color(1f, 0.85f, 0.1f));
        Senal(raiz, new Vector3(-54.2f, 0, -45f), 0f, "MÁX\n50", Color.white);
        Senal(raiz, new Vector3(-6f, 0, 50f), 180f, "MÁX\n50", Color.white);

        // Paso peatonal con peatón en la calle este (x = 60)
        for (float x = 55.6f; x < 65f; x += 1.2f)
            Cubo("Cebra", raiz, new Vector3(x, 0.047f, 20f), new Vector3(0.6f, 0.01f, 3.5f), blanco, false);
        var peaton = CrearPeaton(raiz, new Vector3(53.8f, 0.18f, 20f), new Vector3(66.5f, 0f, 20f));
        var paso = new GameObject("Paso peatonal");
        paso.transform.SetParent(raiz); paso.transform.position = new Vector3(60f, 1.5f, 20f);
        var bp = paso.AddComponent<BoxCollider>(); bp.isTrigger = true; bp.size = new Vector3(10f, 3f, 3f);
        paso.AddComponent<PasoPeatonal>().peaton = peaton;
        Senal(raiz, new Vector3(66f, 0, 12f), 0f, "PASO\nPEATONAL", new Color(0.2f, 0.5f, 1f));

        // Ruta del examen: 5 arcos en orden
        var ruta = new (Vector3 pos, float rotY)[]
        {
            (new Vector3(-60f, 0, 30f), 0f), (new Vector3(-30f, 0, 60f), 90f), (new Vector3(0f, 0, -30f), 180f),
            (new Vector3(30f, 0, -60f), 90f), (new Vector3(60f, 0, 42f), 0f)
        };
        rutaEscuelaMundo.Clear(); foreach (var r in ruta) rutaEscuelaMundo.Add(r.pos);
        g.rutaEscuela = new PuntoControl[ruta.Length];
        g.marcadoresRuta = new GameObject[ruta.Length];
        var verde = MatLuz("ArcoVerde", new Color(0.1f, 1f, 0.45f), 1.6f);
        for (int i = 0; i < ruta.Length; i++)
        {
            var cp = new GameObject("Punto de ruta " + (i + 1));
            cp.transform.SetParent(raiz);
            cp.transform.SetPositionAndRotation(ruta[i].pos, Quaternion.Euler(0, ruta[i].rotY, 0));
            var bc = cp.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.center = new Vector3(0, 2, 0); bc.size = new Vector3(10f, 4f, 2f);
            var pc = cp.AddComponent<PuntoControl>(); pc.tipo = PuntoControl.Tipo.RutaEscuela; pc.indice = i;
            var arco = new GameObject("Arco"); arco.transform.SetParent(cp.transform, false);
            CuboLocal("Poste", arco.transform, new Vector3(-5.3f, 3f, 0), new Vector3(0.35f, 6f, 0.35f), verde);
            CuboLocal("Poste", arco.transform, new Vector3(5.3f, 3f, 0), new Vector3(0.35f, 6f, 0.35f), verde);
            CuboLocal("Viga", arco.transform, new Vector3(0, 6f, 0), new Vector3(11f, 0.35f, 0.35f), verde);
            var num = Texto("Numero", arco.transform, new Vector3(0, 7.4f, 0), (i + 1) + "/" + ruta.Length, 1.1f, new Color(0.2f, 1f, 0.5f), TextAnchor.MiddleCenter);
            num.transform.localRotation = Quaternion.identity;
            g.rutaEscuela[i] = pc; g.marcadoresRuta[i] = arco;
        }

        var salida = new GameObject("Salida Escuela").transform;
        salida.SetParent(raiz); salida.SetPositionAndRotation(new Vector3(-57.5f, 0.6f, -48f), Quaternion.identity);
        g.salidaEscuela = salida;
    }

    static bool CercaDeCruce(float v) => Mathf.Abs(v) < 7f || Mathf.Abs(Mathf.Abs(v) - 60f) < 7f;

    static void Colegio(Transform raiz, Vector3 c)
    {
        var muro = Mat("Colegio", new Color(0.95f, 0.85f, 0.55f));
        var techo = Mat("TechoColegio", new Color(0.65f, 0.25f, 0.2f));
        Cubo("Colegio", raiz, c + new Vector3(4f, 4.2f, 6f), new Vector3(34f, 8f, 18f), muro, true);
        Cubo("Techo colegio", raiz, c + new Vector3(4f, 8.4f, 6f), new Vector3(35f, 0.5f, 19f), techo, false);
        Cubo("Patio", raiz, c + new Vector3(0f, 0.2f, -12f), new Vector3(40f, 0.05f, 14f), Mat("Patio", new Color(0.45f, 0.6f, 0.4f)), false);
        var t = Texto("Letrero colegio", raiz, c + new Vector3(4f, 6.5f, -3.1f), "I.E. DRIVELAB", 1.2f, new Color(0.3f, 0.15f, 0.1f), TextAnchor.MiddleCenter);
        t.transform.rotation = Quaternion.identity;
        for (int i = 0; i < 4; i++) Arbol(raiz, c + new Vector3(-16f + i * 10f, 0.18f, -21f));
    }

    static void CrearSemaforo(Transform raiz, Vector3 pos, float rotY, float desfase, Vector3 centroLinea, Vector3 tamLinea, Vector3 dirEntrada)
    {
        var poste = Mat("PosteGris", new Color(0.25f, 0.27f, 0.3f));
        var go = new GameObject("Semaforo");
        go.transform.SetParent(raiz); go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
        CuboLocal("Poste", go.transform, new Vector3(0, 2.2f, 0), new Vector3(0.18f, 4.4f, 0.18f), poste).AddComponent<BoxCollider>();
        CuboLocal("Caja", go.transform, new Vector3(0, 4.6f, 0), new Vector3(0.5f, 1.4f, 0.4f), Mat("CajaSemaforo", new Color(0.08f, 0.08f, 0.08f)));
        var s = go.AddComponent<Semaforo>();
        s.desfase = desfase;
        s.luzRoja = Luz(go.transform, new Vector3(0, 5.05f, 0.21f), "Roja");
        s.luzAmbar = Luz(go.transform, new Vector3(0, 4.6f, 0.21f), "Ambar");
        s.luzVerde = Luz(go.transform, new Vector3(0, 4.15f, 0.21f), "Verde");
        var linea = new GameObject("Linea de pare (trigger)");
        linea.transform.SetParent(raiz); linea.transform.position = centroLinea;
        var b = linea.AddComponent<BoxCollider>(); b.isTrigger = true; b.size = tamLinea;
        var lp = linea.AddComponent<LineaPare>(); lp.semaforo = s; lp.direccionEntrada = dirEntrada;
    }

    static Renderer Luz(Transform padre, Vector3 pos, string nombre)
    {
        var l = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        l.name = "Luz " + nombre; Object.DestroyImmediate(l.GetComponent<Collider>());
        l.transform.SetParent(padre, false); l.transform.localPosition = pos; l.transform.localScale = Vector3.one * 0.32f;
        var m = MatLuz("LuzSemaforo" + nombre, new Color(0.1f, 0.1f, 0.1f), 1f);
        var r = l.GetComponent<Renderer>(); r.sharedMaterial = m;
        return r;
    }

    static void Senal(Transform raiz, Vector3 pos, float rotY, string texto, Color fondo)
    {
        var go = new GameObject("Senal " + texto.Replace("\n", " "));
        go.transform.SetParent(raiz); go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
        CuboLocal("Poste", go.transform, new Vector3(0, 1.3f, 0), new Vector3(0.1f, 2.6f, 0.1f), Mat("PosteGris", new Color(0.25f, 0.27f, 0.3f)));
        CuboLocal("Placa", go.transform, new Vector3(0, 2.9f, 0), new Vector3(1.2f, 1.2f, 0.06f), Mat("Placa" + fondo, fondo));
        var t = Texto("Texto", go.transform, new Vector3(0, 2.9f, -0.04f), texto, 0.22f, new Color(0.08f, 0.08f, 0.08f), TextAnchor.MiddleCenter);
        t.transform.localRotation = Quaternion.identity;
    }

    static Peaton CrearPeaton(Transform raiz, Vector3 a, Vector3 b)
    {
        var go = new GameObject("Peaton");
        go.transform.SetParent(raiz); go.transform.position = a;
        var ropa = Mat("RopaPeaton", new Color(0.85f, 0.2f, 0.25f));
        var piel = Mat("Piel", new Color(0.85f, 0.65f, 0.5f));
        var pant = Mat("Pantalon", new Color(0.15f, 0.2f, 0.4f));
        var cuerpo = CuboLocal("Torso", go.transform, new Vector3(0, 1.25f, 0), new Vector3(0.45f, 0.6f, 0.25f), ropa);
        var cabeza = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(cabeza.GetComponent<Collider>());
        cabeza.transform.SetParent(go.transform, false); cabeza.transform.localPosition = new Vector3(0, 1.72f, 0); cabeza.transform.localScale = Vector3.one * 0.3f;
        cabeza.GetComponent<Renderer>().sharedMaterial = piel;
        foreach (var (n, x) in new[] { ("PiernaI", -0.11f), ("PiernaD", 0.11f) })
        {
            var pivote = new GameObject(n).transform; pivote.SetParent(go.transform, false); pivote.localPosition = new Vector3(x, 0.95f, 0);
            CuboLocal("Pierna", pivote, new Vector3(0, -0.47f, 0), new Vector3(0.17f, 0.95f, 0.18f), pant);
        }
        var col = go.AddComponent<CapsuleCollider>(); col.center = new Vector3(0, 0.95f, 0); col.height = 1.9f; col.radius = 0.3f;
        var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true;
        var p = go.AddComponent<Peaton>(); p.puntoA = a; p.puntoB = new Vector3(b.x, a.y, b.z);
        return p;
    }

    static void Arbol(Transform raiz, Vector3 pos)
    {
        var tronco = Cubo("Tronco", raiz, pos + new Vector3(0, 1.3f, 0), new Vector3(0.35f, 2.6f, 0.35f), Mat("Tronco", new Color(0.4f, 0.27f, 0.15f)), true);
        var copa = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        copa.name = "Copa"; Object.DestroyImmediate(copa.GetComponent<Collider>());
        copa.transform.SetParent(raiz); copa.transform.position = pos + new Vector3(0, 3.6f, 0); copa.transform.localScale = new Vector3(3f, 2.8f, 3f);
        var r = copa.GetComponent<Renderer>(); r.sharedMaterial = Mat("Copa", new Color(0.22f, 0.5f, 0.2f)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ Pista
    static void Pista(Transform raiz, GestorSesion g)
    {
        raiz.position = OrigenPista;
        Vector2[] control =
        {
            new Vector2(0, 0), new Vector2(90, 0), new Vector2(130, 15), new Vector2(145, 55), new Vector2(125, 90),
            new Vector2(85, 95), new Vector2(60, 70), new Vector2(25, 70), new Vector2(0, 100), new Vector2(-45, 100),
            new Vector2(-75, 70), new Vector2(-70, 25), new Vector2(-40, 0)
        };
        var puntos = Remuestrear(CatmullRom(control, 20), 2f);
        puntosPistaMundo.Clear(); foreach (var pp in puntos) puntosPistaMundo.Add(Mundo(pp));
        int n = puntos.Count;
        float ancho = 12f;

        var asfalto = Mat("AsfaltoPista", new Color(0.17f, 0.17f, 0.19f));
        Tira("Asfalto pista", raiz, puntos, -ancho / 2, ancho / 2, 0.03f, asfalto);
        Tira("Borde izquierdo", raiz, puntos, -ancho / 2, -ancho / 2 + 0.35f, 0.035f, Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f)));
        Tira("Borde derecho", raiz, puntos, ancho / 2 - 0.35f, ancho / 2, 0.035f, Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f)));
        Pianos(raiz, puntos, ancho);
        Muro("Muro interior", raiz, puntos, -ancho / 2 - 2.5f, Mat("MuroRojo", new Color(0.75f, 0.12f, 0.12f)));
        Muro("Muro exterior", raiz, puntos, ancho / 2 + 2.5f, Mat("MuroAzul", new Color(0.15f, 0.3f, 0.7f)));

        // Meta y sectores
        for (int s = 0; s < 3; s++)
        {
            int i = s * n / 3;
            Vector3 p = Mundo(puntos[i]);
            Vector3 f = Tangente(puntos, i);
            var go = new GameObject(s == 0 ? "Meta" : "Sector " + (s + 1));
            go.transform.SetParent(raiz); go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f));
            var b = go.AddComponent<BoxCollider>(); b.isTrigger = true; b.center = new Vector3(0, 2, 0); b.size = new Vector3(ancho + 4f, 4f, 1.5f);
            var pc = go.AddComponent<PuntoControl>(); pc.tipo = PuntoControl.Tipo.SectorPista; pc.indice = s;
            if (s == 0) Meta(go.transform, ancho);
            else CuboLocal("Marca sector", go.transform, new Vector3(0, 0.04f, 0), new Vector3(ancho, 0.01f, 0.3f), Mat("Amarillo", new Color(1f, 0.85f, 0.1f)));
        }
        g.sectoresPista = 3;

        // Tribunas y árboles alrededor
        int meta = 0;
        Vector3 pm = Mundo(puntos[meta]), fm = Tangente(puntos, meta), dm = Vector3.Cross(Vector3.up, fm);
        Tribuna(raiz, pm - dm * 17f + fm * 10f, Quaternion.LookRotation(dm));
        Tribuna(raiz, pm - dm * 17f + fm * 40f, Quaternion.LookRotation(dm));
        var pits = Cubo("Boxes", raiz, pm + dm * 18f + fm * 25f, new Vector3(6f, 5f, 50f), Mat("Boxes", new Color(0.85f, 0.85f, 0.88f)), true);
        pits.transform.rotation = Quaternion.LookRotation(fm);
        var cartel = Texto("Cartel DriveLab", raiz, Vector3.zero, "DRIVELAB RACEWAY", 1.6f, new Color(0.9f, 0.1f, 0.1f), TextAnchor.MiddleCenter);
        cartel.transform.SetPositionAndRotation(pm + dm * 14.9f + fm * 25f + Vector3.up * 6.5f, Quaternion.LookRotation(dm));
        var rnd = new System.Random(3);
        for (int i = 0; i < n; i += 9)
        {
            Vector3 d = Vector3.Cross(Vector3.up, Tangente(puntos, i));
            Vector3 lado = (rnd.Next(2) == 0 ? 1 : -1) * d * (ancho / 2 + 9f + (float)rnd.NextDouble() * 8f);
            Vector3 pos = Mundo(puntos[i]) + lado;
            if (MinDist(puntos, pos) > ancho / 2 + 6f) Arbol(raiz, pos);
        }

        int idxSalida = n - 6;
        var salida = new GameObject("Salida Pista").transform;
        salida.SetParent(raiz);
        salida.SetPositionAndRotation(Mundo(puntos[idxSalida]) + Vector3.up * 0.6f, Quaternion.LookRotation(Tangente(puntos, idxSalida)));
        g.salidaPista = salida;
    }

    static Vector3 Mundo(Vector2 p) => OrigenPista + new Vector3(p.x, 0, p.y);
    static Vector3 Tangente(List<Vector2> pts, int i)
    {
        int n = pts.Count; Vector2 d = pts[(i + 1) % n] - pts[(i - 1 + n) % n];
        return new Vector3(d.x, 0, d.y).normalized;
    }
    static float MinDist(List<Vector2> pts, Vector3 w)
    {
        float m = float.MaxValue; foreach (var p in pts) m = Mathf.Min(m, Vector2.Distance(p, new Vector2(w.x - OrigenPista.x, w.z - OrigenPista.z)));
        return m;
    }

    static List<Vector2> CatmullRom(Vector2[] c, int pasos)
    {
        var r = new List<Vector2>(); int n = c.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = c[(i - 1 + n) % n], p1 = c[i], p2 = c[(i + 1) % n], p3 = c[(i + 2) % n];
            for (int k = 0; k < pasos; k++)
            {
                float t = k / (float)pasos, t2 = t * t, t3 = t2 * t;
                r.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
            }
        }
        return r;
    }

    static List<Vector2> Remuestrear(List<Vector2> pts, float paso)
    {
        var r = new List<Vector2> { pts[0] }; float acum = 0; int n = pts.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = pts[i], b = pts[(i + 1) % n]; float d = Vector2.Distance(a, b);
            while (acum + d >= paso)
            {
                float t = (paso - acum) / d; a = Vector2.Lerp(a, b, t); d = Vector2.Distance(a, b); acum = 0; r.Add(a);
            }
            acum += d;
        }
        if (Vector2.Distance(r[r.Count - 1], r[0]) < paso * 0.5f) r.RemoveAt(r.Count - 1);
        return r;
    }

    // Franja plana a lo largo de la pista entre los desplazamientos laterales a y b
    static void Tira(string nombre, Transform raiz, List<Vector2> pts, float a, float b, float y, Material m)
    {
        int n = pts.Count; var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[n * 6];
        for (int i = 0; i <= n; i++)
        {
            int k = i % n; Vector3 c = new Vector3(pts[k].x, y, pts[k].y); Vector3 d = Vector3.Cross(Vector3.up, Tangente(pts, k));
            v[i * 2] = c + d * a; v[i * 2 + 1] = c + d * b; uv[i * 2] = new Vector2(0, i); uv[i * 2 + 1] = new Vector2(1, i);
        }
        for (int i = 0; i < n; i++)
        {
            int o = i * 2; int t = i * 6;
            tri[t] = o; tri[t + 1] = o + 2; tri[t + 2] = o + 1; tri[t + 3] = o + 1; tri[t + 4] = o + 2; tri[t + 5] = o + 3;
        }
        CrearMalla(nombre, raiz, v, uv, tri, m, false);
    }

    // Muro hecho de bloques que siguen la pista (normales y colisiones correctas)
    static void Muro(string nombre, Transform raiz, List<Vector2> pts, float desplaz, Material m)
    {
        var go = new GameObject(nombre); go.transform.SetParent(raiz, false);
        int n = pts.Count;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = Mundo(pts[i]) + Vector3.Cross(Vector3.up, Tangente(pts, i)) * desplaz;
            Vector3 b = Mundo(pts[(i + 1) % n]) + Vector3.Cross(Vector3.up, Tangente(pts, (i + 1) % n)) * desplaz;
            Vector3 d = b - a; if (d.sqrMagnitude < 0.01f) continue;
            var c = Cubo("Bloque", go.transform, (a + b) / 2f + Vector3.up * 0.55f, new Vector3(0.6f, 1.1f, d.magnitude + 0.35f), (i / 3) % 2 == 0 ? m : Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f)), true);
            c.transform.rotation = Quaternion.LookRotation(d);
        }
    }

    static void Pianos(Transform raiz, List<Vector2> pts, float ancho)
    {
        // Pianos rojo/blanco en las curvas cerradas (donde cambia mucho la dirección)
        var rojo = Mat("PianoRojo", new Color(0.85f, 0.1f, 0.1f)); var blanco = Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f));
        int n = pts.Count;
        for (int i = 0; i < n; i++)
        {
            float giro = Vector3.SignedAngle(Tangente(pts, i), Tangente(pts, (i + 3) % n), Vector3.up);
            if (Mathf.Abs(giro) < 10f) continue;
            float lado = giro > 0 ? 1f : -1f;   // piano en el interior de la curva
            Vector3 d = Vector3.Cross(Vector3.up, Tangente(pts, i));
            Vector3 p = Mundo(pts[i]) + d * lado * (ancho / 2 + 0.6f) + Vector3.up * 0.04f;
            var c = Cubo("Piano", raiz, p, new Vector3(1.2f, 0.06f, 2f), i % 2 == 0 ? rojo : blanco, false);
            c.transform.rotation = Quaternion.LookRotation(Tangente(pts, i));
        }
    }

    static void CrearMalla(string nombre, Transform raiz, Vector3[] v, Vector2[] uv, int[] tri, Material m, bool collider)
    {
        var mesh = new Mesh { name = nombre }; mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = v; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        System.IO.Directory.CreateDirectory("Assets/Mallas");
        string ruta = "Assets/Mallas/" + nombre + ".asset";
        AssetDatabase.DeleteAsset(ruta); AssetDatabase.CreateAsset(mesh, ruta);
        var go = new GameObject(nombre); go.transform.SetParent(raiz, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static void Meta(Transform meta, float ancho)
    {
        var negro = Mat("Negro", new Color(0.05f, 0.05f, 0.05f)); var blanco = Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f));
        for (int x = 0; x < 12; x++)
            for (int z = 0; z < 2; z++)
                CuboLocal("Cuadro", meta, new Vector3(-ancho / 2 + 0.5f + x, 0.04f, z - 0.5f), new Vector3(1f, 0.01f, 1f), (x + z) % 2 == 0 ? negro : blanco);
        var gris = Mat("PosteGris", new Color(0.25f, 0.27f, 0.3f));
        CuboLocal("Portico", meta, new Vector3(-ancho / 2 - 2f, 3.5f, 0), new Vector3(0.5f, 7f, 0.5f), gris).AddComponent<BoxCollider>();
        CuboLocal("Portico", meta, new Vector3(ancho / 2 + 2f, 3.5f, 0), new Vector3(0.5f, 7f, 0.5f), gris).AddComponent<BoxCollider>();
        CuboLocal("Viga", meta, new Vector3(0, 7f, 0), new Vector3(ancho + 4.5f, 1.4f, 0.5f), Mat("VigaMeta", new Color(0.1f, 0.1f, 0.15f)));
        var t = Texto("START / FINISH", meta, new Vector3(0, 7f, -0.3f), "START / FINISH", 0.9f, Color.white, TextAnchor.MiddleCenter);
        t.transform.localRotation = Quaternion.identity;
    }

    static void Tribuna(Transform raiz, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject("Tribuna"); go.transform.SetParent(raiz); go.transform.SetPositionAndRotation(pos, rot);
        var gris = Mat("Tribuna", new Color(0.6f, 0.62f, 0.66f));
        for (int i = 0; i < 5; i++)
            CuboLocal("Grada", go.transform, new Vector3(0, 0.5f + i * 0.8f, -i * 1.2f), new Vector3(24f, 1f + i * 1.6f, 1.2f), gris).AddComponent<BoxCollider>();
        CuboLocal("Techo", go.transform, new Vector3(0, 6.5f, -2.5f), new Vector3(25f, 0.3f, 7f), Mat("TechoTribuna", new Color(0.9f, 0.15f, 0.15f)));
        Color[] publico = { Color.red, Color.yellow, Color.blue, Color.white, new Color(0.2f, 0.8f, 0.3f) };
        var rnd = new System.Random(11);
        for (int i = 0; i < 40; i++)
        {
            int fila = rnd.Next(5); float x = -11f + (float)rnd.NextDouble() * 22f;
            var c = publico[rnd.Next(publico.Length)];
            CuboLocal("Persona", go.transform, new Vector3(x, 1.4f + fila * 1.6f, -fila * 1.2f), new Vector3(0.4f, 0.8f, 0.3f), Mat("Publico" + c, c));
        }
    }

    // ------------------------------------------------------------------ Menú
    static void Menu(GestorSesion g)
    {
        // El menú se muestra con el auto detenido en la grilla de partida del circuito de Las Vegas (de noche)
        var pm = new GameObject("Posicion Menu").transform;
        pm.SetPositionAndRotation(g.salidaPista.position, g.salidaPista.rotation);
        g.posicionMenu = pm;
    }

    // Cielo de día (Escuela) y de noche (menú y circuito) + componente que los alterna
    static void Cielos(GestorSesion g)
    {
        System.IO.Directory.CreateDirectory("Assets/Materiales");
        Material Cielo(string nombre)
        {
            string ruta = "Assets/Materiales/" + nombre + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, ruta); }
            return m;
        }
        var dia = Cielo("CieloDia");
        dia.SetFloat("_SunSize", 0.04f); dia.SetFloat("_AtmosphereThickness", 1f); dia.SetFloat("_Exposure", 1.3f);
        dia.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f)); dia.SetColor("_GroundColor", new Color(0.37f, 0.35f, 0.34f));
        var noche = Cielo("CieloNoche");
        noche.SetFloat("_SunSize", 0f); noche.SetFloat("_AtmosphereThickness", 0.45f); noche.SetFloat("_Exposure", 0.32f);
        noche.SetColor("_SkyTint", new Color(0.32f, 0.16f, 0.5f)); noche.SetColor("_GroundColor", new Color(0.05f, 0.04f, 0.09f));
        EditorUtility.SetDirty(dia); EditorUtility.SetDirty(noche);
        var il = g.gameObject.AddComponent<Iluminacion>();
        foreach (var l in Object.FindObjectsOfType<Light>()) if (l.type == LightType.Directional) il.sol = l;
        il.faros = g.farosAuto; il.cieloDia = dia; il.cieloNoche = noche;
        g.iluminacion = il;
        RenderSettings.skybox = noche;
    }

    static void ConfigurarTexturas()
    {
        foreach (var carpeta in new[] { "Assets/Menu", "Assets/Texturas", "Assets/Publicidad" })
        {
            if (!AssetDatabase.IsValidFolder(carpeta)) continue;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { carpeta }))
            {
                string ruta = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(ruta) as TextureImporter; if (ti == null) continue;
                bool menu = carpeta == "Assets/Menu";
                bool alfa = menu || ruta.Contains("reja") || ruta.Contains("welcome");
                bool cambio = ti.alphaIsTransparency != alfa || ti.maxTextureSize != (menu ? 2048 : 1024) ||
                              ti.wrapMode != (menu ? TextureWrapMode.Clamp : TextureWrapMode.Repeat);
                if (!cambio) continue;
                ti.alphaIsTransparency = alfa; ti.maxTextureSize = menu ? 2048 : 1024;
                ti.wrapMode = menu ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.textureCompression = menu ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
        }
    }

    // ------------------------------------------------------------------ Auto + cabina VR + HUD
    const string RutaSVJ = "Assets/Modelos/AventadorSVJ/AventadorSVJ_VR.glb";
    const string RutaFBX = "Assets/Modelos/AventadorFBX/Lamborghini_Aventador.fbx";

    static void Auto(GestorSesion g)
    {
        var auto = new GameObject("Auto");
        auto.transform.SetPositionAndRotation(g.posicionMenu.position, g.posicionMenu.rotation);
        var rb = auto.AddComponent<Rigidbody>(); rb.mass = 1575f; rb.drag = 0.04f; rb.angularDrag = 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        var ac = auto.AddComponent<AutoController>();
        ac.torqueMaximo = 1500f; ac.frenoMaximo = 4500f;

        // Posiciones por defecto (auto genérico); si hay modelo 3D se reemplazan por las medidas reales
        Vector3[] centros = { new Vector3(-0.82f, 0.38f, 1.35f), new Vector3(0.82f, 0.38f, 1.35f), new Vector3(-0.82f, 0.38f, -1.3f), new Vector3(0.82f, 0.38f, -1.3f) };
        float radio = 0.36f;
        Transform[] visuales = new Transform[4];
        Vector3 ojo = new Vector3(-0.38f, 1.4f, -0.3f);
        Bounds cuerpo = new Bounds(new Vector3(0, 0.62f, 0), new Vector3(1.8f, 0.55f, 4.1f));

        bool conModelo = ConstruirAventador(auto.transform, ac, centros, visuales, ref radio, ref ojo, ref cuerpo);
        if (!conModelo)
        {
            var carroceria = new GameObject("Carroceria"); carroceria.transform.SetParent(auto.transform, false);
            ConstruirCarroceria(carroceria.transform, Mat("PinturaAuto", new Color(0.85f, 0.08f, 0.08f)), true);
            for (int i = 0; i < 4; i++)
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                vis.name = "Rueda " + i; Object.DestroyImmediate(vis.GetComponent<Collider>());
                vis.transform.SetParent(auto.transform, false); vis.transform.localScale = new Vector3(0.72f, 0.13f, 0.72f);
                vis.GetComponent<Renderer>().sharedMaterial = Mat("Llanta", new Color(0.07f, 0.07f, 0.07f));
                visuales[i] = vis.transform;
            }
        }
        var bc = auto.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, Mathf.Max(cuerpo.center.y, 0.55f), cuerpo.center.z);
        bc.size = new Vector3(cuerpo.size.x * 0.88f, 0.6f, cuerpo.size.z * 0.95f);
        rb.centerOfMass = new Vector3(0f, 0.3f, -0.15f);

        string[] nombres = { "Rueda DI", "Rueda DD", "Rueda TI", "Rueda TD" };
        for (int i = 0; i < 4; i++)
        {
            var wgo = new GameObject(nombres[i] + " (collider)"); wgo.transform.SetParent(auto.transform, false);
            wgo.transform.localPosition = centros[i] + Vector3.up * 0.08f;
            var wc = wgo.AddComponent<WheelCollider>();
            wc.radius = radio; wc.mass = 30f; wc.suspensionDistance = 0.16f; wc.forceAppPointDistance = 0.1f;
            var susp = wc.suspensionSpring; susp.spring = 52000f; susp.damper = 5500f; susp.targetPosition = 0.5f; wc.suspensionSpring = susp;
            var fw = wc.forwardFriction; fw.stiffness = 1.7f; wc.forwardFriction = fw;
            var sw = wc.sidewaysFriction; sw.stiffness = 2.1f; wc.sidewaysFriction = sw;
            ac.ruedas[i] = wc; ac.ruedasVisuales[i] = visuales[i];
        }
        ac.ruedasCilindro = !conModelo;

        if (!conModelo)
        {
            var volante = new GameObject("Volante").transform; volante.SetParent(auto.transform, false);
            volante.localPosition = new Vector3(-0.38f, 0.9f, 0.25f);
            var aro = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(aro.GetComponent<Collider>());
            aro.transform.SetParent(volante, false); aro.transform.localScale = new Vector3(0.32f, 0.015f, 0.32f);
            aro.GetComponent<Renderer>().sharedMaterial = Mat("Negro", new Color(0.05f, 0.05f, 0.05f));
            CuboLocal("Rayo", volante, new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.02f, 0.04f), Mat("Aro", new Color(0.75f, 0.75f, 0.78f)));
            ac.volanteVisual = volante;
        }

        // Cámara VR a la altura de los ojos del piloto (detrás del volante, como en la cabina real)
        var asiento = new GameObject("Ojos del piloto").transform; asiento.SetParent(auto.transform, false);
        asiento.localPosition = ojo;
        asiento.gameObject.AddComponent<CabezaPiloto>();
        // Vista amplia en el monitor (Game view): cámara normal con campo de visión de 85°, gira con la cabeza
        var monitor = new GameObject("Camara monitor (vista amplia)"); monitor.transform.SetParent(asiento, false);
        var camMon = monitor.AddComponent<Camera>(); camMon.fieldOfView = 85f; camMon.nearClipPlane = 0.03f; camMon.farClipPlane = 450f;
        camMon.stereoTargetEye = StereoTargetEyeMask.None; camMon.depth = 50;
        monitor.AddComponent<VistaMonitor>();
        var prefab = BuscarPrefab("OVRCameraRig");
        if (prefab != null)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.transform.SetParent(asiento, false);
            rig.AddComponent<ConfigVR>();
            foreach (var cam in rig.GetComponentsInChildren<Camera>()) { cam.nearClipPlane = 0.03f; cam.farClipPlane = 450f; }
        }
        else
        {
            var cam = new GameObject("Camara (sin OVR)"); cam.transform.SetParent(asiento, false);
            var c = cam.AddComponent<Camera>(); c.nearClipPlane = 0.03f; c.fieldOfView = 70f; cam.tag = "MainCamera"; cam.AddComponent<AudioListener>();
        }

        // Faros y luz de cabina (se encienden de noche)
        g.farosAuto = CrearFaros(auto.transform, cuerpo, ojo);

        // Sonido del motor
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/motor_v12.wav");
        if (clip != null)
        {
            var src = auto.AddComponent<AudioSource>(); src.clip = clip; src.loop = true; src.playOnAwake = true; src.volume = 0.35f;
            auto.AddComponent<MotorSonido>().auto = ac;
        }

        // Retrovisor interior (cámara trasera a baja resolución)
        CrearRetrovisor(auto.transform, ojo);

        // HUD
        var hud = CrearHud(auto.transform, ojo);
        hud.auto = ac;

        // Gestores
        var tele = g.gameObject.AddComponent<TelemetriaCliente>(); tele.auto = ac;
        var radioIA = g.gameObject.AddComponent<RadioIA>(); radioIA.cliente = tele; radioIA.hud = hud;
        var fant = g.gameObject.AddComponent<Fantasma>(); fant.auto = auto.transform;
        var fantasmaGO = ModeloFBX("Auto fantasma", MatTransparente("Fantasma", new Color(0.3f, 0.8f, 1f, 0.32f)));
        if (fantasmaGO == null)
        {
            fantasmaGO = new GameObject("Auto fantasma");
            ConstruirCarroceria(fantasmaGO.transform, MatTransparente("Fantasma", new Color(0.3f, 0.8f, 1f, 0.35f)), false);
        }
        fant.modeloFantasma = fantasmaGO;
        hud.telemetria = tele;
        g.auto = ac; g.hud = hud; g.radio = radioIA; g.telemetria = tele; g.fantasma = fant;

        // Autos estacionados en la zona del menú y en el paddock (modelo FBX con su textura)
        var pintura = MatTexturaFBX();
        if (pintura != null)
        {
            var o = CircuitoVegas.Origen;
            var exhibicion = new (Vector3 p, float r)[] { (o + new Vector3(18f, 0f, -27f), 90f), (o + new Vector3(118f, 0f, -27f), -90f) };
            foreach (var (p, r) in exhibicion)
            {
                var a = ModeloFBX("Aventador exhibicion", pintura);
                if (a != null) a.transform.SetPositionAndRotation(p, Quaternion.Euler(0, r, 0));
            }
        }
    }

    // Importa el Aventador SVJ (GLB) con su interior y ajusta ruedas, volante y ojos del piloto a sus medidas reales
    static bool ConstruirAventador(Transform auto, AutoController ac, Vector3[] centros, Transform[] visuales,
                                   ref float radio, ref Vector3 ojo, ref Bounds cuerpo)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(RutaSVJ);
        if (asset == null) { Debug.LogWarning("DriveLab: no se encontró " + RutaSVJ + " (¿falta el paquete glTFast?). Se usa el auto simple."); return false; }
        var m = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        m.name = "Aventador SVJ Roadster";
        m.transform.SetParent(auto, false);
        m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity;
        foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        var volanteT = BuscarHijo(m.transform, "STEER_HR_835");
        // Si el volante quedó detrás del centro, el modelo mira hacia -Z: se gira 180°
        Bounds total = BoundsLocal(auto, m.GetComponentsInChildren<Renderer>());
        if (volanteT != null && BoundsLocal(auto, volanteT.GetComponentsInChildren<Renderer>()).center.z < total.center.z)
        {
            m.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            total = BoundsLocal(auto, m.GetComponentsInChildren<Renderer>());
        }
        // Apoyar las llantas en el piso (y = 0 local)
        m.transform.localPosition = new Vector3(0, -total.min.y, 0);
        total = BoundsLocal(auto, m.GetComponentsInChildren<Renderer>());
        cuerpo = total;

        var renders = m.GetComponentsInChildren<Renderer>();
        foreach (var r in renders)
        {
            r.shadowCastingMode = r.bounds.size.magnitude > 1.5f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        // Parabrisas y vidrios: el material original (negro al 30 % con reflejos) tapaba la vista; se usa un vidrio casi transparente
        var vidrioClaro = MatVidrioCabina();
        foreach (var r in renders)
        {
            var ms = r.sharedMaterials; bool cambio = false;
            for (int i = 0; i < ms.Length; i++)
                if (ms[i] != null && ms[i].name.ToUpper().StartsWith("GLASS")) { ms[i] = vidrioClaro; cambio = true; }
            if (cambio) { r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }

        // Ruedas: se ubican por los neumáticos del modelo
        string[] llantas = { "a_tyre_lf", "a_tyre_rf", "tyre_lr", "tyre_rr" };
        var encontrados = new List<Bounds>();
        foreach (var n in llantas)
        {
            var t = BuscarHijo(m.transform, n, true);
            if (t != null) encontrados.Add(BoundsLocal(auto, t.GetComponentsInChildren<Renderer>()));
        }
        if (encontrados.Count == 4)
        {
            // Ordenar: delanteras (z mayor) primero, y dentro de cada eje izquierda (x menor) primero
            encontrados.Sort((a, b) => Mathf.Abs(a.center.z - b.center.z) > 0.5f ? b.center.z.CompareTo(a.center.z) : a.center.x.CompareTo(b.center.x));
            radio = 0f;
            for (int i = 0; i < 4; i++) { centros[i] = encontrados[i].center; radio += encontrados[i].extents.y / 4f; }
            for (int i = 0; i < 4; i++)
            {
                var piv = new GameObject("Rueda modelo " + i).transform; piv.SetParent(auto, false);
                piv.localPosition = centros[i];
                foreach (var r in renders)
                {
                    if (r == null || r.transform.IsChildOf(piv)) continue;
                    Bounds b = BoundsLocal(auto, new[] { r });
                    Vector3 d = b.center - centros[i];
                    if (Mathf.Abs(d.x) < 0.25f && Mathf.Abs(d.y) < radio * 0.8f && Mathf.Abs(d.z) < radio * 0.8f && b.size.y < radio * 2.3f && b.size.z < radio * 2.3f)
                        r.transform.SetParent(piv, true);
                }
                visuales[i] = piv;
            }
        }
        else Debug.LogWarning("DriveLab: no se encontraron las 4 llantas del modelo (" + encontrados.Count + ")");

        // Volante: pivote en su centro y eje perpendicular al aro (análisis de componentes principales)
        if (volanteT != null)
        {
            var rs = volanteT.GetComponentsInChildren<Renderer>();
            Bounds bv = BoundsLocal(auto, rs);
            Vector3 eje = EjeNormal(auto, volanteT);
            if (eje.z < 0) eje = -eje;
            var piv = new GameObject("Volante (pivote)").transform; piv.SetParent(auto, false);
            piv.localPosition = bv.center; piv.localRotation = Quaternion.LookRotation(eje, Vector3.up);
            volanteT.SetParent(piv, true);
            ac.volanteVisual = piv; ac.volanteBase = piv.localRotation; ac.volanteEje = Vector3.forward; ac.volanteGrados = -160f;
            // Ojos del piloto: 56 cm detrás del centro del volante y 40 cm más arriba (se ve la pista por encima del tablero)
            ojo = new Vector3(bv.center.x, bv.center.y + 0.40f, bv.center.z - 0.56f);
        }
        return true;
    }

    static Material MatVidrioCabina()
    {
        string ruta = "Assets/Materiales/VidrioCabina.mat";
        System.IO.Directory.CreateDirectory("Assets/Materiales");
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Legacy Shaders/Transparent/Diffuse")); AssetDatabase.CreateAsset(m, ruta); }
        m.shader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
        m.color = new Color(0.8f, 0.9f, 1f, 0.06f);
        EditorUtility.SetDirty(m); return m;
    }

    // Faros delanteros (de noche iluminan la pista) y una luz tenue en la cabina para ver el tablero
    static Light[] CrearFaros(Transform auto, Bounds cuerpo, Vector3 ojo)
    {
        var luces = new List<Light>();
        foreach (float x in new[] { -0.55f, 0.55f })
        {
            var f = new GameObject(x < 0 ? "Faro izquierdo" : "Faro derecho"); f.transform.SetParent(auto, false);
            f.transform.localPosition = new Vector3(x, Mathf.Max(0.55f, cuerpo.min.y + 0.6f), cuerpo.max.z - 0.15f);
            f.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
            var l = f.AddComponent<Light>(); l.type = LightType.Spot; l.range = 75f; l.spotAngle = 62f; l.intensity = 2.4f;
            l.color = new Color(1f, 0.96f, 0.88f); l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
            luces.Add(l);
        }
        var c = new GameObject("Luz de cabina"); c.transform.SetParent(auto, false);
        c.transform.localPosition = ojo + new Vector3(0f, 0.12f, 0.15f);
        var lc = c.AddComponent<Light>(); lc.type = LightType.Point; lc.range = 1.6f; lc.intensity = 0.7f; lc.color = new Color(1f, 0.9f, 0.8f);
        lc.shadows = LightShadows.None; lc.renderMode = LightRenderMode.ForcePixel;
        luces.Add(lc);
        return luces.ToArray();
    }

    static Vector3 EjeNormal(Transform auto, Transform raiz)
    {
        var pts = new List<Vector3>();
        foreach (var mf in raiz.GetComponentsInChildren<MeshFilter>())
        {
            var malla = mf.sharedMesh; if (malla == null) continue;
            var v = malla.vertices; int paso = Mathf.Max(1, v.Length / 1500);
            for (int i = 0; i < v.Length; i += paso) pts.Add(auto.InverseTransformPoint(mf.transform.TransformPoint(v[i])));
        }
        if (pts.Count < 10) return Vector3.forward;
        Vector3 media = Vector3.zero; foreach (var p in pts) media += p; media /= pts.Count;
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var p0 in pts) { var p = p0 - media; xx += p.x * p.x; xy += p.x * p.y; xz += p.x * p.z; yy += p.y * p.y; yz += p.y * p.z; zz += p.z * p.z; }
        float tr = xx + yy + zz;
        // Iteración de potencia sobre (tr·I − C): su mayor autovector es el menor de C (la normal del aro)
        Vector3 e = Vector3.forward;
        for (int k = 0; k < 60; k++)
        {
            e = new Vector3((tr - xx) * e.x - xy * e.y - xz * e.z, -xy * e.x + (tr - yy) * e.y - yz * e.z, -xz * e.x - yz * e.y + (tr - zz) * e.z).normalized;
        }
        return e;
    }

    static Bounds BoundsLocal(Transform referencia, Renderer[] rs)
    {
        bool inicio = true; Bounds b = new Bounds();
        foreach (var r in rs)
        {
            if (r == null) continue;
            var wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 l = referencia.InverseTransformPoint(c);
                if (inicio) { b = new Bounds(l, Vector3.zero); inicio = false; } else b.Encapsulate(l);
            }
        }
        return b;
    }

    static Transform BuscarHijo(Transform raiz, string nombre, bool prefijo = false)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
            if (prefijo ? t.name.StartsWith(nombre, System.StringComparison.OrdinalIgnoreCase) : t.name == nombre) return t;
        return null;
    }

    // Aventador en FBX (más liviano): auto fantasma y autos de exhibición
    static GameObject ModeloFBX(string nombre, Material mat)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(RutaFBX);
        if (asset == null) return null;
        var raiz = new GameObject(nombre);
        var m = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        m.transform.SetParent(raiz.transform, false);
        foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var r in m.GetComponentsInChildren<Renderer>())
            if (r.name.ToLower().Contains("collider")) Object.DestroyImmediate(r.gameObject);
        var rs = m.GetComponentsInChildren<Renderer>();
        foreach (var r in rs) { var mats = new Material[r.sharedMaterials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = mat; r.sharedMaterials = mats; }
        Bounds b = BoundsLocal(raiz.transform, rs);
        if (b.size.x > b.size.z) { m.transform.localRotation = Quaternion.Euler(0, 90f, 0) * m.transform.localRotation; b = BoundsLocal(raiz.transform, rs); }
        float escala = 4.78f / Mathf.Max(0.01f, b.size.z);
        m.transform.localScale *= escala;
        b = BoundsLocal(raiz.transform, rs);
        m.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        return raiz;
    }

    static Material MatTexturaFBX()
    {
        var dif = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Modelos/AventadorFBX/Lamborginhi Aventador_diffuse.jpeg");
        if (dif == null) return null;
        string ruta = "Assets/Materiales/AventadorFBX.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, ruta); }
        m.mainTexture = dif; m.SetFloat("_Glossiness", 0.7f); m.SetFloat("_Metallic", 0.3f);
        EditorUtility.SetDirty(m); return m;
    }

    static void CrearRetrovisor(Transform auto, Vector3 ojo)
    {
        var espejo = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(espejo.GetComponent<Collider>());
        espejo.name = "Retrovisor interior"; espejo.transform.SetParent(auto, false);
        // Si el modelo trae su espejo interior (material "Mirror" en el centro de la cabina), la imagen se pone encima
        Vector3 posEspejo = new Vector3(0f, ojo.y + 0.06f, ojo.z + 0.5f); Vector2 tamEspejo = new Vector2(0.27f, 0.085f);
        foreach (var r in auto.GetComponentsInChildren<Renderer>())
        {
            if (r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("Mirror")) continue;
            Bounds b = BoundsLocal(auto, new[] { r });
            if (Mathf.Abs(b.center.x) > 0.3f || b.center.y < ojo.y - 0.3f) continue;
            posEspejo = b.center; tamEspejo = new Vector2(b.size.x * 0.97f, Mathf.Max(0.05f, b.size.y * 0.95f));
        }
        espejo.transform.localPosition = posEspejo + (posEspejo - ojo).normalized * -0.012f;
        espejo.transform.localRotation = Quaternion.LookRotation(posEspejo - ojo, Vector3.up);
        espejo.transform.localScale = new Vector3(-tamEspejo.x, tamEspejo.y, 1f);   // x negativo: imagen espejada
        var mm = new Material(Shader.Find("DriveLab/PanelHUD")); mm.color = Color.white; mm.SetFloat("_ZTest", 4f); mm.renderQueue = 2450;
        System.IO.Directory.CreateDirectory("Assets/Materiales");
        AssetDatabase.DeleteAsset("Assets/Materiales/Retrovisor.mat"); AssetDatabase.CreateAsset(mm, "Assets/Materiales/Retrovisor.mat");
        espejo.GetComponent<Renderer>().sharedMaterial = mm;
        espejo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var camGO = new GameObject("Camara retrovisor"); camGO.transform.SetParent(auto, false);
        camGO.transform.localPosition = new Vector3(0f, ojo.y + 0.15f, ojo.z - 0.25f);
        camGO.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
        var cam = camGO.AddComponent<Camera>(); cam.fieldOfView = 22f; cam.nearClipPlane = 1.2f; cam.farClipPlane = 220f; cam.depth = -5;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        camGO.AddComponent<Retrovisor>().espejo = espejo.GetComponent<Renderer>();
    }

    // HUD estilo simulador (Gran Turismo): cronómetro arriba al centro, posición/vueltas arriba a la izquierda,
    // minimapa arriba a la derecha y velocidad + marcha abajo al centro. Siempre visible encima de la escena.
    static HudCabina CrearHud(Transform auto, Vector3 ojo)
    {
        var raiz = new GameObject("HUD"); raiz.transform.SetParent(auto, false);
        raiz.transform.localPosition = ojo + new Vector3(0, -0.02f, 2.3f);
        var h = raiz.AddComponent<HudCabina>();
        var paneles = new List<GameObject>();
        Color blanco = Color.white, cian = new Color(0.35f, 0.95f, 1f), ambar = new Color(1f, 0.78f, 0.2f);

        paneles.Add(PanelHud("Panel cronometro", raiz.transform, new Vector3(0, 0.86f, 0.01f), new Vector2(0.95f, 0.2f), new Color(0, 0, 0, 0.55f)));
        h.cronometro = TextoHud("Cronometro", raiz.transform, new Vector3(0, 0.86f, 0), "", 0.12f, blanco, TextAnchor.MiddleCenter);
        h.radio = TextoHud("Radio", raiz.transform, new Vector3(0, 0.7f, 0), "", 0.06f, cian, TextAnchor.UpperCenter);

        paneles.Add(PanelHud("Panel posicion", raiz.transform, new Vector3(-1.32f, 0.72f, 0.01f), new Vector2(0.86f, 0.5f), new Color(0, 0, 0, 0.55f)));
        h.info = TextoHud("Info", raiz.transform, new Vector3(-1.7f, 0.93f, 0), "", 0.068f, blanco, TextAnchor.UpperLeft);
        h.info.alignment = TextAlignment.Left;

        // Minimapa
        var mapa = new GameObject("Minimapa").transform; mapa.SetParent(raiz.transform, false);
        mapa.localPosition = new Vector3(1.38f, 0.68f, 0f);
        var fondoMapa = PanelHud("Fondo minimapa", mapa, new Vector3(0, 0, 0.01f), new Vector2(0.62f, 0.62f), new Color(1, 1, 1, 0.9f));
        var punto = PanelHud("Punto auto", mapa, new Vector3(0, 0, -0.01f), new Vector2(0.045f, 0.045f), new Color(1f, 0.2f, 0.2f, 1f));
        var mm = mapa.gameObject.AddComponent<MiniMapa>();
        mm.auto = auto; mm.punto = punto.transform; mm.fondo = fondoMapa.GetComponent<Renderer>();
        mm.tamano = new Vector2(0.58f, 0.58f);
        mm.mapaPista = MapaTextura("MapaPista", puntosPistaMundo, null, out mm.limitesPista);
        mm.mapaEscuela = MapaTextura("MapaEscuela", null, rutaEscuelaMundo, out mm.limitesEscuela);
        h.estadoRed = TextoHud("Estado API", raiz.transform, new Vector3(1.38f, 0.3f, 0), "", 0.04f, Color.green, TextAnchor.UpperCenter);

        // Velocidad + marcha abajo al centro
        paneles.Add(PanelHud("Panel velocidad", raiz.transform, new Vector3(0, -0.62f, 0.01f), new Vector2(0.8f, 0.32f), new Color(0, 0, 0, 0.55f)));
        h.velocimetro = TextoHud("Velocidad", raiz.transform, new Vector3(0.05f, -0.6f, 0), "0", 0.2f, blanco, TextAnchor.MiddleRight);
        h.marcha = TextoHud("Marcha", raiz.transform, new Vector3(0.14f, -0.6f, 0), "N", 0.2f, ambar, TextAnchor.MiddleLeft);
        TextoHud("km/h", raiz.transform, new Vector3(-0.05f, -0.74f, 0), "km/h", 0.045f, new Color(0.75f, 0.8f, 0.9f), TextAnchor.MiddleCenter);
        h.alerta = TextoHud("Alerta", raiz.transform, new Vector3(0, 0.3f, 0), "", 0.09f, new Color(1f, 0.85f, 0.15f), TextAnchor.MiddleCenter);

        // Flecha guía (escuela)
        var baseFlecha = new GameObject("Flecha guia (base)").transform; baseFlecha.SetParent(raiz.transform, false);
        baseFlecha.localPosition = new Vector3(0, -0.34f, 0); baseFlecha.localRotation = Quaternion.Euler(-60f, 0, 0);
        var flecha = new GameObject("Flecha guia").transform; flecha.SetParent(baseFlecha, false);
        var verde = new Color(0.15f, 1f, 0.5f, 0.95f);
        var cuerpoF = PanelHud("Cuerpo", flecha, new Vector3(0, 0, -0.05f), new Vector2(0.06f, 0.3f), verde); cuerpoF.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var p1 = PanelHud("Punta", flecha, new Vector3(-0.05f, 0, 0.1f), new Vector2(0.05f, 0.18f), verde); p1.transform.localRotation = Quaternion.Euler(90, 40f, 0);
        var p2 = PanelHud("Punta", flecha, new Vector3(0.05f, 0, 0.1f), new Vector2(0.05f, 0.18f), verde); p2.transform.localRotation = Quaternion.Euler(90, -40f, 0);
        h.flecha = flecha;

        // Panel central del menú / resultados
        var panel = new GameObject("Panel central"); panel.transform.SetParent(raiz.transform, false);
        panel.transform.localPosition = new Vector3(0, 0.05f, -0.2f);
        h.centro = TextoHud("Centro", panel.transform, new Vector3(0, 0, -0.01f), "", 0.085f, blanco, TextAnchor.MiddleCenter);
        var fondo = PanelHud("Fondo", panel.transform, Vector3.zero, new Vector2(2.4f, 1.55f), new Color(0.03f, 0.05f, 0.1f, 0.96f));
        h.fondoCentro = fondo.GetComponent<Renderer>();
        h.paneles = paneles.ToArray();
        CrearMenuPrincipal(raiz.transform);
        return h;
    }


    // Menú principal: fondo con título e ilustración + dos tarjetas + marco de neón que marca la opción elegida
    static void CrearMenuPrincipal(Transform hud)
    {
        var fondoTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Menu/menu_fondo.png");
        if (fondoTex == null) { Debug.LogWarning("DriveLab: faltan las texturas del menú en Assets/Menu"); return; }
        var raiz = new GameObject("Menu principal"); raiz.transform.SetParent(hud, false);
        raiz.transform.localPosition = new Vector3(0, 0.12f, 0.7f);
        var mp = raiz.AddComponent<MenuPrincipal>();
        var cont = new GameObject("Contenido"); cont.transform.SetParent(raiz.transform, false);
        mp.contenido = cont;
        const float k = 3.2f / 2048f;   // metros por píxel de la textura del fondo (menú de 3,2 m de ancho)
        Material MatMenu(string nombre, Texture tex, int cola)
        {
            string ruta = "Assets/Materiales/Menu_" + nombre + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(Shader.Find("DriveLab/PanelHUD")); AssetDatabase.CreateAsset(m, ruta); }
            m.mainTexture = tex; m.color = Color.white; m.SetFloat("_ZTest", 8f); m.renderQueue = cola; EditorUtility.SetDirty(m);
            return m;
        }
        GameObject Q(string nombre, Texture tex, Vector2 centroPx, Vector2 tamPx, int cola, float z)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = nombre; q.transform.SetParent(cont.transform, false);
            q.transform.localPosition = new Vector3((centroPx.x - 1024f) * k, (640f - centroPx.y) * k, z);
            q.transform.localScale = new Vector3(tamPx.x * k, tamPx.y * k, 1f);
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = MatMenu(nombre, tex, cola);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return q;
        }
        Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Menu/" + n);
        Q("Fondo", fondoTex, new Vector2(1024, 640), new Vector2(2048, 1280), 4004, 0.02f);
        var marco = Q("Marco seleccion", T("marco_seleccion.png"), new Vector2(610, 600), new Vector2(1080, 400), 4005, 0.01f);
        var t1 = Q("Tarjeta escuela", T("tarjeta_escuela.png"), new Vector2(610, 600), new Vector2(1000, 320), 4006, 0f);
        var t2 = Q("Tarjeta pista", T("tarjeta_pista.png"), new Vector2(610, 960), new Vector2(1000, 320), 4006, 0f);
        mp.tarjetas = new[] { t1.transform, t2.transform };
        mp.marco = marco.transform; mp.marcoRender = marco.GetComponent<Renderer>();
    }

    static GameObject PanelHud(string nombre, Transform padre, Vector3 pos, Vector2 tam, Color color)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = nombre; q.transform.SetParent(padre, false); q.transform.localPosition = pos; q.transform.localScale = new Vector3(tam.x, tam.y, 1f);
        string clave = "HUD_" + ColorUtility.ToHtmlStringRGBA(color);
        if (!cache.TryGetValue(clave, out var m) || m == null)
        {
            string ruta = "Assets/Materiales/" + clave + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(Shader.Find("DriveLab/PanelHUD")); AssetDatabase.CreateAsset(m, ruta); }
            m.color = color; m.SetFloat("_ZTest", 8f); m.renderQueue = 4000; EditorUtility.SetDirty(m);
            cache[clave] = m;
        }
        var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return q;
    }

    static TextMesh TextoHud(string nombre, Transform padre, Vector3 pos, string texto, float altura, Color color, TextAnchor ancla)
    {
        var t = Texto(nombre, padre, pos, texto, altura, color, ancla);
        t.GetComponent<MeshRenderer>().sharedMaterial = matTextoHud;
        return t;
    }

    // Dibuja el trazado (pista) o las calles y la ruta (escuela) en una textura para el minimapa
    static Texture2D MapaTextura(string nombre, List<Vector3> trazado, List<Vector3> ruta, out Vector4 limites)
    {
        const int N = 256;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = nombre, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(10, 14, 28, 200);
        float minX, minZ, maxX, maxZ;
        if (trazado != null && trazado.Count > 0)
        {
            minX = maxX = trazado[0].x; minZ = maxZ = trazado[0].z;
            foreach (var p in trazado) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
        }
        else { minX = -72f; maxX = 72f; minZ = -72f; maxZ = 72f; }
        float lado = Mathf.Max(maxX - minX, maxZ - minZ) * 1.12f;
        float cx = (minX + maxX) / 2f, cz = (minZ + maxZ) / 2f;
        limites = new Vector4(cx - lado / 2, cz - lado / 2, cx + lado / 2, cz + lado / 2);
        Vector4 L = limites;
        System.Action<Vector3, Vector3, int, Color32> linea = (a, b, grosor, col) =>
        {
            int pasos = 200;
            for (int s = 0; s <= pasos; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)pasos);
                int x = (int)((p.x - L.x) / (L.z - L.x) * N), y = (int)((p.z - L.y) / (L.w - L.y) * N);
                for (int dx = -grosor; dx <= grosor; dx++) for (int dy = -grosor; dy <= grosor; dy++)
                {
                    int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
                    px[yy * N + xx] = col;
                }
            }
        };
        if (trazado != null)
        {
            for (int i = 0; i < trazado.Count; i++) linea(trazado[i], trazado[(i + 1) % trazado.Count], 3, new Color32(235, 235, 240, 255));
            linea(trazado[0] + Vector3.left * 0.01f, trazado[0], 5, new Color32(255, 60, 60, 255));
        }
        else
        {
            foreach (float e in new[] { -60f, 0f, 60f })
            {
                linea(new Vector3(-65f, 0, e), new Vector3(65f, 0, e), 3, new Color32(200, 200, 210, 255));
                linea(new Vector3(e, 0, -65f), new Vector3(e, 0, 65f), 3, new Color32(200, 200, 210, 255));
            }
            if (ruta != null) foreach (var p in ruta) linea(p, p, 4, new Color32(40, 255, 120, 255));
        }
        tex.SetPixels32(px); tex.Apply();
        string rutaAsset = "Assets/Materiales/" + nombre + ".asset";
        AssetDatabase.DeleteAsset(rutaAsset); AssetDatabase.CreateAsset(tex, rutaAsset);
        return tex;
    }

    static void ConstruirCarroceria(Transform c, Material pintura, bool completo)
    {
        var negro = completo ? Mat("Negro", new Color(0.05f, 0.05f, 0.05f)) : pintura;
        var interior = completo ? Mat("Interior", new Color(0.12f, 0.12f, 0.14f)) : pintura;
        CuboLocal("Chasis", c, new Vector3(0, 0.55f, 0), new Vector3(1.8f, 0.4f, 4.1f), pintura);
        CuboLocal("Capo", c, new Vector3(0, 0.8f, 1.35f), new Vector3(1.72f, 0.14f, 1.4f), pintura);
        CuboLocal("Maletera", c, new Vector3(0, 0.82f, -1.55f), new Vector3(1.72f, 0.2f, 1.0f), pintura);
        CuboLocal("Puerta izq", c, new Vector3(-0.86f, 0.88f, -0.15f), new Vector3(0.08f, 0.32f, 1.7f), pintura);
        CuboLocal("Puerta der", c, new Vector3(0.86f, 0.88f, -0.15f), new Vector3(0.08f, 0.32f, 1.7f), pintura);
        CuboLocal("Aleron", c, new Vector3(0, 1.15f, -1.95f), new Vector3(1.7f, 0.05f, 0.35f), negro);
        CuboLocal("Soporte aleron", c, new Vector3(-0.6f, 1.0f, -1.95f), new Vector3(0.05f, 0.3f, 0.2f), negro);
        CuboLocal("Soporte aleron", c, new Vector3(0.6f, 1.0f, -1.95f), new Vector3(0.05f, 0.3f, 0.2f), negro);
        if (!completo) { CuboLocal("Cabina", c, new Vector3(0, 1.1f, -0.2f), new Vector3(1.5f, 0.5f, 1.6f), pintura); return; }
        CuboLocal("Tablero", c, new Vector3(0, 0.9f, 0.6f), new Vector3(1.6f, 0.16f, 0.3f), interior);
        CuboLocal("Asiento izq", c, new Vector3(-0.38f, 0.82f, -0.45f), new Vector3(0.55f, 0.15f, 0.55f), interior);
        CuboLocal("Respaldo izq", c, new Vector3(-0.38f, 1.12f, -0.75f), new Vector3(0.55f, 0.6f, 0.12f), interior);
        CuboLocal("Asiento der", c, new Vector3(0.38f, 0.82f, -0.45f), new Vector3(0.55f, 0.15f, 0.55f), interior);
        CuboLocal("Respaldo der", c, new Vector3(0.38f, 1.12f, -0.75f), new Vector3(0.55f, 0.6f, 0.12f), interior);
        var faro = MatLuz("Faro", new Color(1f, 0.97f, 0.85f), 1.2f);
        CuboLocal("Faro izq", c, new Vector3(-0.6f, 0.62f, 2.06f), new Vector3(0.35f, 0.12f, 0.03f), faro);
        CuboLocal("Faro der", c, new Vector3(0.6f, 0.62f, 2.06f), new Vector3(0.35f, 0.12f, 0.03f), faro);
        var stop = MatLuz("Stop", new Color(1f, 0.05f, 0.05f), 1f);
        CuboLocal("Stop izq", c, new Vector3(-0.65f, 0.65f, -2.06f), new Vector3(0.35f, 0.1f, 0.03f), stop);
        CuboLocal("Stop der", c, new Vector3(0.65f, 0.65f, -2.06f), new Vector3(0.35f, 0.1f, 0.03f), stop);
        CuboLocal("Franja", c, new Vector3(0, 0.875f, 1.35f), new Vector3(0.35f, 0.005f, 1.4f), Mat("LineaBlanca", new Color(0.95f, 0.95f, 0.95f)));
    }

    // ------------------------------------------------------------------ Proyecto
    static void ConfigProyecto()
    {
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        PlayerSettings.productName = "DriveLab VR";
        PlayerSettings.companyName = "UTP";
        QualitySettings.shadowDistance = 60f; QualitySettings.shadowCascades = 1;
        QualitySettings.shadows = ShadowQuality.HardOnly; QualitySettings.antiAliasing = 2; QualitySettings.pixelLightCount = 4;
        Time.fixedDeltaTime = 0.0166f;
    }

    // ------------------------------------------------------------------ Utilidades
    static GameObject BuscarPrefab(string nombre)
    {
        foreach (var guid in AssetDatabase.FindAssets(nombre + " t:Prefab"))
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(ruta) == nombre) return AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        }
        return null;
    }

    internal static Material Mat(string nombre, Color c)
    {
        string clave = "M_" + nombre;
        if (cache.TryGetValue(clave, out var m) && m != null) return m;
        System.IO.Directory.CreateDirectory("Assets/Materiales");
        string ruta = "Assets/Materiales/" + Limpio(nombre) + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, ruta); }
        m.color = c; m.SetFloat("_Glossiness", 0.2f);
        EditorUtility.SetDirty(m);
        cache[clave] = m; return m;
    }

    internal static Material MatLuz(string nombre, Color c, float intensidad)
    {
        var m = Mat(nombre, c);
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * intensidad);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return m;
    }

    static Material MatTransparente(string nombre, Color c)
    {
        string ruta = "Assets/Materiales/" + Limpio(nombre) + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Legacy Shaders/Transparent/Diffuse")); AssetDatabase.CreateAsset(m, ruta); }
        m.color = c; EditorUtility.SetDirty(m); return m;
    }

    static string Limpio(string s)
    {
        foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
        return s.Replace("RGBA(", "").Replace(")", "").Replace(", ", "_").Replace(".", "");
    }

    internal static GameObject Cubo(string nombre, Transform padre, Vector3 pos, Vector3 escala, Material m, bool collider)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        c.name = nombre; c.transform.SetParent(padre); c.transform.position = pos; c.transform.localScale = escala;
        c.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(c.GetComponent<Collider>());
        return c;
    }

    internal static GameObject CuboLocal(string nombre, Transform padre, Vector3 pos, Vector3 escala, Material m)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        c.name = nombre; Object.DestroyImmediate(c.GetComponent<Collider>());
        c.transform.SetParent(padre, false); c.transform.localPosition = pos; c.transform.localScale = escala;
        c.GetComponent<Renderer>().sharedMaterial = m;
        return c;
    }

    // altura = alto aproximado de una letra en metros
    internal static TextMesh Texto(string nombre, Transform padre, Vector3 pos, string texto, float altura, Color color, TextAnchor ancla)
    {
        var go = new GameObject(nombre); go.transform.SetParent(padre, false); go.transform.localPosition = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = fuente; tm.fontSize = 80; tm.characterSize = altura / 8f * 1.25f; tm.anchor = ancla;
        tm.alignment = TextAlignment.Center; tm.color = color; tm.text = texto;
        go.GetComponent<MeshRenderer>().sharedMaterial = matTexto;
        return tm;
    }
}
