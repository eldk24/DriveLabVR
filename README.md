# DriveLab VR

Plataforma inmersiva de formación de conductores y pilotos. Integra los cinco ejes del curso:

| Eje | Componente |
|---|---|
| Realidad virtual | `DriveLabVR/` — proyecto Unity 2022.3 + Meta XR SDK + OpenXR (Meta XR Simulator) |
| IoT | `backend/iot` (sensor de pulso simulado) y `backend/wokwi` (ESP32) → MQTT (Mosquitto) |
| IA generativa | `backend/api/app/ia.py` — instructor / ingeniero de pista / reportes con OpenAI |
| RPA | `backend/n8n/drivelab_workflow.json` — reporte y alertas por Telegram |
| CI/CD + contenedores | `backend/docker-compose.yml` y `cicd/ci-cd.yml` (al subir a GitHub va en `.github/workflows/`) |

## Levantar el backend
```
cd backend
copy .env.example .env      (poner OPENAI_API_KEY)
docker compose up -d --build
```
- Dashboard de telemetría: http://localhost:8000
- Documentación de la API: http://localhost:8000/docs
- n8n: http://localhost:5678 → Importar `n8n/drivelab_workflow.json`, configurar la credencial de Telegram y activarlo.

## Probar el simulador
1. Abrir `DriveLabVR/DriveLabVR` en Unity 2022.3.47f1.
2. Meta XR Tools → activar **Meta XR Simulator**. Play.
3. Controles en el simulador: **B** = botón A (Escuela), **N** = botón B (Pista), **Y/H/G/J** = stick (acelera, frena, gira),
   **T** = gatillo, **M** = menú, **I** = reiniciar.
4. Regenerar la escena: menú **DriveLab VR → Generar escena completa**.

## Modelos 3D
- Auto del piloto: "Lamborghini Aventador SVJ Roadster" por VTDAT23 (Sketchfab), licencia CC-BY-4.0.
  Optimizado para VR con `herramientas/optimizar_glb.py` (1,16 M → 270 mil triángulos). Se importa con glTFast.
- Auto fantasma y autos de exhibición: Lamborghini Aventador (FBX).
