using UnityEngine;

// Minimapa del HUD (arriba a la derecha, como en los simuladores): un punto marca al auto
// sobre el dibujo de la pista o de la ciudad según el modo.
public class MiniMapa : MonoBehaviour
{
    public Transform auto;
    public Transform punto;
    public Renderer fondo;
    public Texture2D mapaPista, mapaEscuela;
    public Vector4 limitesPista, limitesEscuela;   // minX, minZ, maxX, maxZ en el mundo
    public Vector2 tamano = new Vector2(0.6f, 0.6f);

    GestorSesion.Modo ultimo = (GestorSesion.Modo)(-1);

    void LateUpdate()
    {
        var g = GestorSesion.Instancia;
        if (g == null || auto == null) return;
        bool pista = g.modo == GestorSesion.Modo.Pista || (g.modo == GestorSesion.Modo.Resultados && auto.position.x > 300f);
        bool visible = g.modo != GestorSesion.Modo.Menu;
        if (fondo) fondo.gameObject.SetActive(visible);
        if (punto) punto.gameObject.SetActive(visible);
        if (!visible) return;
        if (g.modo != ultimo && fondo != null)
        {
            ultimo = g.modo;
            fondo.material.mainTexture = pista ? mapaPista : mapaEscuela;
        }
        Vector4 l = pista ? limitesPista : limitesEscuela;
        float u = Mathf.InverseLerp(l.x, l.z, auto.position.x);
        float v = Mathf.InverseLerp(l.y, l.w, auto.position.z);
        punto.localPosition = new Vector3((u - 0.5f) * tamano.x, (v - 0.5f) * tamano.y, -0.01f);
    }
}
