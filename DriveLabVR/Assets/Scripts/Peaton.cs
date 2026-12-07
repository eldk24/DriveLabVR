using UnityEngine;

// Peatón que cruza la pista por el paso de cebra cada cierto tiempo.
public class Peaton : MonoBehaviour
{
    public Vector3 puntoA, puntoB;      // extremos del cruce (mundo)
    public float velocidad = 1.4f;
    public float espera = 7f;

    public bool Cruzando { get; private set; }
    float reloj;
    bool haciaB = true;
    Transform piernaI, piernaD;

    void Start()
    {
        transform.position = puntoA;
        reloj = espera * 0.5f;
        piernaI = transform.Find("PiernaI");
        piernaD = transform.Find("PiernaD");
    }

    void Update()
    {
        if (!Cruzando)
        {
            reloj -= Time.deltaTime;
            if (reloj <= 0) Cruzando = true;
            return;
        }
        Vector3 destino = haciaB ? puntoB : puntoA;
        Vector3 dir = destino - transform.position; dir.y = 0;
        if (dir.magnitude < 0.05f)
        {
            Cruzando = false; haciaB = !haciaB; reloj = espera;
            return;
        }
        transform.rotation = Quaternion.LookRotation(dir);
        transform.position = Vector3.MoveTowards(transform.position, destino, velocidad * Time.deltaTime);
        float a = Mathf.Sin(Time.time * 7f) * 25f;
        if (piernaI) piernaI.localRotation = Quaternion.Euler(a, 0, 0);
        if (piernaD) piernaD.localRotation = Quaternion.Euler(-a, 0, 0);
    }

    void OnCollisionEnter(Collision c)
    {
        if (c.rigidbody != null && c.rigidbody.GetComponent<AutoController>() != null)
            GestorSesion.Instancia?.RegistrarInfraccion("Atropelló a un peatón", 10);
    }
}
