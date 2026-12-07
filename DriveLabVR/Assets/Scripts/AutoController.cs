using UnityEngine;

// Física y control del auto. Lee teclado y controles Meta Quest (OVRInput).
[RequireComponent(typeof(Rigidbody))]
public class AutoController : MonoBehaviour
{
    [Header("Ruedas (FL, FR, RL, RR)")]
    public WheelCollider[] ruedas = new WheelCollider[4];
    public Transform[] ruedasVisuales = new Transform[4];
    public Transform volanteVisual;
    public Quaternion volanteBase = Quaternion.Euler(-60f, 0f, 0f);
    public Vector3 volanteEje = Vector3.up;
    public float volanteGrados = 120f;
    public bool ruedasCilindro = true;     // false cuando las ruedas son del modelo 3D

    [Header("Motor")]
    public float torqueMaximo = 900f;
    public float frenoMaximo = 3000f;
    public float anguloGiroMax = 30f;
    public float velocidadMaxKmh = 120f;

    [Header("Estado (solo lectura)")]
    public float velocidadKmh;
    public float acelerador;
    public float freno;
    public float reversa;
    public float volante;
    public int marcha = 1;
    public float rpm;
    public bool controlHabilitado = true;

    Rigidbody rb;
    public System.Action<Collision> AlChocar;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = new Vector3(0f, -0.35f, 0.1f);
    }

    void Update()
    {
        float th = 0f, br = 0f, st = 0f, rv = 0f;
        if (controlHabilitado)
        {
            // Teclado: W avanza, S frena, A izquierda, D derecha, E retrocede (funciona aunque el simulador tenga el foco)
            if (EntradaTeclado.Mantener(KeyCode.W)) th = 1f;
            if (EntradaTeclado.Mantener(KeyCode.S) || EntradaTeclado.Mantener(KeyCode.Space)) br = 1f;
            if (EntradaTeclado.Mantener(KeyCode.E)) rv = 1f;
            if (EntradaTeclado.Mantener(KeyCode.A)) st -= 1f;
            if (EntradaTeclado.Mantener(KeyCode.D)) st += 1f;

            // Controles VR: gatillo derecho acelera, gatillo izquierdo frena, stick izquierdo gira (abajo = retroceso)
            Vector2 stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            th = Mathf.Max(th, OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger), Mathf.Max(0f, stick.y));
            br = Mathf.Max(br, OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger));
            rv = Mathf.Max(rv, Mathf.Max(0f, -stick.y));
            if (Mathf.Abs(stick.x) > 0.1f) st = stick.x;

            // Mando de PC (Xbox / XInput): RT acelera, LT frena, B reversa, stick izquierdo gira
            if (Mando.Conectado)
            {
                th = Mathf.Max(th, Mando.GatilloDer);
                br = Mathf.Max(br, Mando.GatilloIzq);
                if (Mando.Mantener(Mando.Boton.B)) rv = 1f;
                float sx = Mando.StickIzqX;
                if (Mathf.Abs(sx) > 0.01f) st = Mathf.Sign(sx) * sx * sx;   // curva cuadrática: más precisión cerca del centro
            }
        }
        reversa = rv;
        acelerador = Mathf.MoveTowards(acelerador, th, Time.deltaTime * 3f);
        freno = br;
        volante = Mathf.MoveTowards(volante, st, Time.deltaTime * 2.5f);
        if (volanteVisual != null) volanteVisual.localRotation = volanteBase * Quaternion.AngleAxis(volante * volanteGrados, volanteEje);
    }

    void FixedUpdate()
    {
        velocidadKmh = rb.velocity.magnitude * 3.6f;
        float avance = Vector3.Dot(rb.velocity, transform.forward);

        // S frena; E acelera en reversa (si el auto aún avanza, E primero frena)
        float motor = acelerador * torqueMaximo;
        float frenar = freno * frenoMaximo;
        if (reversa > 0.05f && acelerador < 0.05f)
        {
            if (avance > 1.5f) frenar = Mathf.Max(frenar, reversa * frenoMaximo);
            else if (freno < 0.05f) motor = -reversa * torqueMaximo * 0.45f;
        }
        if (avance < -0.5f && velocidadKmh > 25f && motor < 0) motor = 0f;   // reversa limitada a ~25 km/h
        if (velocidadKmh > velocidadMaxKmh && motor > 0) motor = 0f;

        float giro = volante * Mathf.Lerp(anguloGiroMax, anguloGiroMax * 0.3f, velocidadKmh / 160f);
        for (int i = 0; i < 4; i++)
        {
            var w = ruedas[i];
            if (w == null) continue;
            if (i < 2) w.steerAngle = giro;
            else w.motorTorque = motor;
            w.brakeTorque = frenar + (acelerador < 0.05f && freno < 0.05f && reversa < 0.05f ? 40f : 0f);
            if (ruedasVisuales[i] != null)
            {
                w.GetWorldPose(out Vector3 p, out Quaternion q);
                ruedasVisuales[i].position = p;
                ruedasVisuales[i].rotation = ruedasCilindro ? q * Quaternion.Euler(0, 0, 90) : q;
            }
        }
        // Carga aerodinámica simple para estabilidad
        rb.AddForce(-transform.up * velocidadKmh * 8f);

        // Marcha y RPM simuladas (para telemetría y tablero)
        float[] cambios = { 0, 20, 40, 65, 90, 115 };
        marcha = 1;
        for (int i = 1; i < cambios.Length; i++) if (velocidadKmh > cambios[i]) marcha = i + 1;
        float lo = cambios[Mathf.Min(marcha - 1, cambios.Length - 1)];
        float hi = marcha < cambios.Length ? cambios[marcha] : velocidadMaxKmh;
        rpm = Mathf.Lerp(1500f, 7500f, Mathf.InverseLerp(lo, hi, velocidadKmh)) * (avance < -0.5f ? 0.6f : 1f);
        if (velocidadKmh < 1f) rpm = 900f + acelerador * 2000f;
    }

    void OnCollisionEnter(Collision c)
    {
        if (c.relativeVelocity.magnitude > 2f) AlChocar?.Invoke(c);
    }

    public void Teletransportar(Vector3 pos, Quaternion rot)
    {
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = pos;
        rb.rotation = rot;
        transform.SetPositionAndRotation(pos, rot);
        acelerador = 0; volante = 0;
        foreach (var w in ruedas) if (w != null) { w.motorTorque = 0; w.brakeTorque = frenoMaximo; }
    }

    public float VelocidadMs => rb != null ? rb.velocity.magnitude : 0f;
}
