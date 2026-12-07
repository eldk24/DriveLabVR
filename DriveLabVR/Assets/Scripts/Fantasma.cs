using System.Collections.Generic;
using UnityEngine;

// Graba cada vuelta y reproduce la mejor como un auto translúcido ("fantasma").
public class Fantasma : MonoBehaviour
{
    public Transform auto;
    public GameObject modeloFantasma;
    public float muestrasPorSegundo = 20f;

    struct Muestra { public Vector3 p; public Quaternion r; }
    List<Muestra> grabando = new List<Muestra>();
    List<Muestra> mejor;
    float inicio, proxima;
    bool activo;

    void Start() { if (modeloFantasma) modeloFantasma.SetActive(false); }

    public void IniciarVuelta()
    {
        grabando = new List<Muestra>();
        inicio = Time.time; proxima = 0; activo = true;
        if (modeloFantasma) modeloFantasma.SetActive(mejor != null);
    }

    public void TerminarVuelta(bool fueMejor)
    {
        if (fueMejor && grabando.Count > 10) mejor = grabando;
    }

    public void Detener()
    {
        activo = false;
        if (modeloFantasma) modeloFantasma.SetActive(false);
    }

    void Update()
    {
        if (!activo || auto == null) return;
        float t = Time.time - inicio;
        if (t >= proxima)
        {
            grabando.Add(new Muestra { p = auto.position, r = auto.rotation });
            proxima += 1f / muestrasPorSegundo;
        }
        if (mejor != null && modeloFantasma)
        {
            float idx = t * muestrasPorSegundo;
            int i = Mathf.Clamp((int)idx, 0, mejor.Count - 1);
            int j = Mathf.Min(i + 1, mejor.Count - 1);
            float f = idx - (int)idx;
            modeloFantasma.transform.SetPositionAndRotation(
                Vector3.Lerp(mejor[i].p, mejor[j].p, f),
                Quaternion.Slerp(mejor[i].r, mejor[j].r, f));
        }
    }
}
