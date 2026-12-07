using UnityEngine;

// Desplaza la textura (pantalla LED de la Esfera) o alterna anuncios en una valla.
public class TexturaAnimada : MonoBehaviour
{
    public Vector2 velocidad = new Vector2(0.02f, 0f);
    public Texture[] anuncios;
    public float cadaSegundos = 6f;
    Renderer r; int idx; float proximo;

    void Start() { r = GetComponent<Renderer>(); proximo = Time.time + cadaSegundos + Random.value * 3f; }

    void Update()
    {
        if (r == null) return;
        if (velocidad != Vector2.zero) r.material.mainTextureOffset += velocidad * Time.deltaTime;
        if (anuncios != null && anuncios.Length > 1 && Time.time > proximo)
        {
            idx = (idx + 1) % anuncios.Length; r.material.mainTexture = anuncios[idx]; proximo = Time.time + cadaSegundos;
        }
    }
}
