"""API de DriveLab VR.

Recibe la telemetría del simulador (Unity) y de los sensores IoT (MQTT), guarda las sesiones,
genera los mensajes del instructor / ingeniero de pista con la API de OpenAI y avisa a n8n
cuando termina una sesión para que automatice el reporte.
"""
import json
import os
import threading
import time
from pathlib import Path

import httpx
from fastapi import FastAPI
from fastapi.responses import FileResponse, HTMLResponse
from pydantic import BaseModel

from . import db, ia, mqtt_puente

app = FastAPI(title="DriveLab VR API", version="1.0.0")
N8N_WEBHOOK_URL = os.getenv("N8N_WEBHOOK_URL", "")
ESTATICO = Path(__file__).parent / "static"


class Lectura(BaseModel):
    sesion_id: str = ""
    modo: str = ""
    fuente: str = "unity"
    t: float = 0
    velocidad_kmh: float = 0
    rpm: float = 0
    acelerador: float = 0
    freno: float = 0
    volante: float = 0
    x: float = 0
    z: float = 0
    marcha: int = 0
    vuelta: int = 0
    limite_kmh: int = 0


class PedidoRadio(BaseModel):
    sesion_id: str = ""
    modo: str = "pista"
    evento: str = ""
    datos: str = "{}"


@app.on_event("startup")
def iniciar():
    db.crear_tablas()
    threading.Thread(target=mqtt_puente.escuchar, daemon=True).start()


@app.get("/salud")
def salud():
    return {"estado": "ok", "mqtt": mqtt_puente.estado(), "ia": ia.modo_ia(), "hora": time.time()}


# ---------------------------------------------------------------- Telemetría
@app.post("/telemetria")
def recibir_telemetria(l: Lectura):
    datos = l.model_dump()
    datos["pulso_bpm"] = mqtt_puente.ultimo_pulso()
    db.guardar_lectura(datos)
    mqtt_puente.publicar("drivelab/auto/telemetria", datos)
    return {"ok": True}


@app.get("/telemetria/ultimas")
def ultimas(sesion_id: str = "", limite: int = 120):
    return db.ultimas_lecturas(sesion_id, limite)


@app.get("/iot/estado")
def estado_iot():
    return mqtt_puente.resumen()


# ---------------------------------------------------------------- Sesiones
@app.post("/sesiones")
def guardar_sesion(resultado: dict):
    resultado["pulso_promedio"] = db.pulso_promedio(resultado.get("sesion_id", ""))
    db.guardar_sesion(resultado)
    if N8N_WEBHOOK_URL:
        threading.Thread(target=_avisar_n8n, args=(resultado,), daemon=True).start()
    return {"ok": True}


def _avisar_n8n(resultado: dict):
    try:
        httpx.post(N8N_WEBHOOK_URL, json=resultado, timeout=10)
    except Exception as e:  # n8n apagado no debe romper la API
        print("n8n no disponible:", e)


@app.get("/sesiones")
def listar_sesiones(limite: int = 30):
    return db.listar_sesiones(limite)


@app.get("/ranking")
def ranking():
    return db.ranking()


# ---------------------------------------------------------------- IA
@app.post("/ia/radio")
def radio(p: PedidoRadio):
    try:
        datos = json.loads(p.datos or "{}")
    except json.JSONDecodeError:
        datos = {}
    datos["pulso_bpm"] = mqtt_puente.ultimo_pulso()
    mensaje = ia.mensaje_radio(p.modo, p.evento, datos)
    db.guardar_mensaje(p.sesion_id, p.modo, p.evento, mensaje)
    return {"mensaje": mensaje}


@app.post("/ia/reporte")
def reporte(resultado: dict):
    """Lo llama n8n: devuelve el reporte escrito por la IA listo para enviar."""
    return {"reporte": ia.reporte_sesion(resultado)}


# ---------------------------------------------------------------- Telegram (bot del instructor)
# El token vive solo en backend/.env (TELEGRAM_BOT_TOKEN). n8n no lo necesita: llama a /telegram/enviar.
# Si TELEGRAM_CHAT_ID está vacío, se detecta solo con el último chat que le escribió /start al bot.
TG_TOKEN = os.getenv("TELEGRAM_BOT_TOKEN", "").strip()
TG_ARCHIVO_CHAT = Path(os.getenv("DATA_DIR", "/data")) / "telegram_chat_id.txt"


def _tg(metodo: str, **datos):
    r = httpx.post(f"https://api.telegram.org/bot{TG_TOKEN}/{metodo}", json=datos, timeout=15)
    return r.json()


def _tg_chat_id() -> str:
    chat = os.getenv("TELEGRAM_CHAT_ID", "").strip()
    if chat:
        return chat
    if TG_ARCHIVO_CHAT.exists():
        return TG_ARCHIVO_CHAT.read_text().strip()
    for u in reversed(_tg("getUpdates").get("result", [])):
        m = u.get("message") or u.get("my_chat_member") or {}
        c = (m.get("chat") or {}).get("id")
        if c:
            TG_ARCHIVO_CHAT.parent.mkdir(parents=True, exist_ok=True)
            TG_ARCHIVO_CHAT.write_text(str(c))
            return str(c)
    return ""


class MensajeTelegram(BaseModel):
    texto: str


@app.get("/telegram/estado")
def telegram_estado():
    if not TG_TOKEN:
        return {"configurado": False, "detalle": "Falta TELEGRAM_BOT_TOKEN en backend/.env"}
    yo = _tg("getMe").get("result", {})
    chat = _tg_chat_id()
    return {"configurado": bool(chat), "bot": "@" + yo.get("username", "?"), "chat_detectado": bool(chat),
            "detalle": "Listo" if chat else "Escríbele /start al bot desde Telegram"}


@app.post("/telegram/enviar")
def telegram_enviar(m: MensajeTelegram):
    if not TG_TOKEN:
        return {"enviado": False, "detalle": "Falta TELEGRAM_BOT_TOKEN"}
    chat = _tg_chat_id()
    if not chat:
        return {"enviado": False, "detalle": "Nadie le escribió /start al bot todavía"}
    # La IA escribe en Markdown (**negrita**): se convierte a HTML, que Telegram muestra en negrita
    import html, re
    texto = html.escape(m.texto[:4000], quote=False)
    texto = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", texto)
    texto = re.sub(r"(?m)^\s*[\*\-] ", "• ", texto)
    r = _tg("sendMessage", chat_id=chat, text=texto, parse_mode="HTML")
    if not r.get("ok"):
        r = _tg("sendMessage", chat_id=chat, text=m.texto[:4000])
    return {"enviado": bool(r.get("ok")), "detalle": r.get("description", "ok")}


# ---------------------------------------------------------------- Dashboard web
@app.get("/", response_class=HTMLResponse)
def dashboard():
    return FileResponse(ESTATICO / "dashboard.html")
