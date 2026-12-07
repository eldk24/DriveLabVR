using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Escuela de manejo "viva": reutiliza los modelos low-poly de la TA5 (casas, edificios, grifo, árboles, farolas,
// bancas, paraderos, pileta, mesas, personas y autos) para llenar las manzanas, las veredas y los alrededores.
// Manzanas (centro): NO parque (-30, 30) · NE edificios y estacionamiento (30, 30) · SO casas y grifo (-30, -30)
//                    SE colegio (30, -30, lo arma GeneradorDriveLab). Alrededor: avenida de circunvalación con
//                    tráfico, barrio de casas y colinas que tapan el borde del terreno.
public static class EscuelaViva
{
    const string RM = "Assets/TA5/Modelos/", RC = "Assets/TA5/Car/";
    const float Vereda = 0.18f;            // altura de la vereda (cubos de 49 x 49 en cada manzana)
    const float Borde = 24.5f;             // media manzana
    const float Anillo = 84f;              // avenida de circunvalación (media longitud)
    static Transform raiz;
    static System.Random rnd;
    static readonly List<Vector3> ocupados = new List<Vector3>();

    static Material negro, blanco, gris, marron, verde, verdeOscuro, verdeClaro, ladrillo, ladrilloOscuro, concreto, beige, crema,
        terracota, celeste, cristal, cristalAzul, madera, piedra, agua, luzFarola, cesped, cespedOscuro, asfalto, rojo, azul,
        amarillo, naranja, rosado, piel1, piel2, piel3, jean, franjaVerde, amarilloShell, rojoShell, tela, techoRojo, techoGris, lineaBlanca;

    static Material M(string n, Color c, float brillo = 0.1f)
    {
        var m = GeneradorDriveLab.Mat("EV_" + n, c);
        m.SetFloat("_Glossiness", brillo); EditorUtility.SetDirty(m); return m;
    }

    public static void Construir(Transform padre)
    {
        raiz = new GameObject("Escuela viva (modelos TA5)").transform;
        raiz.SetParent(padre, false);
        rnd = new System.Random(24);
        ocupados.Clear();
        // Puntos que el mobiliario no debe tapar: semáforos, señales, paso peatonal, paraderos
        ocupados.AddRange(new[] { new Vector3(6.2f, 0, -7f), new Vector3(-6.2f, 0, 7f), new Vector3(-7f, 0, -6.2f), new Vector3(7f, 0, 6.2f),
            new Vector3(6.5f, 0, -54.2f), new Vector3(-54.2f, 0, -45f), new Vector3(-6f, 0, 50f), new Vector3(54f, 0, 20f), new Vector3(54f, 0, 16f), new Vector3(54f, 0, 24f),
            new Vector3(30f, 0, 7f), new Vector3(-30f, 0, -7f) });
        Materiales();
        Parque(new Vector3(-30f, 0, 30f));
        Edificios(new Vector3(30f, 0, 30f));
        Residencial(new Vector3(-30f, 0, -30f));
        Mobiliario();
        Personas();
        Circunvalacion();
        Colinas();
    }

    // ------------------------------------------------------------------ Materiales
    static void Materiales()
    {
        negro = M("Negro", new Color(0.08f, 0.08f, 0.08f)); blanco = M("Blanco", new Color(0.92f, 0.92f, 0.9f));
        gris = M("Gris", new Color(0.35f, 0.35f, 0.38f)); marron = M("Marron", new Color(0.42f, 0.27f, 0.15f));
        verde = M("Hojas", new Color(0.24f, 0.55f, 0.22f)); verdeOscuro = M("HojasPino", new Color(0.12f, 0.38f, 0.2f));
        verdeClaro = M("HojasClaras", new Color(0.42f, 0.66f, 0.26f));
        ladrillo = M("Ladrillo", new Color(0.62f, 0.32f, 0.22f)); ladrilloOscuro = M("LadrilloOscuro", new Color(0.46f, 0.23f, 0.17f));
        concreto = M("Concreto", new Color(0.72f, 0.72f, 0.7f)); beige = M("Beige", new Color(0.88f, 0.81f, 0.68f));
        crema = M("Crema", new Color(0.94f, 0.91f, 0.83f)); terracota = M("Terracota", new Color(0.78f, 0.47f, 0.33f));
        celeste = M("Celeste", new Color(0.62f, 0.77f, 0.87f)); rosado = M("Rosado", new Color(0.9f, 0.7f, 0.72f));
        cristal = M("CristalOscuro", new Color(0.16f, 0.2f, 0.26f), 0.9f); cristalAzul = M("CristalAzul", new Color(0.32f, 0.47f, 0.64f), 0.92f);
        madera = M("Madera", new Color(0.55f, 0.36f, 0.2f)); piedra = M("Piedra", new Color(0.62f, 0.6f, 0.57f));
        agua = M("Agua", new Color(0.3f, 0.56f, 0.86f), 0.95f);
        luzFarola = GeneradorDriveLab.MatLuz("EV_LuzFarola", new Color(1f, 0.93f, 0.75f), 1.2f);
        cesped = M("Cesped", new Color(0.36f, 0.6f, 0.27f)); cespedOscuro = M("CespedColina", new Color(0.3f, 0.48f, 0.24f));
        asfalto = M("Asfalto", new Color(0.21f, 0.21f, 0.23f), 0.05f); lineaBlanca = M("Linea", new Color(0.95f, 0.95f, 0.95f));
        rojo = M("Rojo", new Color(0.8f, 0.13f, 0.13f)); azul = M("Azul", new Color(0.16f, 0.36f, 0.8f));
        amarillo = M("Amarillo", new Color(0.95f, 0.8f, 0.2f)); naranja = M("Naranja", new Color(0.95f, 0.5f, 0.15f));
        piel1 = M("Piel1", new Color(0.87f, 0.7f, 0.55f)); piel2 = M("Piel2", new Color(0.72f, 0.52f, 0.38f));
        piel3 = M("Piel3", new Color(0.55f, 0.38f, 0.27f)); jean = M("Jean", new Color(0.2f, 0.3f, 0.5f));
        franjaVerde = M("FranjaGrifo", new Color(0.1f, 0.6f, 0.3f)); amarilloShell = M("AmarilloGrifo", new Color(1f, 0.82f, 0.05f));
        rojoShell = M("RojoGrifo", new Color(0.86f, 0.08f, 0.07f)); tela = M("TelaSombrilla", new Color(0.95f, 0.45f, 0.2f));
        techoRojo = M("TechoRojo", new Color(0.62f, 0.24f, 0.18f)); techoGris = M("TechoGris", new Color(0.36f, 0.36f, 0.4f));
    }

    static Dictionary<string, Material> Mapa(params (string, Material)[] pares)
    {
        var d = new Dictionary<string, Material>();
        foreach (var (k, m) in pares) d[k] = m;
        return d;
    }

    // ------------------------------------------------------------------ Utilidades
    // Los modelos de la TA5 tienen el frente hacia -Z (las personas, hacia +Z)
    static float Frente(Vector3 dir) => Quaternion.LookRotation(-dir).eulerAngles.y;

    static GameObject Modelo(string archivo, string nombre, Transform padre, Vector3 pos, float yaw, Dictionary<string, Material> mapa,
                             float escala = 1f, bool colision = true, Bounds? colisionLocal = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RM + archivo);
        if (prefab == null) { Debug.LogWarning("DriveLab: falta el modelo " + RM + archivo); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                string o = ms[i] != null ? ms[i].name : "";
                foreach (var par in mapa) if (o.Contains(par.Key)) { ms[i] = par.Value; break; }
            }
            r.sharedMaterials = ms;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        if (colision)
        {
            Bounds b = colisionLocal ?? Limites(go);
            var bc = go.AddComponent<BoxCollider>(); bc.center = b.center - go.transform.position; bc.size = b.size;
        }
        go.transform.localScale = Vector3.one * escala;
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        return go;
    }

    static Bounds Limites(GameObject go)
    {
        bool hay = false; var b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!hay) { b = r.bounds; hay = true; } else b.Encapsulate(r.bounds); }
        return b;
    }

    static GameObject Plano(string nombre, Vector3 centro, Vector3 tam, Material m) => GeneradorDriveLab.Cubo(nombre, raiz, centro, tam, m, false);

    static bool Libre(Vector3 p, float radio)
    {
        foreach (var o in ocupados) if (new Vector2(o.x - p.x, o.z - p.z).sqrMagnitude < radio * radio) return false;
        return true;
    }

    static float Azar(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    static GameObject Arbol(Vector3 pos, bool pino, float escala, bool colision = true)
    {
        var col = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(0.5f, 2.4f, 0.5f));
        var hojas = pino ? verdeOscuro : (rnd.Next(3) == 0 ? verdeClaro : verde);
        return Modelo(pino ? "Pino.obj" : "Arbol.obj", pino ? "Pino" : "Arbol", raiz, pos, Azar(0f, 360f),
            Mapa(("Tronco", marron), ("Hojas", hojas)), escala, colision, col);
    }

    // ------------------------------------------------------------------ Manzana NO: parque con pileta
    static void Parque(Vector3 c)
    {
        float y = Vereda;
        Plano("Cesped parque", c + new Vector3(0, y + 0.006f, 0), new Vector3(40f, 0.012f, 40f), cesped);
        Plano("Camino parque EO", c + new Vector3(0, y + 0.014f, 0), new Vector3(40f, 0.012f, 3.2f), piedra);
        Plano("Camino parque NS", c + new Vector3(0, y + 0.015f, 0), new Vector3(3.2f, 0.012f, 40f), piedra);
        Plano("Plaza pileta", c + new Vector3(0, y + 0.016f, 0), new Vector3(13f, 0.012f, 13f), piedra);
        Modelo("Pileta.obj", "Pileta", raiz, c + new Vector3(0, y, 0), 0f, Mapa(("Piedra", piedra), ("Agua", agua)), 1.25f);
        // Bancas mirando a la pileta
        var mapaBanca = Mapa(("Metal", negro), ("Madera", madera));
        foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            Vector3 p = c + d * 6.2f + Quaternion.Euler(0, 90, 0) * d * 3.2f;
            Modelo("Banca.obj", "Banca parque", raiz, p + Vector3.up * y, Frente(-d), mapaBanca, 1.1f);
        }
        // Árboles en los cuatro cuadrantes (uno queda con mesas de café)
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                if (sx > 0 && sz < 0)
                {
                    var mapaMesa = Mapa(("Metal", gris), ("Madera", madera), ("Tela", tela));
                    var mapaSilla = Mapa(("Metal", negro), ("Madera", madera));
                    foreach (var m in new[] { new Vector3(10f, 0, -10f), new Vector3(15.5f, 0, -14.5f), new Vector3(10.5f, 0, -16f) })
                    {
                        Modelo("MesaSombrilla.obj", "Mesa con sombrilla", raiz, c + m + Vector3.up * y, Azar(0, 90), mapaMesa);
                        Modelo("Silla.obj", "Silla", raiz, c + m + new Vector3(1.1f, y, 0), Frente(Vector3.right), mapaSilla, 1f, false);
                        Modelo("Silla.obj", "Silla", raiz, c + m + new Vector3(-1.1f, y, 0), Frente(Vector3.left), mapaSilla, 1f, false);
                    }
                    Arbol(c + new Vector3(17f, y, -6f), false, 1.2f);
                    continue;
                }
                foreach (var (a, b) in new[] { (7.5f, 8f), (8f, 15f), (15f, 7.5f), (15.5f, 15.5f) })
                    Arbol(c + new Vector3(sx * (a + Azar(-0.8f, 0.8f)), y, sz * (b + Azar(-0.8f, 0.8f))), rnd.Next(3) == 0, Azar(1f, 1.45f));
            }
        var letrero = GeneradorDriveLab.Texto("Letrero parque", raiz, c + new Vector3(-6f, y + 1.1f, -20.6f), "PARQUE DRIVELAB", 0.42f, new Color(0.15f, 0.3f, 0.12f), TextAnchor.MiddleCenter);
        letrero.transform.rotation = Quaternion.identity;
        GeneradorDriveLab.Cubo("Base letrero", raiz, c + new Vector3(-6f, y + 0.5f, -20.4f), new Vector3(5.2f, 1f, 0.3f), crema, true);
    }

    // ------------------------------------------------------------------ Manzana NE: edificios y estacionamiento
    static void Edificios(Vector3 c)
    {
        float y = Vereda;
        var mapaDep = Mapa(("Fachada", beige), ("Marco", blanco), ("Cristal", cristal), ("Losa", concreto), ("Metal", negro), ("Azotea", gris));
        var mapaDep2 = Mapa(("Fachada", celeste), ("Marco", blanco), ("Cristal", cristalAzul), ("Losa", concreto), ("Metal", negro), ("Azotea", gris));
        var mapaLad = Mapa(("Ladrillo", ladrillo), ("Losa", concreto), ("Marco", blanco), ("Cristal", cristal), ("Toldo", rojo), ("Azotea", gris), ("Metal", negro));
        Modelo("Departamentos.obj", "Departamentos", raiz, c + new Vector3(-14f, y, -12.5f), Frente(Vector3.back), mapaDep);
        Modelo("EdificioLadrillo.obj", "Edificio de ladrillo", raiz, c + new Vector3(10f, y, -12.5f), Frente(Vector3.back), mapaLad);
        Modelo("Departamentos.obj", "Departamentos", raiz, c + new Vector3(-14f, y, 13f), Frente(Vector3.forward), mapaDep2, 1f);
        // Estacionamiento con autos
        Vector3 e = c + new Vector3(11f, y, 13f);
        Plano("Estacionamiento", e + new Vector3(0, 0.01f, 0), new Vector3(21f, 0.012f, 15f), asfalto);
        for (int i = 0; i <= 4; i++)
            Plano("Linea estacionamiento", e + new Vector3(-9f + i * 4.5f, 0.018f, 1.5f), new Vector3(0.15f, 0.01f, 5.5f), lineaBlanca);
        for (int i = 0; i < 4; i++)
        {
            if (i == 2) continue;   // un espacio libre
            AutoEstacionado(e + new Vector3(-6.75f + i * 4.5f, 0.01f, 1.5f), rnd.Next(2) == 0 ? 0f : 180f, i == 3);
        }
        Arbol(c + new Vector3(-1f, y, 3f), false, 1.3f);
        Arbol(c + new Vector3(19f, y, 2f), true, 1.2f);
    }

    // ------------------------------------------------------------------ Manzana SO: casas y grifo
    static void Residencial(Vector3 c)
    {
        float y = Vereda;
        Plano("Jardines", c + new Vector3(0, y + 0.006f, 0), new Vector3(42f, 0.012f, 42f), cesped);
        Material[] paredes = { beige, crema, celeste, rosado, terracota, amarillo };
        Material[] techos = { techoRojo, techoGris, terracota };
        int k = 0;
        void Casa(Vector3 p, Vector3 frente)
        {
            var mapa = Mapa(("Zocalo", gris), ("Pared", paredes[k % paredes.Length]), ("Techo", techos[k % techos.Length]), ("Ladrillo", ladrillo),
                            ("Marco", blanco), ("Puerta", madera), ("Vidrio", cristalAzul));
            k++;
            Modelo("Casa.obj", "Casa", raiz, c + p + Vector3.up * y, Frente(frente), mapa, 1.15f);
            // Caminito de entrada hasta la vereda
            Plano("Entrada casa", c + p + frente * 5.2f + Vector3.up * (y + 0.014f), frente.x != 0 ? new Vector3(3.2f, 0.012f, 1.4f) : new Vector3(1.4f, 0.012f, 3.2f), piedra);
        }
        // Frente a la calle norte (z = 0), a la calle este (x = 0) y a la calle sur (z = -60)
        foreach (float x in new[] { -17f, -6f, 4.5f }) Casa(new Vector3(x, 0, 15.5f), Vector3.forward);
        foreach (float z in new[] { 3f, -8f, -18.5f }) Casa(new Vector3(15.5f, 0, z), Vector3.right);
        Casa(new Vector3(3f, 0, -16.5f), Vector3.back);
        // Árboles en los jardines
        foreach (var p in new[] { new Vector3(-11.5f, 0, 12f), new Vector3(-1f, 0, 12f), new Vector3(10f, 0, 9f), new Vector3(12f, 0, -2.5f),
                                  new Vector3(12f, 0, -13.5f), new Vector3(-4f, 0, -4f), new Vector3(4f, 0, -6f), new Vector3(-2f, 0, 4f) })
            Arbol(c + p + Vector3.up * y, rnd.Next(2) == 0, Azar(0.95f, 1.3f));
        // Grifo frente a la calle oeste (x = -60), al lado de la salida del examen
        Plano("Patio del grifo", c + new Vector3(-19f, y + 0.012f, -14f), new Vector3(10f, 0.012f, 18f), concreto);
        var mapaGrifo = Mapa(("Franja", franjaVerde), ("Losa", blanco), ("Metal", gris), ("Surtidor", rojoShell), ("Pantalla", negro),
                             ("Fachada", amarilloShell), ("Cristal", cristalAzul), ("Marco", rojoShell));
        Modelo("Grifo.obj", "Grifo", raiz, c + new Vector3(-16f, y, -14f), Frente(Vector3.left), mapaGrifo);
        var aviso = GeneradorDriveLab.Texto("Letrero grifo", raiz, c + new Vector3(-23.2f, y + 6.6f, -14f), "GRIFO DRIVELAB", 0.55f, new Color(0.85f, 0.1f, 0.08f), TextAnchor.MiddleCenter);
        aviso.transform.rotation = Quaternion.Euler(0, 90f, 0);
        AutoEstacionado(c + new Vector3(-19f, y + 0.012f, -3f), 0f, false);
    }

    // ------------------------------------------------------------------ Autos (modelos car_1 / car_2 de la TA5)
    static Material MatAuto(int n)
    {
        string ruta = "Assets/Materiales/EV_Auto" + n + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, ruta); }
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(RC + "Textures/Car_Texture_" + n + ".png");
        m.color = Color.white; m.SetFloat("_Glossiness", 0.45f);
        EditorUtility.SetDirty(m); return m;
    }

    // Crea el auto (enderezado, 4,2 m de largo, frente a +Z, apoyado en el suelo) dentro de un objeto vacío
    static GameObject Auto(string nombre, Vector3 pos, float yaw, bool policia)
    {
        int n = policia ? 2 : 1;
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(RC + "car_" + n + ".fbx");
        if (modelo == null) return null;
        var mat = MatAuto(n);
        var auto = new GameObject(nombre); auto.transform.SetParent(raiz, false);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.transform.SetParent(auto.transform, false);
        foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            var ms = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < ms.Length; i++) ms[i] = mat;
            r.sharedMaterials = ms;
        }
        Quaternion original = inst.transform.localRotation;
        Quaternion[] giros = { Quaternion.identity, Quaternion.Euler(90f, 0, 0), Quaternion.Euler(-90f, 0, 0), Quaternion.Euler(0, 0, 90f), Quaternion.Euler(0, 0, -90f), Quaternion.Euler(180f, 0, 0) };
        foreach (var g in giros)
        {
            inst.transform.localRotation = g * original;
            Bounds b = Limites(inst);
            if (b.size.y > Mathf.Min(b.size.x, b.size.z) + 0.001f) continue;
            Bounds ruedas = LimitesFiltro(inst, "whell");
            if (ruedas.size != Vector3.zero && ruedas.center.y > b.center.y) continue;
            break;
        }
        Bounds lim = Limites(inst);
        if (lim.size.x > lim.size.z) inst.transform.localRotation = Quaternion.Euler(0, 90f, 0) * inst.transform.localRotation;
        lim = Limites(inst);
        float largo = Mathf.Max(lim.size.x, lim.size.z);
        if (largo > 0.0001f) inst.transform.localScale *= 4.2f / largo;
        lim = Limites(inst);
        inst.transform.localPosition += new Vector3(-lim.center.x, -lim.min.y, -lim.center.z);
        lim = Limites(inst);
        var col = auto.AddComponent<BoxCollider>(); col.center = lim.center; col.size = lim.size;
        auto.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return auto;
    }

    static Bounds LimitesFiltro(GameObject go, string filtro)
    {
        bool hay = false; var b = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.name.ToLower().Contains(filtro)) continue;
            if (!hay) { b = r.bounds; hay = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void AutoEstacionado(Vector3 pos, float yaw, bool policia) => Auto(policia ? "Patrullero estacionado" : "Auto estacionado", pos, yaw, policia);

    // ------------------------------------------------------------------ Veredas: farolas, árboles, paraderos, bancas
    static void Mobiliario()
    {
        var mapaFarola = Mapa(("Metal", negro), ("Luz", luzFarola));
        var colPoste = new Bounds(new Vector3(0f, 2.1f, 0f), new Vector3(0.3f, 4.2f, 0.3f));
        var mapaBanca = Mapa(("Metal", negro), ("Madera", madera));
        Vector3[] centros = { new Vector3(-30, 0, 30), new Vector3(30, 0, 30), new Vector3(-30, 0, -30), new Vector3(30, 0, -30) };
        Vector3[] lados = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        int k = 0;
        foreach (var c in centros)
            foreach (var d in lados)
            {
                Vector3 a = Vector3.Cross(Vector3.up, d);   // a lo largo de la vereda
                for (float t = -20f; t <= 20.1f; t += 8f, k++)
                {
                    Vector3 p = c + d * (Borde - 0.9f) + a * t;
                    if (!Libre(p, 3f)) continue;
                    p.y = Vereda;
                    if (k % 2 == 0) Modelo("Farola.obj", "Farola", raiz, p, Quaternion.LookRotation(d).eulerAngles.y, mapaFarola, 1.25f, true, colPoste);
                    else Arbol(p, false, Azar(0.8f, 1.05f));
                }
            }
        // Paraderos (de cara a la calle) con banca al lado
        var mapaParadero = Mapa(("Metal", gris), ("Losa", concreto), ("Cristal", cristalAzul), ("Madera", madera));
        Modelo("Paradero.obj", "Paradero", raiz, new Vector3(30f, Vereda, 7.4f), Frente(Vector3.back), mapaParadero);
        Modelo("Paradero.obj", "Paradero", raiz, new Vector3(-30f, Vereda, -7.4f), Frente(Vector3.forward), mapaParadero);
        Modelo("Banca.obj", "Banca", raiz, new Vector3(38f, Vereda, 7.2f), Frente(Vector3.back), mapaBanca);
        Modelo("Banca.obj", "Banca", raiz, new Vector3(-38f, Vereda, -7.2f), Frente(Vector3.forward), mapaBanca);
    }

    // ------------------------------------------------------------------ Personas (modelo TA5 + PersonaNPC)
    static void Personas()
    {
        var g = new GameObject("Personas").transform; g.SetParent(raiz, false);
        Material[] camisas = { rojo, azul, amarillo, naranja, blanco, verde, celeste, rosado };
        Material[] pieles = { piel1, piel2, piel3 };
        Material[] pantalones = { jean, negro, marron, gris };
        string[][] frases =
        {
            new[] { "¡Suerte en tu examen de manejo!", "Recuerda: en la zona escolar\nel límite es 30 km/h." },
            new[] { "Si el semáforo está en ámbar,\nmejor detente.", "Siempre dale el paso al peatón." },
            new[] { "Yo saqué mi brevete aquí.", "Usa los espejos antes de girar." },
            new[] { "El parque está lindo hoy.", "¡Maneja con cuidado!" },
            new[] { "Estoy esperando el bus.", "La línea de pare se respeta." },
        };
        int n = 0;
        void Persona(Vector3 pos, float yaw, Vector3[] ruta, float vel = 1.5f)
        {
            bool mujer = n % 2 == 1;
            string[] nombres = mujer ? new[] { "Ana", "Carla", "Sofía", "Rosa", "Lucía", "Valeria", "Mía" } : new[] { "Luis", "Miguel", "Jorge", "Pedro", "Andrés", "Diego", "Raúl" };
            string nombre = nombres[(n / 2) % nombres.Length];
            var mapa = Mapa(("Piel", pieles[n % 3]), ("Camisa", camisas[n % camisas.Length]), ("Pantalon", pantalones[n % pantalones.Length]),
                            ("Zapato", negro), ("Pelo", n % 4 == 0 ? marron : negro), ("Ojos", negro));
            var go = new GameObject("Persona " + nombre); go.transform.SetParent(g, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var cuerpo = Pieza(mujer ? "PersonaMujer.obj" : "PersonaHombre.obj", "Cuerpo", go.transform, Vector3.zero, mapa);
            if (cuerpo == null) { Object.DestroyImmediate(go); return; }
            var npc = go.AddComponent<PersonaNPC>();
            npc.nombre = nombre; npc.frases = frases[n % frases.Length]; npc.ruta = ruta; npc.velocidad = vel; npc.distanciaSaludo = 5f;
            npc.brazoIzq = Pieza("Brazo.obj", "Brazo izq", go.transform, new Vector3(-0.27f, 1.43f, 0f), mapa);
            npc.brazoDer = Pieza("Brazo.obj", "Brazo der", go.transform, new Vector3(0.27f, 1.43f, 0f), mapa);
            npc.piernaIzq = Pieza("Pierna.obj", "Pierna izq", go.transform, new Vector3(-0.1f, 0.9f, 0f), mapa);
            npc.piernaDer = Pieza("Pierna.obj", "Pierna der", go.transform, new Vector3(0.1f, 0.9f, 0f), mapa);
            var col = go.AddComponent<CapsuleCollider>(); col.center = new Vector3(0, 0.9f, 0); col.height = 1.8f; col.radius = 0.3f;
            n++;
        }
        // Caminan alrededor de tres manzanas (por la vereda, a 3,2 m del borde), en ambos sentidos
        float o = Borde - 3.2f;
        foreach (var c in new[] { new Vector3(-30, Vereda, 30), new Vector3(30, Vereda, 30), new Vector3(-30, Vereda, -30) })
        {
            var esquinas = new[] { c + new Vector3(-o, 0, -o), c + new Vector3(o, 0, -o), c + new Vector3(o, 0, o), c + new Vector3(-o, 0, o) };
            for (int i = 0; i < 3; i++)
            {
                bool horario = i == 1;
                int inicio = i * 1 + (i == 2 ? 1 : 0);
                var ruta = new Vector3[4];
                for (int j = 0; j < 4; j++) ruta[j] = esquinas[((horario ? inicio - 1 - j : inicio + 1 + j) % 4 + 4) % 4];
                Vector3 desde = esquinas[inicio] + (ruta[0] - esquinas[inicio]) * Azar(0.1f, 0.6f);
                Persona(desde, Quaternion.LookRotation(ruta[0] - desde).eulerAngles.y, ruta, Azar(1.3f, 1.8f));
            }
        }
        // En el parque, en los paraderos, en el grifo y en el colegio (quietos)
        Persona(new Vector3(-30f + 4.6f, Vereda + 0.016f, 30f - 4.6f), 315f, null);
        Persona(new Vector3(-30f - 3f, Vereda + 0.016f, 30f + 5f), 160f, null);
        Persona(new Vector3(28.5f, Vereda, 7.8f), 180f, null);
        Persona(new Vector3(-31.5f, Vereda, -7.8f), 0f, null);
        Persona(new Vector3(-48f, Vereda + 0.012f, -40.5f), 270f, null);
        Persona(new Vector3(20f, Vereda, -45f), 0f, new[] { new Vector3(20f, Vereda, -45f), new Vector3(42f, Vereda, -45f) }, 1.2f);
    }

    static Transform Pieza(string archivo, string nombre, Transform padre, Vector3 localPos, Dictionary<string, Material> mapa)
    {
        var go = Modelo(archivo, nombre, padre, Vector3.zero, 0f, mapa, 1f, false);
        if (go == null) return null;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.identity;
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    // ------------------------------------------------------------------ Avenida de circunvalación con tráfico y barrio
    static void Circunvalacion()
    {
        float A = Anillo, ancho = 9f;
        // Avenida (cuatro tramos) y conexiones con las seis calles del examen
        foreach (float s in new[] { -1f, 1f })
        {
            Plano("Avenida", new Vector3(0, 0.02f, s * A), new Vector3(2 * A + ancho, 0.04f, ancho), asfalto);
            Plano("Avenida", new Vector3(s * A, 0.021f, 0), new Vector3(ancho, 0.04f, 2 * A + ancho), asfalto);
            for (float t = -A + 6f; t <= A - 6f; t += 7f)
            {
                Plano("Linea avenida", new Vector3(t, 0.045f, s * A), new Vector3(3.5f, 0.01f, 0.15f), lineaBlanca);
                Plano("Linea avenida", new Vector3(s * A, 0.046f, t), new Vector3(0.15f, 0.01f, 3.5f), lineaBlanca);
            }
            foreach (float e in new[] { -60f, 0f, 60f })
            {
                float largo = A - ancho / 2f - 65f;
                Plano("Conexion", new Vector3(s * (65f + largo / 2f), 0.019f, e), new Vector3(largo, 0.04f, 10f), asfalto);
                Plano("Conexion", new Vector3(e, 0.0195f, s * (65f + largo / 2f)), new Vector3(10f, 0.04f, largo), asfalto);
            }
        }
        // Tráfico: dos carriles en sentidos opuestos (los autos frenan si el alumno se les cruza)
        Vector3[] Carril(float r, bool horario)
        {
            float k = 7f;   // esquinas recortadas
            var p = new List<Vector3> { new Vector3(-r + k, 0, -r), new Vector3(r - k, 0, -r), new Vector3(r, 0, -r + k), new Vector3(r, 0, r - k),
                                        new Vector3(r - k, 0, r), new Vector3(-r + k, 0, r), new Vector3(-r, 0, r - k), new Vector3(-r, 0, -r + k) };
            if (horario) p.Reverse();
            for (int i = 0; i < p.Count; i++) p[i] += Vector3.up * 0.04f;
            return p.ToArray();
        }
        var trafico = new GameObject("Trafico").transform; trafico.SetParent(raiz, false);
        foreach (var (r, horario) in new[] { (A - 2.2f, false), (A + 2.2f, true) })
        {
            var ruta = Carril(r, horario);
            for (int i = 0; i < 4; i++)
            {
                int i0 = (i * ruta.Length) / 4;
                var auto = Auto("Auto en transito", ruta[i0] + Vector3.up * 0.04f, 0f, i == 1 && !horario);
                if (auto == null) continue;
                auto.transform.SetParent(trafico, true);
                var mr = auto.AddComponent<MovimientoRuta>();
                mr.ruta = ruta; mr.cerrada = true; mr.velocidad = Azar(8f, 11f); mr.frenarAnteJugador = true;
                mr.destinoInicial = (i0 + 1) % ruta.Length;
            }
        }
        // Barrio exterior: casas mirando a la avenida y pinos detrás
        Material[] paredes = { beige, crema, celeste, rosado, terracota, amarillo };
        Material[] techos = { techoRojo, techoGris, terracota };
        float R = A + ancho / 2f + 9f;
        int n = 0;
        foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            Vector3 a = Vector3.Cross(Vector3.up, d);
            for (float t = -A + 4f; t <= A - 4f; t += 13f, n++)
            {
                Vector3 p = d * R + a * (t + Azar(-1.5f, 1.5f));
                var mapa = Mapa(("Zocalo", gris), ("Pared", paredes[n % paredes.Length]), ("Techo", techos[n % techos.Length]), ("Ladrillo", ladrillo),
                                ("Marco", blanco), ("Puerta", madera), ("Vidrio", cristalAzul));
                Modelo("Casa.obj", "Casa barrio", raiz, p, Frente(-d), mapa, Azar(1.05f, 1.3f));
                Arbol(p + d * 9f + a * Azar(-4f, 4f), true, Azar(1.1f, 1.7f), false);
                if (n % 2 == 0) Arbol(p + d * 14f + a * Azar(-5f, 5f), rnd.Next(2) == 0, Azar(1.2f, 1.8f), false);
            }
        }
    }

    // ------------------------------------------------------------------ Colinas que cierran el horizonte (oeste, norte y sur)
    static void Colinas()
    {
        var g = new GameObject("Colinas").transform; g.SetParent(raiz, false);
        void Colina(Vector3 c, Vector3 escala)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.name = "Colina"; s.transform.SetParent(g, false);
            s.transform.position = c; s.transform.localScale = escala;
            var r = s.GetComponent<Renderer>(); r.sharedMaterial = cespedOscuro; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        for (float t = -150f; t <= 110f; t += 42f)
        {
            Colina(new Vector3(t + Azar(-8, 8), -6f, 150f + Azar(0, 12)), new Vector3(Azar(70, 95), Azar(34, 52), Azar(45, 60)));
            Colina(new Vector3(t + Azar(-8, 8), -6f, -150f - Azar(0, 12)), new Vector3(Azar(70, 95), Azar(34, 52), Azar(45, 60)));
        }
        for (float t = -110f; t <= 110f; t += 42f)
            Colina(new Vector3(-150f - Azar(0, 12), -6f, t + Azar(-8, 8)), new Vector3(Azar(45, 60), Azar(34, 52), Azar(70, 95)));
    }
}
