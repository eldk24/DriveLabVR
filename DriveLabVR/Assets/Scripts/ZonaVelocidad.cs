using UnityEngine;

public class ZonaVelocidad : MonoBehaviour
{
    public int limiteKmh = 30;
    public string nombre = "Zona escolar";

    void OnTriggerEnter(Collider o)
    {
        if (EsAuto(o)) GestorSesion.Instancia?.EntrarZona(this);
    }
    void OnTriggerExit(Collider o)
    {
        if (EsAuto(o)) GestorSesion.Instancia?.SalirZona(this);
    }
    static bool EsAuto(Collider o) => o.attachedRigidbody != null && o.attachedRigidbody.GetComponent<AutoController>() != null;
}
