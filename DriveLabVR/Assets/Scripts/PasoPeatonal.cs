using UnityEngine;

public class PasoPeatonal : MonoBehaviour
{
    public Peaton peaton;

    void OnTriggerEnter(Collider o)
    {
        var rb = o.attachedRigidbody;
        if (rb == null || rb.GetComponent<AutoController>() == null) return;
        if (peaton != null && peaton.Cruzando)
            GestorSesion.Instancia?.RegistrarInfraccion("No cedió el paso al peatón", 4);
    }
}
