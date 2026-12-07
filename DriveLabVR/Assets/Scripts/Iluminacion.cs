using UnityEngine;

// Día para la Escuela de manejo y noche (estilo GP de Las Vegas) para el menú y la pista.
public class Iluminacion : MonoBehaviour
{
    public Light sol;
    public Light[] faros;   // faros del auto y luz de cabina: solo de noche
    public Material cieloDia, cieloNoche;
    bool? noche;

    public void Aplicar(bool deNoche)
    {
        if (noche == deNoche) return;
        noche = deNoche;
        if (deNoche)
        {
            RenderSettings.skybox = cieloNoche;
            sol.intensity = 0.5f; sol.color = new Color(0.68f, 0.74f, 1f); sol.transform.rotation = Quaternion.Euler(42f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            // Más claro que una noche real: la ciudad iluminada deja ver la pista y el interior del auto
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.33f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.26f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.2f);
            RenderSettings.fogColor = new Color(0.07f, 0.05f, 0.14f);
            RenderSettings.fogStartDistance = 160f; RenderSettings.fogEndDistance = 520f;
        }
        else
        {
            RenderSettings.skybox = cieloDia;
            sol.intensity = 1.15f; sol.color = new Color(1f, 0.96f, 0.88f); sol.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.52f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.3f, 0.25f);
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.92f);
            RenderSettings.fogStartDistance = 140f; RenderSettings.fogEndDistance = 420f;
        }
        if (faros != null) foreach (var f in faros) if (f != null) f.enabled = deNoche;
        DynamicGI.UpdateEnvironment();
    }
}
