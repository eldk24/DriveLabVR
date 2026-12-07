using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Circuito callejero inspirado en el GP de Las Vegas (≈2,2 km, de noche): recta principal, horquilla,
// recta del "Strip" con puentes peatonales, curvas de "la Esfera", pianos con relieve, muros con reja,
// farolas, vallas LED con publicidad, casinos con neón, estadio, torre Eiffel, fuentes y torre Stratosphere.
public static class CircuitoVegas
{
    public static readonly Vector3 Origen = new Vector3(320f, 0f, 0f);
    const float MedioAncho = 7f, Muro = 10.2f, PasoMuestra = 2f;

    static readonly Vector2[] Control =
    {
        new Vector2(0,0), new Vector2(130,0), new Vector2(260,0), new Vector2(292,6), new Vector2(306,28), new Vector2(298,52),
        new Vector2(272,62), new Vector2(230,66), new Vector2(196,74), new Vector2(182,100), new Vector2(180,160), new Vector2(180,300),
        new Vector2(180,440), new Vector2(186,488), new Vector2(206,512), new Vector2(238,518), new Vector2(266,504), new Vector2(280,476),
        new Vector2(286,420), new Vector2(290,300), new Vector2(294,190), new Vector2(304,160), new Vector2(334,146), new Vector2(400,144),
        new Vector2(436,136), new Vector2(452,110), new Vector2(452,60), new Vector2(440,-20), new Vector2(418,-42), new Vector2(360,-50),
        new Vector2(200,-52), new Vector2(60,-52), new Vector2(0,-50), new Vector2(-30,-42), new Vector2(-42,-22), new Vector2(-34,-6), new Vector2(-14,0)
    };

    static List<Vector3> P;      // centro de la pista (mundo)
    static List<Vector3> D;      // vector a la derecha de cada muestra
    static List<Vector3> T;      // tangente
    static List<float> S;        // distancia acumulada
    static Transform raiz;
    static Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static System.Random rnd;

    public static List<Vector3> Construir(Transform r, GestorSesion g)
    {
        raiz = r; mats.Clear(); rnd = new System.Random(21);
        Muestrear();
        int n = P.Count;

        Suelo();
        Calzada();
        Pianos();
        Muros();
        Farolas();
        Vallas();
        MetaYGrilla(g);
        Puentes();
        Tribunas();
        bool huracan = ModelosImportados();
        Hitos(!huracan);
        PantallasGigantes();
        Ciudad();
        return new List<Vector3>(P);
    }

    // ------------------------------------------------------------------ Trazado
    static void Muestrear()
    {
        var curva = new List<Vector2>();
        int m = Control.Length;
        for (int i = 0; i < m; i++)
        {
            Vector2 p0 = Control[(i - 1 + m) % m], p1 = Control[i], p2 = Control[(i + 1) % m], p3 = Control[(i + 2) % m];
            float t0 = 0, t1 = t0 + Mathf.Sqrt(Vector2.Distance(p0, p1)), t2 = t1 + Mathf.Sqrt(Vector2.Distance(p1, p2)), t3 = t2 + Mathf.Sqrt(Vector2.Distance(p2, p3));
            for (int k = 0; k < 24; k++)
            {
                float t = Mathf.Lerp(t1, t2, k / 24f);
                Vector2 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
                Vector2 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
                Vector2 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;
                Vector2 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
                Vector2 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;
                curva.Add((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2);
            }
        }
        // Remuestreo cada 2 m
        P = new List<Vector3>(); float acum = 0; P.Add(Mundo(curva[0]));
        int c = curva.Count;
        for (int i = 0; i < c; i++)
        {
            Vector2 a = curva[i], b = curva[(i + 1) % c]; float d = Vector2.Distance(a, b);
            while (acum + d >= PasoMuestra) { float t = (PasoMuestra - acum) / d; a = Vector2.Lerp(a, b, t); d = Vector2.Distance(a, b); acum = 0; P.Add(Mundo(a)); }
            acum += d;
        }
        if (Vector3.Distance(P[P.Count - 1], P[0]) < PasoMuestra * 0.5f) P.RemoveAt(P.Count - 1);
        int n = P.Count;
        T = new List<Vector3>(); D = new List<Vector3>(); S = new List<float>();
        float s = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 t = (P[(i + 1) % n] - P[(i - 1 + n) % n]).normalized;
            T.Add(t); D.Add(Vector3.Cross(Vector3.up, t).normalized);
            S.Add(s); s += Vector3.Distance(P[i], P[(i + 1) % n]);
        }
    }

    static Vector3 Mundo(Vector2 p) => Origen + new Vector3(p.x, 0, p.y);
    static Vector3 Rel(float x, float z) => Origen + new Vector3(x, 0, z);

    public static float DistanciaPista(Vector3 w)
    {
        float m = float.MaxValue;
        for (int i = 0; i < P.Count; i += 2) { float d = (new Vector2(P[i].x - w.x, P[i].z - w.z)).sqrMagnitude; if (d < m) m = d; }
        return Mathf.Sqrt(m);
    }

    // ------------------------------------------------------------------ Mallas por barrido
    // Barre un perfil (desplazamiento lateral, altura) a lo largo de la pista entre las muestras i0..i1.
    // normalDeseada = (lateral, vertical): orienta las caras para que la luz y las colisiones sean correctas.
    static GameObject Barrido(string nombre, int i0, int i1, Vector2[] perfil, Material m, float uEscala, Vector2 normalDeseada, bool collider)
    {
        int n = P.Count; int cuenta = ((i1 - i0) % n + n) % n + 1; if (i1 == i0 + n) cuenta = n + 1;
        int k = perfil.Length;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float distV = 0; var vcoord = new float[k];
        for (int j = 1; j < k; j++) { distV += Vector2.Distance(perfil[j], perfil[j - 1]); vcoord[j] = distV; }
        float s0 = 0;
        for (int c = 0; c < cuenta; c++)
        {
            int i = (i0 + c) % n;
            if (c > 0) s0 += Vector3.Distance(P[(i - 1 + n) % n], P[i]);
            for (int j = 0; j < k; j++)
            {
                v.Add(P[i] + D[i] * perfil[j].x + Vector3.up * perfil[j].y);
                uv.Add(new Vector2(s0 / uEscala, vcoord[j] / Mathf.Max(0.001f, distV)));
            }
        }
        for (int c = 0; c < cuenta - 1; c++)
            for (int j = 0; j < k - 1; j++)
            {
                int a = c * k + j, b = a + 1, cc = a + k, d = cc + 1;
                tri.AddRange(new[] { a, cc, b, b, cc, d });
            }
        // Orientación: comparar la normal del primer triángulo con la deseada
        if (tri.Count >= 3)
        {
            Vector3 nrm = Vector3.Cross(v[tri[1]] - v[tri[0]], v[tri[2]] - v[tri[0]]);
            int i = i0 % n;
            Vector3 deseada = D[i] * normalDeseada.x + Vector3.up * normalDeseada.y;
            if (Vector3.Dot(nrm, deseada) < 0) for (int t = 0; t < tri.Count; t += 3) { int x = tri[t + 1]; tri[t + 1] = tri[t + 2]; tri[t + 2] = x; }
        }
        var mesh = new Mesh { name = nombre, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        System.IO.Directory.CreateDirectory("Assets/Mallas/Vegas");
        string ruta = "Assets/Mallas/Vegas/" + nombre + ".asset";
        AssetDatabase.DeleteAsset(ruta); AssetDatabase.CreateAsset(mesh, ruta);
        var go = new GameObject(nombre); go.transform.SetParent(raiz, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    // ------------------------------------------------------------------ Materiales
    static Texture2D Tex(string nombre) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texturas/" + nombre);

    static Material MatTex(string nombre, string textura, Color color, float brillo = 0.15f, Texture emision = null, Color? colorEmision = null)
    {
        if (mats.TryGetValue(nombre, out var m) && m != null) return m;
        string ruta = "Assets/Materiales/Vegas/" + nombre + ".mat";
        System.IO.Directory.CreateDirectory("Assets/Materiales/Vegas");
        m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, ruta); }
        m.shader = Shader.Find("Standard");
        m.color = color; m.mainTexture = textura != null ? Tex(textura) : null; m.SetFloat("_Glossiness", brillo);
        if (emision != null || colorEmision.HasValue)
        {
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", emision); m.SetColor("_EmissionColor", colorEmision ?? Color.white);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(m); mats[nombre] = m; return m;
    }

    static Material Neon(Color c, float intensidad = 2f)
    {
        string nombre = "Neon_" + ColorUtility.ToHtmlStringRGB(c);
        if (mats.TryGetValue(nombre, out var m) && m != null) return m;
        m = MatTex(nombre, null, c * 0.6f, 0.4f, null, c * intensidad);
        return m;
    }

    static Material Unlit(string nombre, Texture tex, Color? color = null)
    {
        string clave = "U_" + nombre;
        if (mats.TryGetValue(clave, out var m) && m != null) return m;
        string ruta = "Assets/Materiales/Vegas/" + clave + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Unlit/Texture")); AssetDatabase.CreateAsset(m, ruta); }
        m.shader = Shader.Find(color.HasValue ? "Unlit/Color" : "Unlit/Texture");
        if (color.HasValue) m.color = color.Value; else m.mainTexture = tex;
        EditorUtility.SetDirty(m); mats[clave] = m; return m;
    }

    static Material Recortado(string nombre, string textura, bool sinLuz = false)
    {
        string clave = (sinLuz ? "CU_" : "C_") + nombre;
        if (mats.TryGetValue(clave, out var m) && m != null) return m;
        string ruta = "Assets/Materiales/Vegas/" + clave + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find(sinLuz ? "Unlit/Transparent Cutout" : "Legacy Shaders/Transparent/Cutout/Diffuse")); AssetDatabase.CreateAsset(m, ruta); }
        m.mainTexture = Tex(textura); m.SetFloat("_Cutoff", 0.3f); EditorUtility.SetDirty(m); mats[clave] = m; return m;
    }

    static Texture2D[] Anuncios()
    {
        var lista = new List<Texture2D>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Publicidad" }))
            lista.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid)));
        return lista.ToArray();
    }

    // ------------------------------------------------------------------ Elementos
    static void Suelo()
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Plane); s.name = "Suelo ciudad"; s.transform.SetParent(raiz);
        s.transform.position = Rel(205f, 280f) + Vector3.down * 0.01f; s.transform.localScale = new Vector3(110f, 1f, 110f);
        var m = MatTex("SueloCiudad", "asfalto.png", new Color(0.55f, 0.55f, 0.6f), 0.05f); m.mainTextureScale = new Vector2(120, 120);
        s.GetComponent<Renderer>().sharedMaterial = m;
    }

    static void Calzada()
    {
        int n = P.Count;
        var asf = MatTex("AsfaltoPista", "asfalto.png", new Color(0.62f, 0.62f, 0.66f), 0.25f);
        Barrido("Calzada", 0, n, new[] { new Vector2(-Muro, 0.02f), new Vector2(Muro, 0.02f) }, asf, 12f, new Vector2(0, 1), false);
        var blanco = Neon(new Color(0.9f, 0.9f, 0.9f), 0.25f);
        Barrido("Linea izquierda", 0, n, new[] { new Vector2(-MedioAncho - 0.15f, 0.028f), new Vector2(-MedioAncho + 0.15f, 0.028f) }, blanco, 4f, new Vector2(0, 1), false);
        Barrido("Linea derecha", 0, n, new[] { new Vector2(MedioAncho - 0.15f, 0.028f), new Vector2(MedioAncho + 0.15f, 0.028f) }, blanco, 4f, new Vector2(0, 1), false);
    }

    // Pianos rojo/blanco con relieve + franja verde en todas las curvas, a ambos lados
    static void Pianos()
    {
        int n = P.Count;
        var curva = new bool[n];
        for (int i = 0; i < n; i++)
            if (Mathf.Abs(Vector3.SignedAngle(T[i], T[(i + 3) % n], Vector3.up)) > 6f)
                for (int k = -4; k <= 4; k++) curva[((i + k) % n + n) % n] = true;
        var piano = MatTex("Piano", "piano.png", Color.white, 0.35f);
        var verde = MatTex("Verde", "verde.png", Color.white, 0.2f);
        int tramo = 0;
        for (int i = 0; i < n; i++)
        {
            if (!curva[i] || curva[(i - 1 + n) % n]) continue;
            int j = i; while (curva[(j + 1) % n] && j - i < n) j++;
            foreach (float lado in new[] { -1f, 1f })
            {
                // Perfil: sube desde el borde de la pista, meseta con relieve y bajada hacia la franja verde
                var perfil = new[] {
                    new Vector2(lado * (MedioAncho - 0.2f), 0.025f), new Vector2(lado * (MedioAncho + 0.05f), 0.085f),
                    new Vector2(lado * (MedioAncho + 0.95f), 0.085f), new Vector2(lado * (MedioAncho + 1.15f), 0.04f) };
                Barrido($"Piano {tramo} {(lado < 0 ? "I" : "D")}", i, j, perfil, piano, 2.4f, new Vector2(0, 1), true);
                var franja = new[] { new Vector2(lado * (MedioAncho + 1.15f), 0.04f), new Vector2(lado * (Muro - 0.3f), 0.04f) };
                Barrido($"Verde {tramo} {(lado < 0 ? "I" : "D")}", i, j, franja, verde, 6f, new Vector2(0, 1), false);
            }
            tramo++;
        }
    }

    static void Muros()
    {
        int n = P.Count;
        var muro = MatTex("Muro", "muro.png", Color.white, 0.1f);
        var reja = Recortado("Reja", "reja.png");
        foreach (float lado in new[] { -1f, 1f })
        {
            string L = lado < 0 ? "izquierdo" : "derecho";
            float a = lado * Muro, b = lado * (Muro + 0.55f);
            Barrido("Muro interior " + L, 0, n, new[] { new Vector2(a, 0f), new Vector2(a, 1.1f) }, muro, 6f, new Vector2(-lado, 0), true);
            PanelesAuspiciadores(lado, L);
            Barrido("Muro superior " + L, 0, n, new[] { new Vector2(a, 1.1f), new Vector2(b, 1.1f) }, MatTex("MuroGris", null, new Color(0.5f, 0.5f, 0.55f)), 6f, new Vector2(0, 1), false);
            Barrido("Muro exterior " + L, 0, n, new[] { new Vector2(b, 1.1f), new Vector2(b, 0f) }, muro, 6f, new Vector2(lado, 0), false);
            Barrido("Reja " + L + " A", 0, n, new[] { new Vector2(lado * (Muro + 0.3f), 1.1f), new Vector2(lado * (Muro + 0.3f), 3.8f) }, reja, 3f, new Vector2(-lado, 0), false);
            Barrido("Reja " + L + " B", 0, n, new[] { new Vector2(lado * (Muro + 0.3f), 1.1f), new Vector2(lado * (Muro + 0.3f), 3.8f) }, reja, 3f, new Vector2(lado, 0), false);
            // Postes de la reja cada 8 m
            var gris = MatTex("Poste", null, new Color(0.35f, 0.36f, 0.4f), 0.4f);
            var postes = new GameObject("Postes reja " + L).transform; postes.SetParent(raiz);
            for (int i = 0; i < n; i += 4)
                Cubo("Poste", postes, P[i] + D[i] * lado * (Muro + 0.3f) + Vector3.up * 2.45f, new Vector3(0.08f, 2.7f, 0.08f), gris, false, Quaternion.LookRotation(T[i]));
        }
    }

    // Publicidad de auspiciadores pegada a la cara interior del muro, debajo de la reja (como en la F1).
    // Un solo mesh por lado: paneles de ~4 m (dos tramos de 2 m) que alternan los logos del atlas 2x4.
    static readonly string RutaAuspiciadores = "Assets/Auspiciadores/auspiciadores_muro.png";
    const int LogosAtlas = 7;

    static void PanelesAuspiciadores(float lado, string L)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(RutaAuspiciadores);
        if (tex == null) return;
        var ti = AssetImporter.GetAtPath(RutaAuspiciadores) as TextureImporter;
        if (ti != null && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize < 2048 || ti.anisoLevel < 4))
        { ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.anisoLevel = 8; ti.SaveAndReimport(); tex = AssetDatabase.LoadAssetAtPath<Texture2D>(RutaAuspiciadores); }
        var mat = Unlit("Auspiciadores muro", tex);

        int n = P.Count;
        float off = lado * (Muro - 0.03f), y0 = 0.1f, y1 = 1.0f;
        // Sentido de lectura: el texto debe leerse de izquierda a derecha visto desde la pista
        bool alDerecho = Vector3.Dot(Vector3.Cross(Vector3.up, D[0] * lado), T[0]) > 0f;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        int logo = lado > 0 ? 3 : 0;
        for (int i = 0; i + 2 <= n; i += 2, logo++)
        {
            int t = logo % LogosAtlas;
            float u0 = (t % 2) * 0.5f + 0.003f, u1 = u0 + 0.5f - 0.006f;
            float vArriba = 1f - (t / 2) * 0.25f - 0.004f, vAbajo = vArriba - 0.25f + 0.008f;
            int s = v.Count;
            for (int c = 0; c < 3; c++)
            {
                int k = (i + c) % n;
                float f = c / 2f; float u = alDerecho ? Mathf.Lerp(u0, u1, f) : Mathf.Lerp(u1, u0, f);
                Vector3 b = P[k] + D[k] * off;
                v.Add(b + Vector3.up * y0); uv.Add(new Vector2(u, vAbajo));
                v.Add(b + Vector3.up * y1); uv.Add(new Vector2(u, vArriba));
            }
            for (int c = 0; c < 2; c++)
            {
                int a = s + c * 2;
                // Cara hacia la pista (normal = -D·lado)
                Vector3 nrm = Vector3.Cross(v[a + 1] - v[a], v[a + 2] - v[a]);
                if (Vector3.Dot(nrm, -D[(i + c) % n] * lado) >= 0f) tri.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                else tri.AddRange(new[] { a, a + 2, a + 1, a + 2, a + 3, a + 1 });
            }
        }
        var mesh = new Mesh { name = "Auspiciadores " + L, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        System.IO.Directory.CreateDirectory("Assets/Mallas/Vegas");
        string ruta = "Assets/Mallas/Vegas/Auspiciadores_" + L + ".asset";
        AssetDatabase.DeleteAsset(ruta); AssetDatabase.CreateAsset(mesh, ruta);
        var go = new GameObject("Publicidad auspiciadores muro " + L);
        go.transform.SetParent(raiz);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
    }

    static void Farolas()
    {
        int n = P.Count;
        var gris = MatTex("Poste", null, new Color(0.35f, 0.36f, 0.4f), 0.4f);
        var luz = Neon(new Color(1f, 0.93f, 0.75f), 3f);
        var g = new GameObject("Farolas").transform; g.SetParent(raiz);
        for (int i = 0, k = 0; i < n; i += 20, k++)
        {
            float lado = k % 2 == 0 ? 1f : -1f;
            Vector3 b = P[i] + D[i] * lado * (Muro + 1.3f);
            var rot = Quaternion.LookRotation(-D[i] * lado);
            Cubo("Farola", g, b + Vector3.up * 5f, new Vector3(0.22f, 10f, 0.22f), gris, true, rot);
            Cubo("Brazo", g, b + Vector3.up * 9.9f - D[i] * lado * 1.6f, new Vector3(0.15f, 0.15f, 3.4f), gris, false, rot);
            Cubo("Lampara", g, b + Vector3.up * 9.75f - D[i] * lado * 3.1f, new Vector3(0.6f, 0.15f, 1.2f), luz, false, rot);
        }
    }

    // Vallas publicitarias montadas en la reja, mirando a la pista (alternan los anuncios)
    static void Vallas()
    {
        int n = P.Count; var ads = Anuncios(); if (ads.Length == 0) return;
        var g = new GameObject("Vallas publicitarias").transform; g.SetParent(raiz);
        int a = 0;
        for (int i = 10, k = 0; i < n; i += 14, k++)
        {
            float lado = k % 2 == 0 ? -1f : 1f;
            var tex = ads[a++ % ads.Length];
            float asp = Mathf.Clamp((float)tex.width / tex.height, 0.6f, 2.6f);
            float alto = 2.3f, ancho = alto * asp;
            var q = Quad("Valla " + tex.name, g, P[i] + D[i] * lado * (Muro + 0.2f) + Vector3.up * 2.45f, Quaternion.LookRotation(D[i] * lado), new Vector2(ancho, alto), Unlit(tex.name, tex));
            Cubo("Marco valla", g, q.transform.position + D[i] * lado * 0.06f, new Vector3(ancho + 0.2f, alto + 0.2f, 0.08f), Neon(k % 3 == 0 ? new Color(1f, 0.2f, 0.8f) : new Color(0.1f, 0.8f, 1f), 1.5f), false, Quaternion.LookRotation(D[i] * lado));
        }
    }

    static void MetaYGrilla(GestorSesion g)
    {
        int n = P.Count;
        var negro = Unlit("Negro", null, new Color(0.03f, 0.03f, 0.03f)); var blanco = Unlit("Blanco", null, new Color(0.95f, 0.95f, 0.95f));
        var meta = new GameObject("Meta").transform; meta.SetParent(raiz);
        meta.SetPositionAndRotation(P[0], Quaternion.LookRotation(T[0]));
        for (int x = 0; x < 14; x++) for (int z = 0; z < 2; z++)
                CuboLocal("Cuadro", meta, new Vector3(-MedioAncho + 0.5f + x, 0.035f, z - 0.5f), new Vector3(1f, 0.01f, 1f), (x + z) % 2 == 0 ? negro : blanco);
        // Pórtico con semáforo de largada y banner
        var gris = MatTex("Poste", null, new Color(0.35f, 0.36f, 0.4f), 0.4f);
        CuboLocal("Pilar", meta, new Vector3(-Muro - 0.8f, 4.5f, 0), new Vector3(0.8f, 9f, 0.8f), gris).AddComponent<BoxCollider>();
        CuboLocal("Pilar", meta, new Vector3(Muro + 0.8f, 4.5f, 0), new Vector3(0.8f, 9f, 0.8f), gris).AddComponent<BoxCollider>();
        CuboLocal("Viga", meta, new Vector3(0, 8.6f, 0), new Vector3(2 * Muro + 2.4f, 1.6f, 0.8f), MatTex("VigaMeta", null, new Color(0.08f, 0.08f, 0.12f)));
        var banner = Quad("Banner meta", meta, Vector3.zero, Quaternion.identity, new Vector2(2 * Muro + 2f, 1.4f), Unlit("Banner", Tex("banner.png")));
        banner.transform.localPosition = new Vector3(0, 8.6f, -0.42f); banner.transform.localRotation = Quaternion.identity;
        for (int i = 0; i < 5; i++)
            CuboLocal("Luz largada", meta, new Vector3(-2.4f + i * 1.2f, 7.3f, -0.3f), new Vector3(0.7f, 0.7f, 0.2f), Neon(new Color(1f, 0.1f, 0.1f), 2.5f));
        // Grilla de partida (cajones blancos)
        for (int k = 1; k <= 10; k++)
        {
            int i = (n - k * 4) % n; float lado = k % 2 == 0 ? 2.8f : -2.8f;
            Cubo("Cajon grilla", raiz, P[i] + D[i] * lado + Vector3.up * 0.03f, new Vector3(3.2f, 0.01f, 0.25f), blanco, false, Quaternion.LookRotation(T[i]));
        }
        // Meta y sectores (triggers)
        for (int s = 0; s < 3; s++)
        {
            int i = s * n / 3;
            var go = new GameObject(s == 0 ? "Meta (trigger)" : "Sector " + (s + 1)); go.transform.SetParent(raiz);
            go.transform.SetPositionAndRotation(P[i], Quaternion.LookRotation(T[i]));
            var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.center = new Vector3(0, 2, 0); bc.size = new Vector3(2 * Muro, 4f, 1.5f);
            var pc = go.AddComponent<PuntoControl>(); pc.tipo = PuntoControl.Tipo.SectorPista; pc.indice = s;
        }
        g.sectoresPista = 3;
        int ig = (n - 6) % n;
        var salida = new GameObject("Salida Pista").transform; salida.SetParent(raiz);
        salida.SetPositionAndRotation(P[ig] + D[ig] * -2.8f + Vector3.up * 0.6f, Quaternion.LookRotation(T[ig]));
        g.salidaPista = salida;
    }

    // Puentes peatonales sobre la recta del Strip, con pantallas LED
    static void Puentes()
    {
        var ads = Anuncios();
        var gris = MatTex("Puente", null, new Color(0.2f, 0.22f, 0.28f), 0.5f);
        foreach (float zRel in new[] { 250f, 390f })
        {
            int i = Indice(Rel(180f, zRel));
            var rot = Quaternion.LookRotation(T[i]);
            var b = new GameObject("Puente peatonal").transform; b.SetParent(raiz); b.SetPositionAndRotation(P[i], rot);
            CuboLocal("Tablero", b, new Vector3(0, 7.5f, 0), new Vector3(2 * Muro + 8f, 1.2f, 5f), gris);
            foreach (float x in new[] { -Muro - 2.5f, Muro + 2.5f })
            {
                CuboLocal("Pilar", b, new Vector3(x, 3.5f, 0), new Vector3(1.6f, 7f, 3f), gris).AddComponent<BoxCollider>();
            }
            CuboLocal("Neon puente", b, new Vector3(0, 6.85f, -2.52f), new Vector3(2 * Muro + 8f, 0.12f, 0.05f), Neon(new Color(1f, 0.2f, 0.8f)));
            CuboLocal("Neon puente", b, new Vector3(0, 6.85f, 2.52f), new Vector3(2 * Muro + 8f, 0.12f, 0.05f), Neon(new Color(0.1f, 0.8f, 1f)));
            var q1 = Quad("LED puente", b, Vector3.zero, Quaternion.identity, new Vector2(2 * Muro, 1.1f), Unlit("Banner", Tex("banner.png")));
            q1.transform.localPosition = new Vector3(0, 7.5f, -2.53f);
            var q2 = Quad("LED puente", b, Vector3.zero, Quaternion.identity, new Vector2(2 * Muro, 1.1f), Unlit("Banner", Tex("banner.png")));
            q2.transform.localPosition = new Vector3(0, 7.5f, 2.53f); q2.transform.localRotation = Quaternion.Euler(0, 180, 0);
        }
    }

    static void Tribunas()
    {
        var gris = MatTex("Tribuna", null, new Color(0.45f, 0.47f, 0.52f), 0.2f);
        Color[] publico = { new Color(0.9f, 0.1f, 0.1f), new Color(1f, 0.85f, 0.1f), new Color(0.1f, 0.3f, 0.9f), Color.white, new Color(1f, 0.4f, 0.8f) };
        foreach (float x in new[] { 40f, 100f, 160f })
        {
            int i = Indice(Rel(x, 0));
            var t = new GameObject("Tribuna").transform; t.SetParent(raiz);
            t.SetPositionAndRotation(P[i] + D[i] * -(Muro + 6f), Quaternion.LookRotation(D[i]));
            for (int f = 0; f < 6; f++)
                CuboLocal("Grada", t, new Vector3(0, 0.5f + f * 0.8f, -f * 1.2f), new Vector3(50f, 1f + f * 1.6f, 1.2f), gris);
            CuboLocal("Techo", t, new Vector3(0, 8.2f, -3f), new Vector3(52f, 0.3f, 8f), MatTex("TechoTribuna", null, new Color(0.08f, 0.08f, 0.12f)));
            CuboLocal("Neon techo", t, new Vector3(0, 8.0f, 0.95f), new Vector3(52f, 0.2f, 0.1f), Neon(new Color(1f, 0.2f, 0.8f)));
            for (int p = 0; p < 90; p++)
            {
                int fila = rnd.Next(6); float px = -24f + (float)rnd.NextDouble() * 48f; var c = publico[rnd.Next(publico.Length)];
                CuboLocal("Persona", t, new Vector3(px, 1.45f + fila * 1.6f, -fila * 1.2f), new Vector3(0.45f, 0.9f, 0.35f), Neon(c, 0.3f));
            }
        }
        // Edificio de boxes entre la recta principal y la contrarrecta
        var boxes = Cubo("Edificio de boxes", raiz, Rel(220f, -26f) + Vector3.up * 4f, new Vector3(150f, 8f, 12f), MatTex("Boxes", null, new Color(0.85f, 0.86f, 0.9f), 0.5f), true, Quaternion.identity);
        Cubo("Neon boxes", raiz, Rel(220f, -19.9f) + Vector3.up * 7f, new Vector3(150f, 0.4f, 0.1f), Neon(new Color(0.1f, 0.8f, 1f)), false, Quaternion.identity);
        var letrero = GeneradorDriveLab.Texto("Letrero boxes", raiz, Vector3.zero, "DRIVELAB  ·  LAS VEGAS GRAND PRIX", 3.2f, new Color(1f, 0.25f, 0.8f), TextAnchor.MiddleCenter);
        letrero.transform.SetPositionAndRotation(Rel(220f, -19.8f) + Vector3.up * 4f, Quaternion.Euler(0, 180f, 0));
    }

    // Lugares emblemáticos
    static void Hitos(bool estadioProcedural = true)
    {
        // La Esfera: pantalla LED gigante
        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere); esfera.name = "La Esfera (LED)"; esfera.transform.SetParent(raiz);
        esfera.transform.position = Rel(390f, 575f) + Vector3.up * 42f; esfera.transform.localScale = Vector3.one * 95f;
        esfera.GetComponent<Renderer>().sharedMaterial = Unlit("Esfera", Tex("esfera.png"));
        esfera.AddComponent<TexturaAnimada>().velocidad = new Vector2(0.015f, 0f);
        Cubo("Base esfera", raiz, Rel(390f, 575f) + Vector3.up * 2f, new Vector3(60f, 4f, 60f), MatTex("Concreto", null, new Color(0.3f, 0.3f, 0.34f)), true, Quaternion.identity);

        // Estadio de fútbol (anillo de tribunas + cancha) — solo si no está el modelo del estadio Huracán
        if (estadioProcedural) EstadioProcedural();

        TorresYFuentes();
    }

    static void EstadioProcedural()
    {
        var est = new GameObject("Estadio de futbol").transform; est.SetParent(raiz); est.position = Rel(60f, 300f);
        var exterior = MatTex("Estadio", null, new Color(0.08f, 0.08f, 0.1f), 0.8f);
        int seg = 28; float rx = 72f, rz = 56f;
        for (int k = 0; k < seg; k++)
        {
            float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * rx, 0, Mathf.Sin(a0) * rz), p1 = new Vector3(Mathf.Cos(a1) * rx, 0, Mathf.Sin(a1) * rz);
            Vector3 m = (p0 + p1) / 2; float largo = Vector3.Distance(p0, p1) + 0.5f;
            var rot = Quaternion.LookRotation(p1 - p0);
            Cubo("Muro estadio", est, est.position + m + Vector3.up * 16f, new Vector3(6f, 32f, largo), exterior, true, rot);
            Cubo("Neon estadio", est, est.position + m * 1.045f + Vector3.up * 30f, new Vector3(0.4f, 0.6f, largo), Neon(new Color(0.9f, 0.9f, 1f), 2f), false, rot);
            // grada interior inclinada
            var g = Cubo("Grada estadio", est, est.position + m * 0.86f + Vector3.up * 10f, new Vector3(16f, 1f, largo), MatTex("GradaEstadio", null, new Color(0.6f, 0.1f, 0.12f)), false, rot);
            g.transform.rotation = rot * Quaternion.Euler(0, 0, 0) * Quaternion.AngleAxis(-35f, Vector3.forward);
        }
        var cancha = Cubo("Cancha", est, est.position + Vector3.up * 0.05f, new Vector3(105f, 0.1f, 68f), MatTex("Cesped estadio", null, new Color(0.18f, 0.55f, 0.2f)), false, Quaternion.identity);
        Cubo("Linea media", est, est.position + Vector3.up * 0.11f, new Vector3(0.3f, 0.02f, 68f), Neon(Color.white, 0.4f), false, Quaternion.identity);
        var nombreEst = GeneradorDriveLab.Texto("Nombre estadio", est, Vector3.zero, "DRIVELAB STADIUM", 6f, Color.white, TextAnchor.MiddleCenter);
        nombreEst.transform.SetPositionAndRotation(est.position + new Vector3(rx + 3.5f, 22f, 0), Quaternion.Euler(0, -90f, 0));
    }

    static void TorresYFuentes()
    {

        // Torre Eiffel (réplica del casino "París")
        var dorado = Neon(new Color(1f, 0.75f, 0.3f), 1.2f);
        var eiffel = new GameObject("Torre Eiffel").transform; eiffel.SetParent(raiz); eiffel.position = Rel(235f, 385f);
        for (int k = 0; k < 4; k++)
        {
            float a = k * 90f + 45f; Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
            var pata = Cubo("Pata", eiffel, eiffel.position + dir * 9f + Vector3.up * 20f, new Vector3(2.2f, 44f, 2.2f), dorado, true, Quaternion.LookRotation(dir) * Quaternion.Euler(-14f, 0, 0));
        }
        Cubo("Plataforma 1", eiffel, eiffel.position + Vector3.up * 30f, new Vector3(16f, 2f, 16f), dorado, false, Quaternion.identity);
        Cubo("Cuerpo", eiffel, eiffel.position + Vector3.up * 60f, new Vector3(5f, 60f, 5f), dorado, false, Quaternion.Euler(0, 45, 0));
        Cubo("Plataforma 2", eiffel, eiffel.position + Vector3.up * 62f, new Vector3(9f, 1.5f, 9f), dorado, false, Quaternion.identity);
        Cubo("Aguja", eiffel, eiffel.position + Vector3.up * 98f, new Vector3(1.4f, 18f, 1.4f), dorado, false, Quaternion.identity);

        // Fuentes (lago iluminado)
        var lago = Cubo("Lago de las fuentes", raiz, Rel(235f, 245f) + Vector3.up * 0.15f, new Vector3(58f, 0.3f, 100f), MatTex("Agua", null, new Color(0.05f, 0.25f, 0.45f), 0.95f), false, Quaternion.identity);
        for (int k = 0; k < 9; k++)
            Cubo("Chorro", raiz, Rel(235f, 205f + k * 10f) + Vector3.up * (6f + (k % 3) * 3f), new Vector3(0.6f, 12f + (k % 3) * 6f, 0.6f), Neon(new Color(0.8f, 0.95f, 1f), 1.5f), false, Quaternion.identity);

        // Torre Stratosphere
        var str = Rel(40f, 600f);
        Cubo("Stratosphere fuste", raiz, str + Vector3.up * 110f, new Vector3(10f, 220f, 10f), MatTex("Concreto claro", null, new Color(0.75f, 0.76f, 0.8f)), true, Quaternion.Euler(0, 45, 0));
        var cabina = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cabina.name = "Stratosphere cabina"; cabina.transform.SetParent(raiz);
        cabina.transform.position = str + Vector3.up * 215f; cabina.transform.localScale = new Vector3(34f, 7f, 34f);
        cabina.GetComponent<Renderer>().sharedMaterial = Neon(new Color(0.2f, 0.6f, 1f), 1f); Object.DestroyImmediate(cabina.GetComponent<Collider>());
        Cubo("Antena", raiz, str + Vector3.up * 245f, new Vector3(1.2f, 45f, 1.2f), Neon(new Color(1f, 0.2f, 0.2f), 2f), false, Quaternion.identity);

        // Cartel "Welcome to Fabulous Las Vegas" (versión DriveLab) entre la recta principal y la contrarrecta
        var cartel = new GameObject("Cartel Welcome").transform; cartel.SetParent(raiz);
        cartel.SetPositionAndRotation(Rel(70f, -24f), Quaternion.Euler(0, 180f, 0));
        foreach (float x in new[] { -2.5f, 2.5f }) CuboLocal("Poste cartel", cartel, new Vector3(x, 3f, 0.3f), new Vector3(0.5f, 6f, 0.5f), Neon(new Color(1f, 0.9f, 0.4f), 0.8f));
        var frente = Quad("Welcome frente", cartel, Vector3.zero, Quaternion.identity, new Vector2(12f, 7.5f), Recortado("Welcome", "welcome.png", true));
        frente.transform.localPosition = new Vector3(0, 8f, 0); frente.transform.localRotation = Quaternion.identity;
        var atras = Quad("Welcome atras", cartel, Vector3.zero, Quaternion.identity, new Vector2(12f, 7.5f), Recortado("Welcome", "welcome.png", true));
        atras.transform.localPosition = new Vector3(0, 8f, 0.6f); atras.transform.localRotation = Quaternion.Euler(0, 180, 0);
    }

    // Ciudad: casinos con neón junto al Strip, edificios medianos y casas en las afueras
    static void Ciudad()
    {
        var ads = Anuncios();
        var g = new GameObject("Ciudad").transform; g.SetParent(raiz);
        var noche = Tex("fachada_noche.png");
        var fachadas = new[] {
            MatTex("Fachada A", "fachada_noche.png", new Color(0.55f, 0.6f, 0.8f), 0.7f, noche, new Color(0.9f, 0.85f, 0.75f)),
            MatTex("Fachada B", "fachada_noche.png", new Color(0.7f, 0.55f, 0.75f), 0.7f, noche, new Color(0.9f, 0.8f, 0.9f)),
            MatTex("Fachada C", "fachada_noche.png", new Color(0.85f, 0.75f, 0.55f), 0.6f, noche, new Color(1f, 0.85f, 0.6f)),
            MatTex("Fachada D", "fachada_noche.png", new Color(0.45f, 0.7f, 0.75f), 0.8f, noche, new Color(0.7f, 0.95f, 1f)) };
        fachadas[0].mainTextureScale = new Vector2(2, 5);
        fachadas[1].mainTextureScale = new Vector2(2, 3); fachadas[2].mainTextureScale = new Vector2(3, 8); fachadas[3].mainTextureScale = new Vector2(2, 6);
        Color[] neones = { new Color(1f, 0.2f, 0.8f), new Color(0.1f, 0.85f, 1f), new Color(1f, 0.75f, 0.2f), new Color(0.6f, 0.3f, 1f), new Color(1f, 0.25f, 0.25f) };
        var casaMat = MatTex("Casa", null, new Color(0.82f, 0.74f, 0.62f), 0.1f);
        var techo = MatTex("Techo casa", null, new Color(0.55f, 0.25f, 0.2f), 0.1f);
        var reservadas = new List<Rect> { new Rect(-25, 230, 170, 140), new Rect(320, 510, 140, 130), new Rect(200, 360, 70, 50), new Rect(195, 185, 80, 120), new Rect(15, 555, 50, 90), new Rect(40, -45, 270, 40) };
        reservadas.AddRange(reservasExtra);
        string[] nombres = { "NEON PALACE", "GOLDEN SANDS", "DRIVELAB CASINO", "ROYAL FLUSH", "CRYSTAL TOWER", "LUCKY SEVEN", "DESERT STAR", "MIRAGE BAY" };
        int casino = 0, avisos = 0;
        for (float x = -150f; x <= 600f; x += 34f)
            for (float z = -170f; z <= 700f; z += 34f)
            {
                float jx = x + (float)rnd.NextDouble() * 8f - 4f, jz = z + (float)rnd.NextDouble() * 8f - 4f;
                bool reservado = false;
                foreach (var r in reservadas) if (r.Contains(new Vector2(jx, jz))) reservado = true;
                if (reservado) continue;
                Vector3 c = Rel(jx, jz);
                if (c.x < 115f && Mathf.Abs(c.z) < 160f) continue;   // deja libre la zona de la Escuela de manejo
                float tam = 14f + (float)rnd.NextDouble() * 12f;
                float dPista = DistanciaPista(c);
                if (dPista < Muro + 4f + tam * 0.72f) continue;
                bool strip = jx > 110f && jx < 380f && jz > 80f && jz < 560f;
                bool afueras = jx < -60f || jx > 500f || jz < -110f || jz > 640f;
                if (afueras && rnd.NextDouble() < 0.75)
                {
                    // Casa
                    Cubo("Casa", g, c + Vector3.up * 3f, new Vector3(10f, 6f, 9f), casaMat, true, Quaternion.Euler(0, rnd.Next(4) * 90f, 0));
                    Cubo("Techo", g, c + Vector3.up * 6.6f, new Vector3(11f, 1.2f, 10f), techo, false, Quaternion.identity);
                    continue;
                }
                float alto = strip ? 55f + (float)rnd.NextDouble() * 110f : 14f + (float)rnd.NextDouble() * 40f;
                if (dPista < 45f && !strip) alto *= 0.7f;
                var rot = Quaternion.Euler(0, rnd.Next(4) * 90f, 0);
                var mat = fachadas[rnd.Next(fachadas.Length)];
                var e = Cubo("Edificio", g, c + Vector3.up * alto / 2f, new Vector3(tam, alto, tam), mat, true, rot);
                e.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var neon = Neon(neones[rnd.Next(neones.Length)], 2.2f);
                if (strip || rnd.NextDouble() < 0.5)
                {
                    // Corona de neón y aristas iluminadas
                    Cubo("Corona neon", g, c + Vector3.up * (alto + 0.4f), new Vector3(tam + 0.6f, 0.8f, tam + 0.6f), neon, false, rot);
                    if (strip)
                        foreach (var esq in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
                            Cubo("Arista neon", g, c + rot * Vector3.Scale(esq, new Vector3(tam / 2f + 0.15f, 0, tam / 2f + 0.15f)) + Vector3.up * alto / 2f, new Vector3(0.35f, alto, 0.35f), neon, false, rot);
                }
                // Cartel del casino o pantalla gigante mirando a la pista
                if (dPista < 70f)
                {
                    int ip = Indice(c); Vector3 haciaPista = (P[ip] - c); haciaPista.y = 0; haciaPista.Normalize();
                    var mira = Quaternion.LookRotation(-haciaPista);
                    if (strip && casino < nombres.Length && alto > 70f && rnd.NextDouble() < 0.6)
                    {
                        var t = GeneradorDriveLab.Texto("Nombre casino", g, Vector3.zero, nombres[casino++], 4.2f, neones[rnd.Next(neones.Length)], TextAnchor.MiddleCenter);
                        t.transform.SetPositionAndRotation(c + haciaPista * (tam * 0.72f + 0.3f) + Vector3.up * (alto - 6f), Quaternion.LookRotation(-haciaPista));
                    }
                    else if (ads.Length > 0 && alto > 25f && avisos < 40)
                    {
                        var tex = ads[avisos++ % ads.Length];
                        float asp = Mathf.Clamp((float)tex.width / tex.height, 0.6f, 2.2f);
                        float h = Mathf.Min(alto * 0.45f, 22f), w = Mathf.Min(h * asp, tam * 1.3f); h = w / asp;
                        var q = Quad("Pantalla " + tex.name, g, c + haciaPista * (tam * 0.72f + 0.25f) + Vector3.up * (alto * 0.55f), mira, new Vector2(w, h), Unlit(tex.name, tex));
                        Cubo("Marco pantalla", g, q.transform.position - haciaPista * 0.08f, new Vector3(w + 0.8f, h + 0.8f, 0.1f), neon, false, mira);
                    }
                }
            }
    }

    // ------------------------------------------------------------------ Modelos 3D importados
    static readonly List<Rect> reservasExtra = new List<Rect>();

    // Coloca un modelo importado: lo escala para que entre en (largoMax × altoMax), lo apoya en el suelo y
    // lo centra en "pos". Devuelve null si el archivo no existe.
    static GameObject ColocarModelo(string ruta, string nombre, Vector3 pos, float yaw, float largoMax, float altoMax)
    {
        if (string.IsNullOrEmpty(ruta)) return null;
        var imp = AssetImporter.GetAtPath(ruta) as ModelImporter;
        if (imp != null && (imp.importAnimation || imp.animationType != ModelImporterAnimationType.None || imp.importCameras || imp.importLights))
        {
            imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None;
            imp.importCameras = false; imp.importLights = false; imp.SaveAndReimport();
        }
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        if (asset == null) { Debug.LogWarning("DriveLab: no se encontró el modelo " + ruta); return null; }
        var raizM = new GameObject(nombre).transform; raizM.SetParent(raiz);
        var m = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        m.transform.SetParent(raizM, false);
        foreach (var a in m.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
        foreach (var a in m.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(a);
        foreach (var c in m.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
        foreach (var l in m.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
        foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        var rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Object.DestroyImmediate(raizM.gameObject); return null; }
        Bounds b = Limites(rs);
        float largo = Mathf.Max(b.size.x, b.size.z);
        float k = Mathf.Min(largoMax / Mathf.Max(0.01f, largo), altoMax / Mathf.Max(0.01f, b.size.y));
        m.transform.localScale *= k;
        raizM.rotation = Quaternion.Euler(0, yaw, 0);
        b = Limites(rs);
        raizM.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
        foreach (var r in rs)
        {
            r.shadowCastingMode = r.bounds.size.magnitude > 6f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        // Colisión simple con la caja del edificio
        b = Limites(rs);
        var bc = raizM.gameObject.AddComponent<BoxCollider>();
        bc.center = raizM.InverseTransformPoint(b.center); bc.size = Quaternion.Inverse(raizM.rotation) * b.size;
        bc.size = new Vector3(Mathf.Abs(bc.size.x), Mathf.Abs(bc.size.y), Mathf.Abs(bc.size.z));
        Debug.Log($"DriveLab: {nombre} colocado ({b.size.x:F0} × {b.size.y:F0} × {b.size.z:F0} m)");
        return raizM.gameObject;
    }

    static Bounds Limites(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        foreach (var r in rs) if (r != null) b.Encapsulate(r.bounds);
        return b;
    }

    static string BuscarModelo(string carpeta)
    {
        if (!AssetDatabase.IsValidFolder(carpeta)) return null;
        string mejor = null; long tam = -1;
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { carpeta }))
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            long t = new System.IO.FileInfo(ruta).Length;
            if (t > tam) { tam = t; mejor = ruta; }
        }
        return mejor;
    }

    // Devuelve true si se colocó el estadio Huracán (entonces no se dibuja el estadio procedural)
    static bool ModelosImportados()
    {
        reservasExtra.Clear();
        // Estadio con tribuna techada (Llimpo): detrás de la contrarrecta, mirando a la pista
        if (ColocarModelo("Assets/Modelos/EstadioLlimpo/EstadioLlimpo.glb", "Tribuna techada (estadio Llimpo)", Rel(140f, -51f - Muro - 13f), 0f, 62f, 20f) != null)
            reservasExtra.Add(new Rect(100, -100, 85, 40));
        // Edificio Colón: frente a la recta principal, detrás de las tribunas
        if (ColocarModelo(BuscarModelo("Assets/Modelos/EdificioColon"), "Edificio Colon", Rel(95f, 72f), 180f, 48f, 75f) != null)
            reservasExtra.Add(new Rect(60, 40, 75, 65));
        // Rascacielos cyberpunk con neón (varias copias, mirando a la pista)
        var torres = new[] { new Vector3(128f, 0, 425f), new Vector3(128f, 0, 505f), new Vector3(340f, 0, 300f), new Vector3(342f, 0, 405f), new Vector3(505f, 0, 40f) };
        float[] altos = { 78f, 92f, 85f, 70f, 96f };
        for (int i = 0; i < torres.Length; i++)
        {
            Vector3 c = Rel(torres[i].x, torres[i].z);
            int ip = Indice(c); Vector3 h = P[ip] - c; h.y = 0;
            float yaw = Quaternion.LookRotation(h.normalized).eulerAngles.y;
            if (ColocarModelo("Assets/Modelos/EdificioCyberpunk/EdificioCyberpunk.glb", "Rascacielos cyberpunk " + (i + 1), c, yaw, 34f, altos[i]) != null)
                reservasExtra.Add(new Rect(torres[i].x - 24, torres[i].z - 24, 48, 48));
        }
        // Estadio Huracán (si ya está importado): reemplaza al estadio procedural
        string rutaH = BuscarModelo("Assets/Modelos/EstadioHuracan");
        if (rutaH != null && ColocarModelo(rutaH, "Estadio Huracan", Rel(60f, 300f), 90f, 165f, 45f) != null) return true;
        return false;
    }

    // ------------------------------------------------------------------ Pantallas LED gigantes
    static void PantallasGigantes()
    {
        var ads = Anuncios(); if (ads.Length == 0) return;
        var anchos = new List<Texture2D>(); var altos = new List<Texture2D>();
        foreach (var t in ads) { float a = (float)t.width / t.height; if (a >= 1.25f) anchos.Add(t); if (a <= 1.15f) altos.Add(t); }
        if (anchos.Count == 0) anchos.AddRange(ads); if (altos.Count == 0) altos.AddRange(ads);
        // Horizontal: al final de la recta principal, de frente a los pilotos que frenan para la horquilla
        Pantalla("Pantalla gigante horizontal", Rel(338f, 2f), -90f, new Vector2(38f, 16f), 9f, anchos.ToArray(), 0);
        // Segunda horizontal: al fondo de la contrarrecta
        Pantalla("Pantalla gigante horizontal 2", Rel(-75f, -48f), 90f, new Vector2(30f, 13f), 7f, anchos.ToArray(), 3);
        // Vertical (más alta que ancha): al final de la recta del Strip, de frente a los pilotos
        Pantalla("Pantalla gigante vertical", Rel(170f, 560f), 180f, new Vector2(14f, 30f), 6f, altos.ToArray(), 0);
        reservasExtra.Add(new Rect(310, -25, 55, 50)); reservasExtra.Add(new Rect(-100, -70, 50, 45)); reservasExtra.Add(new Rect(145, 540, 50, 45));
    }

    // "yaw" = hacia dónde mira la cara de la pantalla
    static void Pantalla(string nombre, Vector3 pos, float yaw, Vector2 tam, float altura, Texture2D[] lista, int inicio)
    {
        var p = new GameObject(nombre).transform; p.SetParent(raiz);
        p.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var estructura = MatTex("Estructura pantalla", null, new Color(0.12f, 0.12f, 0.15f), 0.5f);
        // Columnas y caja trasera
        foreach (float x in new[] { -tam.x * 0.3f, tam.x * 0.3f })
            CuboLocal("Columna", p, new Vector3(x, altura / 2f, -1.2f), new Vector3(1.4f, altura, 1.4f), estructura).AddComponent<BoxCollider>();
        CuboLocal("Caja pantalla", p, new Vector3(0, altura + tam.y / 2f, -1.0f), new Vector3(tam.x + 1.6f, tam.y + 1.6f, 1.4f), estructura);
        // Fondo negro del panel LED y marco de neón
        CuboLocal("Panel LED", p, new Vector3(0, altura + tam.y / 2f, -0.28f), new Vector3(tam.x, tam.y, 0.05f), Unlit("Negro", null, new Color(0.03f, 0.03f, 0.03f)));
        var neon = Neon(new Color(0.15f, 0.85f, 1f), 2.4f);
        CuboLocal("Marco sup", p, new Vector3(0, altura + tam.y + 0.45f, -0.3f), new Vector3(tam.x + 1.2f, 0.35f, 0.35f), neon);
        CuboLocal("Marco inf", p, new Vector3(0, altura - 0.45f, -0.3f), new Vector3(tam.x + 1.2f, 0.35f, 0.35f), neon);
        CuboLocal("Marco izq", p, new Vector3(-tam.x / 2f - 0.45f, altura + tam.y / 2f, -0.3f), new Vector3(0.35f, tam.y + 1.2f, 0.35f), neon);
        CuboLocal("Marco der", p, new Vector3(tam.x / 2f + 0.45f, altura + tam.y / 2f, -0.3f), new Vector3(0.35f, tam.y + 1.2f, 0.35f), neon);
        // Imagen (quad que mira hacia +Z local: el quad de Unity se ve desde -Z, por eso se gira 180°)
        var img = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(img.GetComponent<Collider>());
        img.name = "Imagen"; img.transform.SetParent(p, false);
        img.transform.localPosition = new Vector3(0, altura + tam.y / 2f, -0.2f); img.transform.localRotation = Quaternion.Euler(0, 180f, 0);
        var mat = MatPantalla(); img.GetComponent<Renderer>().sharedMaterial = mat;
        img.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var pg = p.gameObject.AddComponent<PantallaGigante>();
        pg.anuncios = lista; pg.imagen = img.GetComponent<Renderer>(); pg.tamMaximo = tam; pg.indice = inicio % lista.Length; pg.intervalo = 7f;
        // Imagen inicial en el editor
        var t0 = lista[pg.indice]; float asp = (float)t0.width / t0.height; float w = tam.x, h = w / asp; if (h > tam.y) { h = tam.y; w = h * asp; }
        img.transform.localScale = new Vector3(w, h, 1f);
    }

    static Material MatPantalla()
    {
        const string clave = "PantallaLED";
        if (mats.TryGetValue(clave, out var m) && m != null) return m;
        string ruta = "Assets/Materiales/Vegas/" + clave + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, ruta); }
        m.shader = Shader.Find("Sprites/Default"); m.color = Color.white;
        EditorUtility.SetDirty(m); mats[clave] = m; return m;
    }

    // ------------------------------------------------------------------ Utilidades
    static int Indice(Vector3 w)
    {
        int mejor = 0; float m = float.MaxValue;
        for (int i = 0; i < P.Count; i++) { float d = (new Vector2(P[i].x - w.x, P[i].z - w.z)).sqrMagnitude; if (d < m) { m = d; mejor = i; } }
        return mejor;
    }

    static GameObject Cubo(string nombre, Transform padre, Vector3 pos, Vector3 escala, Material m, bool collider, Quaternion rot)
    {
        var c = GeneradorDriveLab.Cubo(nombre, padre, pos, escala, m, collider);
        c.transform.rotation = rot;
        return c;
    }

    static GameObject CuboLocal(string nombre, Transform padre, Vector3 pos, Vector3 escala, Material m) => GeneradorDriveLab.CuboLocal(nombre, padre, pos, escala, m);

    static GameObject Quad(string nombre, Transform padre, Vector3 pos, Quaternion rot, Vector2 tam, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = nombre; q.transform.SetParent(padre, true); q.transform.SetPositionAndRotation(pos, rot); q.transform.localScale = new Vector3(tam.x, tam.y, 1f);
        // "rot" sigue la convención de Unity: el quad se ve desde el lado contrario a su eje Z
        var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q;
    }
}
