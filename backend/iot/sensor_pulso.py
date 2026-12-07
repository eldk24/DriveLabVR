"""Simulador del sensor IoT de pulso (wearable del conductor).

Publica por MQTT el ritmo cardiaco cada segundo en drivelab/piloto/pulso. El pulso sube con la
velocidad y las frenadas fuertes que llegan por drivelab/auto/telemetria, como haría un sensor real.
En el prototipo físico este rol lo cumple un ESP32 (ver carpeta wokwi/).
"""
import json
import os
import random
import time

import paho.mqtt.client as mqtt

BROKER = os.getenv("MQTT_BROKER", "mosquitto")
estado = {"vel": 0.0, "freno": 0.0, "bpm": 72.0}


def al_mensaje(c, u, msg):
    try:
        d = json.loads(msg.payload)
        estado["vel"] = float(d.get("velocidad_kmh", 0))
        estado["freno"] = float(d.get("freno", 0))
    except Exception:
        pass


cli = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id="sensor-pulso")
cli.on_message = al_mensaje
while True:
    try:
        cli.connect(BROKER, 1883, 30)
        break
    except Exception as e:
        print("Esperando broker MQTT...", e)
        time.sleep(3)
cli.subscribe("drivelab/auto/telemetria")
cli.loop_start()

while True:
    objetivo = 72 + estado["vel"] * 0.45 + estado["freno"] * 18
    estado["bpm"] += (objetivo - estado["bpm"]) * 0.25 + random.uniform(-1.5, 1.5)
    dato = {"bpm": round(estado["bpm"], 1), "sensor": "pulso-simulado", "ts": time.time()}
    cli.publish("drivelab/piloto/pulso", json.dumps(dato))
    time.sleep(1)
