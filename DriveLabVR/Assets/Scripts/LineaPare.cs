using UnityEngine;

public class LineaPare : MonoBehaviour
{
    public Semaforo semaforo;
    public Vector3 direccionEntrada = Vector3.forward;   // sentido en el que se acerca el auto

    void OnTriggerEnter(Collider o)
    {
        var rb = o.attachedRigidbody;
        if (rb == null || rb.GetComponent<AutoController>() == null) return;
        if (Vector3.Dot(rb.velocity, direccionEntrada) <= 0.5f) return;   // va en otro sentido
        if (semaforo != null && semaforo.estado == Semaforo.Estado.Rojo)
            GestorSesion.Instancia?.RegistrarInfraccion("Pasó la luz roja", 4);
    }
}
