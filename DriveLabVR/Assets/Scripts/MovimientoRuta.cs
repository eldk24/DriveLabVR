using UnityEngine;

// Mueve un vehículo (auto en la avenida o auto volador) por una ruta de puntos.
// cerrada = true: vuelve al primer punto dando la vuelta (circuito de los autos voladores).
// cerrada = false: al llegar al final reaparece en el inicio (tráfico que "sigue" fuera de la vista).
// Los autos de la avenida frenan si el jugador está delante de ellos.
public class MovimientoRuta : MonoBehaviour
{
    public Vector3[] ruta;
    public float velocidad = 9f;
    public bool cerrada = true;
    public bool frenarAnteJugador = false;
    public float flotar = 0f;          // amplitud del vaivén vertical (autos voladores)
    public int destinoInicial = 1;     // el generador coloca cada vehículo en un tramo distinto de la ruta

    private int destino;
    private float velocidadActual;
    private float fase;
    private Transform jugador;
    private Vector3 posBase;

    private void Start()
    {
        fase = Random.value * 10f;
        velocidadActual = velocidad;
        if (ruta != null && ruta.Length >= 2)
        {
            destino = Mathf.Clamp(destinoInicial, 1, ruta.Length - 1);
            posBase = transform.position;
            transform.rotation = Quaternion.LookRotation(Plano(ruta[destino] - posBase));
        }
    }

    private static Vector3 Plano(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v; }

    private void Update()
    {
        if (ruta == null || ruta.Length < 2) return;

        float objetivo = velocidad;
        if (frenarAnteJugador)
        {
            if (jugador == null || !jugador.gameObject.activeInHierarchy)
                jugador = Camera.main != null ? Camera.main.transform : null;
            if (jugador != null)
            {
                Vector3 local = transform.InverseTransformPoint(jugador.position);
                if (local.z > 0f && local.z < 9f && Mathf.Abs(local.x) < 1.8f) objetivo = 0f;
            }
        }
        velocidadActual = Mathf.MoveTowards(velocidadActual, objetivo, 12f * Time.deltaTime);

        Vector3 meta = ruta[destino];
        Vector3 haciaMeta = meta - posBase;
        float paso = velocidadActual * Time.deltaTime;
        if (haciaMeta.magnitude <= paso + 0.05f)
        {
            destino++;
            if (destino >= ruta.Length)
            {
                if (cerrada) destino = 0;
                else { posBase = ruta[0]; transform.position = posBase; destino = 1; return; }
            }
            return;
        }
        posBase += haciaMeta.normalized * paso;
        transform.position = posBase + Vector3.up * (Mathf.Sin(Time.time * 1.5f + fase) * flotar);
        Quaternion giro = Quaternion.LookRotation(Plano(haciaMeta));
        transform.rotation = Quaternion.Slerp(transform.rotation, giro, 4f * Time.deltaTime);
    }
}
