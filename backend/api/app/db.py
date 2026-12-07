"""Persistencia en SQLite (archivo montado como volumen de Docker)."""
import json
import os
import sqlite3
import threading
import time

RUTA = os.getenv("DB_PATH", "/data/drivelab.db")
_candado = threading.Lock()


def _con():
    os.makedirs(os.path.dirname(RUTA) or ".", exist_ok=True)
    c = sqlite3.connect(RUTA, check_same_thread=False)
    c.row_factory = sqlite3.Row
    return c


def crear_tablas():
    with _candado, _con() as c:
        c.executescript(
            """
            CREATE TABLE IF NOT EXISTS lecturas (
                id INTEGER PRIMARY KEY AUTOINCREMENT, recibido REAL, sesion_id TEXT, modo TEXT,
                velocidad_kmh REAL, rpm REAL, acelerador REAL, freno REAL, volante REAL,
                marcha INTEGER, vuelta INTEGER, limite_kmh INTEGER, x REAL, z REAL, pulso_bpm REAL);
            CREATE INDEX IF NOT EXISTS ix_lect_sesion ON lecturas(sesion_id);
            CREATE TABLE IF NOT EXISTS sesiones (
                sesion_id TEXT PRIMARY KEY, recibido REAL, alumno TEXT, modo TEXT, nota INTEGER,
                aprobado INTEGER, mejor_vuelta_s REAL, velocidad_max_kmh REAL, pulso_promedio REAL, json TEXT);
            CREATE TABLE IF NOT EXISTS mensajes_ia (
                id INTEGER PRIMARY KEY AUTOINCREMENT, recibido REAL, sesion_id TEXT, modo TEXT, evento TEXT, mensaje TEXT);
            """
        )


def guardar_lectura(d: dict):
    campos = ["sesion_id", "modo", "velocidad_kmh", "rpm", "acelerador", "freno", "volante",
              "marcha", "vuelta", "limite_kmh", "x", "z", "pulso_bpm"]
    with _candado, _con() as c:
        c.execute(
            f"INSERT INTO lecturas (recibido,{','.join(campos)}) VALUES (?{',?' * len(campos)})",
            [time.time()] + [d.get(k) for k in campos],
        )


def ultimas_lecturas(sesion_id: str, limite: int):
    with _con() as c:
        if sesion_id:
            filas = c.execute("SELECT * FROM lecturas WHERE sesion_id=? ORDER BY id DESC LIMIT ?", (sesion_id, limite))
        else:
            filas = c.execute("SELECT * FROM lecturas ORDER BY id DESC LIMIT ?", (limite,))
        return [dict(f) for f in filas][::-1]


def pulso_promedio(sesion_id: str):
    with _con() as c:
        f = c.execute("SELECT AVG(pulso_bpm) p FROM lecturas WHERE sesion_id=? AND pulso_bpm IS NOT NULL", (sesion_id,)).fetchone()
        return round(f["p"], 1) if f and f["p"] else None


def guardar_sesion(r: dict):
    with _candado, _con() as c:
        c.execute(
            "INSERT OR REPLACE INTO sesiones VALUES (?,?,?,?,?,?,?,?,?,?)",
            (r.get("sesion_id"), time.time(), r.get("alumno"), r.get("modo"), r.get("nota"),
             1 if r.get("aprobado") else 0, r.get("mejor_vuelta_s"), r.get("velocidad_max_kmh"),
             r.get("pulso_promedio"), json.dumps(r, ensure_ascii=False)),
        )


def listar_sesiones(limite: int):
    with _con() as c:
        filas = c.execute("SELECT json FROM sesiones ORDER BY recibido DESC LIMIT ?", (limite,))
        return [json.loads(f["json"]) for f in filas]


def ranking():
    with _con() as c:
        filas = c.execute(
            "SELECT alumno, MIN(mejor_vuelta_s) mejor FROM sesiones WHERE modo='pista' AND mejor_vuelta_s > 0 "
            "GROUP BY alumno ORDER BY mejor LIMIT 10")
        return [dict(f) for f in filas]


def guardar_mensaje(sesion_id, modo, evento, mensaje):
    with _candado, _con() as c:
        c.execute("INSERT INTO mensajes_ia (recibido,sesion_id,modo,evento,mensaje) VALUES (?,?,?,?,?)",
                  (time.time(), sesion_id, modo, evento, mensaje))
