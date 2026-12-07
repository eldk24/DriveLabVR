using UnityEngine;

// Semáforo con ciclo verde → ámbar → rojo. Dos semáforos con desfase opuesto controlan un cruce.
public class Semaforo : MonoBehaviour
{
    public enum Estado { Verde, Ambar, Rojo }
    public Estado estado;
    public Renderer luzVerde, luzAmbar, luzRoja;
    public float tVerde = 9f, tAmbar = 2.5f, tRojo = 11.5f;
    public float desfase;   // segundos de desplazamiento en el ciclo

    static readonly Color apagado = new Color(0.08f, 0.08f, 0.08f);
    MaterialPropertyBlock mpb;

    void Update()
    {
        float ciclo = tVerde + tAmbar + tRojo;
        float t = Mathf.Repeat(Time.time + desfase, ciclo);
        Estado nuevo = t < tVerde ? Estado.Verde : (t < tVerde + tAmbar ? Estado.Ambar : Estado.Rojo);
        if (nuevo != estado || mpb == null) { estado = nuevo; Pintar(); }
    }

    void Pintar()
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        Poner(luzVerde, estado == Estado.Verde ? new Color(0.1f, 1f, 0.25f) : apagado);
        Poner(luzAmbar, estado == Estado.Ambar ? new Color(1f, 0.7f, 0f) : apagado);
        Poner(luzRoja, estado == Estado.Rojo ? new Color(1f, 0.1f, 0.1f) : apagado);
    }

    void Poner(Renderer r, Color c)
    {
        if (r == null) return;
        r.GetPropertyBlock(mpb);
        mpb.SetColor("_Color", c);
        mpb.SetColor("_EmissionColor", c * 2f);
        r.SetPropertyBlock(mpb);
    }
}
