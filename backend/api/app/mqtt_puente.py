"""Puente MQTT: escucha los sensores IoT (pulso del conductor, volante ESP32) y publica la telemetría."""
import json
import os
import time

import paho.mqtt.client as mqtt

BROKER = os.getenv("MQTT_BROKER", "mosquitto")
PUERTO = int(os.getenv("MQTT_PORT", "1883"))
TEMA_SENSORES = os.getenv("MQTT_TEMA_SENSORES", "drivelab/piloto/#")

_cliente = None
_conectado = False
_ultimo = {}   # tema -> (valor, hora)


def _al_conectar(c, userdata, flags, rc, properties=None):
    global _conectado
    _conectado = rc == 0
    c.subscribe(TEMA_SENSORES)


def _al_desconectar(*_):
    global _conectado
    _conectado = False


def _al_mensaje(c, userdata, msg):
    try:
        valor = json.loads(msg.payload.decode())
    except Exception:
        valor = msg.payload.decode()
    _ultimo[msg.topic] = (valor, time.time())


def escuchar():
    global _cliente
    _cliente = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id="drivelab-api")
    _cliente.on_connect = _al_conectar
    _cliente.on_disconnect = _al_desconectar
    _cliente.on_message = _al_mensaje
    while True:
        try:
            _cliente.connect(BROKER, PUERTO, 30)
            _cliente.loop_forever()
        except Exception as e:
            print("MQTT no disponible, reintentando:", e)
            time.sleep(5)


def publicar(tema: str, datos: dict):
    if _cliente is not None and _conectado:
        _cliente.publish(tema, json.dumps(datos), qos=0)


def ultimo_pulso():
    v = _ultimo.get("drivelab/piloto/pulso")
    if not v or time.time() - v[1] > 10:
        return None
    dato = v[0]
    return float(dato.get("bpm")) if isinstance(dato, dict) else float(dato)


def estado():
    return "conectado" if _conectado else "desconectado"


def resumen():
    return {t: {"valor": v, "hace_s": round(time.time() - h, 1)} for t, (v, h) in _ultimo.items()}
