using UnityEngine;

// Copia el texto de otro TextMesh (velocímetro pequeño del tablero).
public class EspejoTexto : MonoBehaviour
{
    public TextMesh origen;
    TextMesh propio;

    void Awake() { propio = GetComponent<TextMesh>(); }

    void LateUpdate()
    {
        if (origen != null && propio != null) propio.text = origen.text + " km/h";
    }
}
