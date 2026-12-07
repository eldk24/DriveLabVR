using UnityEngine;

// Pantalla LED gigante: rota los anuncios cada "intervalo" segundos y ajusta la imagen al marco
// sin deformarla (bandas negras si la proporción no coincide). Transición con un breve fundido a negro.
public class PantallaGigante : MonoBehaviour
{
    public Texture2D[] anuncios;
    public Renderer imagen;          // quad de la imagen (hijo de la pantalla)
    public Vector2 tamMaximo = new Vector2(30f, 12f);
    public float intervalo = 7f;
    public int indice;

    Material mat;
    float t;

    void Start()
    {
        if (imagen == null || anuncios == null || anuncios.Length == 0) { enabled = false; return; }
        mat = imagen.material;   // instancia propia para no cambiar otras pantallas
        Mostrar(indice);
    }

    void Update()
    {
        t += Time.deltaTime;
        float fade = 0.35f;
        float resto = intervalo - t;
        float brillo = 1f;
        if (resto < fade) brillo = Mathf.Clamp01(resto / fade);
        else if (t < fade) brillo = Mathf.Clamp01(t / fade);
        mat.color = new Color(brillo, brillo, brillo, 1f);
        if (t >= intervalo) { t = 0f; indice = (indice + 1) % anuncios.Length; Mostrar(indice); }
    }

    void Mostrar(int i)
    {
        var tex = anuncios[i]; if (tex == null) return;
        mat.mainTexture = tex;
        float asp = (float)tex.width / Mathf.Max(1, tex.height);
        float w = tamMaximo.x, h = w / asp;
        if (h > tamMaximo.y) { h = tamMaximo.y; w = h * asp; }
        imagen.transform.localScale = new Vector3(w, h, 1f);
    }
}
