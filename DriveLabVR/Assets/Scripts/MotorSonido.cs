using UnityEngine;

// Sonido del motor: el tono sigue a las RPM y el volumen al acelerador.
[RequireComponent(typeof(AudioSource))]
public class MotorSonido : MonoBehaviour
{
    public AutoController auto;
    public float tonoMin = 0.55f, tonoMax = 2.1f;
    AudioSource fuente;

    void Start()
    {
        fuente = GetComponent<AudioSource>();
        fuente.loop = true; fuente.spatialBlend = 0f; fuente.playOnAwake = true;
        if (!fuente.isPlaying) fuente.Play();
    }

    void Update()
    {
        if (auto == null) return;
        float r = Mathf.InverseLerp(800f, 8000f, auto.rpm);
        fuente.pitch = Mathf.Lerp(fuente.pitch, Mathf.Lerp(tonoMin, tonoMax, r), Time.deltaTime * 8f);
        fuente.volume = Mathf.Lerp(fuente.volume, 0.25f + 0.55f * auto.acelerador + 0.2f * r, Time.deltaTime * 6f);
    }
}
