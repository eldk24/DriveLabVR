using UnityEngine;

// Persona de la ciudad. Camina por su ruta (si tiene) y, cuando el jugador se acerca,
// se detiene, lo mira, lo saluda con la mano y muestra un globo de texto "¡Hola! Soy ...".
// Con clic (FPS) o gatillo/pinza (VR) sobre la persona se avanza en la conversación.
// Funciona igual con el jugador FPS y con el Camera Rig de VR (usa la cámara activa).
public class PersonaNPC : MonoBehaviour
{
    public string nombre = "Ana";
    [TextArea] public string[] frases = { "¡Suerte en tu examen!" };
    public Transform brazoIzq, brazoDer, piernaIzq, piernaDer;
    public Vector3[] ruta;               // puntos en el mundo; vacío = se queda quieta
    public float velocidad = 1.9f;
    public float distanciaSaludo = 4f;

    private Transform jugador;
    private Transform globo, fondo;
    private TextMesh texto;
    private Quaternion rotInicial;
    private int destino;
    private bool cerca;
    private float tSaludo = -10f, tFrase;
    private int indiceFrase = -1;
    private float fase;

    private void Start()
    {
        rotInicial = transform.rotation;
        fase = Random.value * 10f;
        CrearGlobo();
        globo.gameObject.SetActive(false);
    }

    public void Hablar()
    {
        if (frases == null || frases.Length == 0) return;
        indiceFrase = (indiceFrase + 1) % frases.Length;
        Mostrar(frases[indiceFrase]);
        tSaludo = Time.time - 1.5f;   // un saludo corto
        tFrase = Time.time;
    }

    private void Update()
    {
        if (jugador == null || !jugador.gameObject.activeInHierarchy) jugador = BuscarJugador();

        float dist = float.MaxValue;
        Vector3 haciaJugador = Vector3.zero;
        if (jugador != null)
        {
            haciaJugador = jugador.position - transform.position;
            haciaJugador.y = 0f;
            dist = haciaJugador.magnitude;
        }

        if (!cerca && dist < distanciaSaludo)
        {
            cerca = true;
            indiceFrase = -1;
            Mostrar("¡Hola! Soy " + nombre);
            tSaludo = Time.time;
            tFrase = Time.time;
        }
        else if (cerca && dist > distanciaSaludo + 1.5f)
        {
            cerca = false;
            globo.gameObject.SetActive(false);
        }

        float t = Time.time + fase;
        if (cerca)
        {
            // Mirar al jugador
            if (haciaJugador.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(haciaJugador), 5f * Time.deltaTime);
            // Después del saludo, cuenta algo por su cuenta
            if (indiceFrase == -1 && Time.time - tFrase > 3.5f) Hablar();
            Piernas(0f);
        }
        else if (ruta != null && ruta.Length >= 2)
        {
            Vector3 meta = ruta[destino];
            Vector3 d = meta - transform.position; d.y = 0f;
            if (d.magnitude < 0.25f) destino = (destino + 1) % ruta.Length;
            else
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 4f * Time.deltaTime);
                transform.position += transform.forward * velocidad * Time.deltaTime;
                transform.position = new Vector3(transform.position.x, meta.y, transform.position.z);
            }
            Piernas(Mathf.Sin(t * velocidad * 5f));
        }
        else
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, rotInicial, 2f * Time.deltaTime);
            Piernas(0f);
        }

        // Brazos: saludo con la mano derecha o balanceo al caminar / respirar
        bool saludando = Time.time - tSaludo < 2.5f;
        float paso = (!cerca && ruta != null && ruta.Length >= 2) ? Mathf.Sin(t * velocidad * 5f) : 0.08f * Mathf.Sin(t * 1.5f);
        if (brazoIzq != null) brazoIzq.localRotation = Quaternion.Euler(-paso * 25f, 0f, -4f);
        if (brazoDer != null)
            brazoDer.localRotation = saludando
                ? Quaternion.Euler(0f, 0f, 150f + 18f * Mathf.Sin(Time.time * 12f))
                : Quaternion.Euler(paso * 25f, 0f, 4f);
    }

    private void LateUpdate()
    {
        // El globo siempre mira a la cámara
        if (globo != null && globo.gameObject.activeSelf && jugador != null)
            globo.rotation = Quaternion.LookRotation(globo.position - jugador.position);
    }

    private void Piernas(float s)
    {
        if (piernaIzq != null) piernaIzq.localRotation = Quaternion.Euler(s * 28f, 0f, 0f);
        if (piernaDer != null) piernaDer.localRotation = Quaternion.Euler(-s * 28f, 0f, 0f);
    }

    private static Transform BuscarJugador()
    {
        Camera c = Camera.main;
        if (c != null && c.isActiveAndEnabled) return c.transform;
        foreach (Camera cam in Camera.allCameras)
            if (cam.isActiveAndEnabled) return cam.transform;
        return null;
    }

    private void Mostrar(string mensaje)
    {
        globo.gameObject.SetActive(true);
        texto.text = mensaje;
        string[] lineas = mensaje.Split('\n');
        int largo = 0;
        foreach (string l in lineas) largo = Mathf.Max(largo, l.Length);
        fondo.localScale = new Vector3(largo * 0.105f + 0.35f, lineas.Length * 0.25f + 0.18f, 1f);
    }

    private void CrearGlobo()
    {
        globo = new GameObject("Globo").transform;
        globo.SetParent(transform, false);
        globo.localPosition = new Vector3(0f, 2.25f, 0f);

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "Fondo";
        quad.transform.SetParent(globo, false);
        var mr = quad.GetComponent<MeshRenderer>();
        mr.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 1f, 1f, 0.92f) };
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.sortingOrder = 0;
        fondo = quad.transform;

        var go = new GameObject("Texto");
        go.transform.SetParent(globo, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        texto = go.AddComponent<TextMesh>();
        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        texto.font = fuente;
        texto.fontSize = 64;
        texto.characterSize = 0.032f;
        texto.anchor = TextAnchor.MiddleCenter;
        texto.alignment = TextAlignment.Center;
        texto.color = new Color(0.1f, 0.1f, 0.15f);
        var tr = go.GetComponent<MeshRenderer>();
        tr.material = fuente.material;
        tr.sortingOrder = 1;
    }
}
