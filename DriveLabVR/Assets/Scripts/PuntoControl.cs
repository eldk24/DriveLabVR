using UnityEngine;

public class PuntoControl : MonoBehaviour
{
    public enum Tipo { RutaEscuela, SectorPista }
    public Tipo tipo;
    public int indice;   // orden en la ruta o número de sector (0 = meta)

    void OnTriggerEnter(Collider o)
    {
        if (o.attachedRigidbody != null && o.attachedRigidbody.GetComponent<AutoController>() != null)
            GestorSesion.Instancia?.CruzoPunto(this);
    }
}
