import os
import tempfile

os.environ["DB_PATH"] = os.path.join(tempfile.mkdtemp(), "test.db")
os.environ["MQTT_BROKER"] = "127.0.0.1"   # sin broker: la API debe funcionar igual
os.environ.pop("OPENAI_API_KEY", None)     # en CI se prueban las reglas locales

from fastapi.testclient import TestClient  # noqa: E402
from app.main import app  # noqa: E402

cliente = TestClient(app)
cliente.__enter__()   # dispara el evento startup (crea tablas)


def test_salud():
    r = cliente.get("/salud")
    assert r.status_code == 200 and r.json()["estado"] == "ok"


def test_telemetria_se_guarda():
    lectura = {"sesion_id": "T1", "modo": "pista", "velocidad_kmh": 88.5, "rpm": 6200, "vuelta": 1}
    assert cliente.post("/telemetria", json=lectura).json()["ok"]
    ultimas = cliente.get("/telemetria/ultimas", params={"sesion_id": "T1"}).json()
    assert ultimas[-1]["velocidad_kmh"] == 88.5


def test_radio_ingeniero_vuelta():
    datos = '{"vuelta":2,"tiempo_s":61.2,"es_mejor":false,"perdida_s":0.8,"sector_mas_lento":3}'
    r = cliente.post("/ia/radio", json={"modo": "pista", "evento": "vuelta", "datos": datos}).json()
    assert "sector 3" in r["mensaje"]


def test_radio_instructor_infraccion():
    datos = '{"infraccion":"Pasó la luz roja","limite_kmh":50}'
    r = cliente.post("/ia/radio", json={"modo": "escuela", "evento": "infraccion", "datos": datos}).json()
    assert "luz roja" in r["mensaje"]


def test_sesion_y_ranking():
    s = {"sesion_id": "P1", "alumno": "Ana", "modo": "pista", "mejor_vuelta_s": 58.3, "tiempos_vuelta": [60.1, 58.3]}
    assert cliente.post("/sesiones", json=s).json()["ok"]
    assert cliente.get("/ranking").json()[0]["alumno"] == "Ana"
    rep = cliente.post("/ia/reporte", json=s).json()["reporte"]
    assert "58.300" in rep


def test_dashboard():
    assert "DriveLab" in cliente.get("/").text
