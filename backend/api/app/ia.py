"""IA generativa (OpenAI o Gemini con la misma API) con prompts diseñados para cada rol.

- Instructor de manejo (modo escuela): corrige infracciones y evalúa el simulacro de examen.
- Ingeniero de pista (modo pista): analiza tiempos por sector y da indicaciones cortas por radio.
- Redactor de reportes (n8n): convierte el resultado de la sesión en un informe para alumno/entrenador.
Si no hay OPENAI_API_KEY, responde con reglas locales para que la demo funcione sin internet.
"""
import json
import os

from openai import OpenAI

# Proveedor: OpenAI (clave "sk-...") o Google Gemini mediante su endpoint compatible con la API de OpenAI
# (GEMINI_API_KEY, o una clave de Google puesta en OPENAI_API_KEY). El código y los prompts son los mismos.
GEMINI_URL = "https://generativelanguage.googleapis.com/v1beta/openai/"
_clave_gemini = os.getenv("GEMINI_API_KEY", "").strip()
_clave = os.getenv("OPENAI_API_KEY", "").strip()
if not _clave_gemini and _clave and not _clave.startswith("sk-"):
    _clave_gemini, _clave = _clave, ""
if _clave_gemini:
    PROVEEDOR = "gemini"
    _modelos = [m for m in [os.getenv("GEMINI_MODEL", ""), "gemini-flash-latest", "gemini-2.5-flash", "gemini-flash-lite-latest", "gemini-2.0-flash"] if m]
    _cliente = OpenAI(api_key=_clave_gemini, base_url=GEMINI_URL)
elif _clave:
    PROVEEDOR = "openai"
    _modelos = [os.getenv("OPENAI_MODEL", "gpt-4o-mini")]
    _cliente = OpenAI(api_key=_clave)
else:
    PROVEEDOR, _modelos, _cliente = "ninguno", [], None
MODELO = _modelos[0] if _modelos else ""

ROLES = {
    "escuela": (
        "Eres el instructor de una escuela de manejo en Lima, Perú, que evalúa a un alumno dentro de un "
        "simulador de realidad virtual antes de su examen de brevete. Hablas en español peruano, claro y amable "
        "pero firme. Te basas solo en los datos JSON que recibes (infracciones, velocidad, límite, pulso del "
        "conductor). Citas la norma de tránsito cuando aplica (respetar semáforos, ceder el paso al peatón, "
        "límite de 30 km/h en zona escolar y 50 km/h en calles urbanas). Nunca inventas datos."
    ),
    "pista": (
        "Eres el ingeniero de pista de una academia de automovilismo y hablas con el piloto por radio "
        "durante una sesión en un simulador VR. Hablas en español, con frases cortas y técnicas como en la "
        "radio de F1. Te basas solo en la telemetría JSON (tiempo de vuelta, tiempos por sector, sector más "
        "lento, velocidad máxima, contactos con el muro y pulso del piloto). Nunca inventas datos."
    ),
}

INSTRUCCIONES = {
    "infraccion": "Corrige la infracción en máximo 22 palabras: qué hizo mal y qué debe hacer.",
    "inicio_escuela": "Da la bienvenida al simulacro en máximo 20 palabras y recuerda una regla clave.",
    "fin_escuela": "Da la nota final y la conclusión (aprobado o no) y el principal punto a mejorar, máximo 35 palabras.",
    "inicio_pista": "Haz el radio check e indica el objetivo de la sesión en máximo 18 palabras.",
    "vuelta": "Comenta la vuelta en máximo 22 palabras: tiempo, si mejoró, en qué sector pierde tiempo y un consejo concreto. "
              "Si el pulso es mayor a 140 bpm, pide calma.",
    "fin_pista": "Cierra la sesión en máximo 35 palabras: mejor vuelta, consistencia y un objetivo para la próxima.",
}


def modo_ia():
    return f"{PROVEEDOR}:{MODELO}" if _cliente else "reglas-locales"


def _chat(sistema: str, usuario: str, max_tokens: int = 120) -> str:
    """Prueba los modelos en orden; el primero que responde queda fijo para las siguientes llamadas."""
    global MODELO
    error = None
    for m in [MODELO] + [x for x in _modelos if x != MODELO]:
        try:
            args = dict(model=m, temperature=0.4,
                        messages=[{"role": "system", "content": sistema}, {"role": "user", "content": usuario}])
            if PROVEEDOR == "gemini":
                # Gemini "piensa" antes de responder y esos tokens cuentan en el límite: se le da margen
                # y se le pide razonamiento bajo (los prompts ya limitan la respuesta a pocas palabras).
                args["max_tokens"] = 2048
                try:
                    r = _cliente.chat.completions.create(reasoning_effort="low", **args)
                except Exception:
                    r = _cliente.chat.completions.create(**args)
            else:
                r = _cliente.chat.completions.create(max_tokens=max_tokens, **args)
            texto = (r.choices[0].message.content or "").strip()
            if texto:
                MODELO = m
                return texto
        except Exception as e:
            error = e
            print(f"IA ({PROVEEDOR}) falló con {m}:", str(e)[:200])
    raise RuntimeError(f"Ningún modelo respondió: {error}")


def mensaje_radio(modo: str, evento: str, datos: dict) -> str:
    modo = modo if modo in ROLES else "pista"
    tarea = INSTRUCCIONES.get(evento, "Responde en máximo 20 palabras.")
    if _cliente:
        try:
            return _chat(ROLES[modo], f"Evento: {evento}\nDatos: {json.dumps(datos, ensure_ascii=False)}\nTarea: {tarea}")
        except Exception as e:
            print("OpenAI falló, uso reglas locales:", e)
    return _reglas(modo, evento, datos)


def reporte_sesion(r: dict) -> str:
    modo = r.get("modo", "pista")
    tarea = (
        "Redacta un reporte breve (máximo 120 palabras) para enviar por correo/Telegram al alumno y a su "
        "instructor. Incluye: resumen del resultado, 2 fortalezas, 2 puntos de mejora concretos y una "
        "recomendación para la próxima sesión. Usa viñetas con guiones."
    )
    if _cliente:
        try:
            return _chat(ROLES.get(modo, ROLES["pista"]), f"Resultado de la sesión: {json.dumps(r, ensure_ascii=False)}\nTarea: {tarea}", 350)
        except Exception as e:
            print("OpenAI falló en reporte:", e)
    if modo == "escuela":
        estado = "APROBADO" if r.get("aprobado") else "DESAPROBADO"
        faltas = r.get("infracciones") or []
        return (f"Simulacro de manejo de {r.get('alumno')}: nota {r.get('nota')}/20 ({estado}).\n"
                f"- Infracciones: {len(faltas)}\n" + "".join(f"- {f}\n" for f in faltas[:5]) +
                "- Recomendación: repetir la ruta respetando límites y semáforos.")
    vueltas = r.get("tiempos_vuelta") or []
    return (f"Sesión de pista de {r.get('alumno')}: {len(vueltas)} vueltas, mejor vuelta {r.get('mejor_vuelta_s', 0):.3f} s.\n"
            f"- Velocidad máxima: {r.get('velocidad_max_kmh', 0):.0f} km/h\n- Contactos con el muro: {r.get('contactos_muro', 0)}\n"
            "- Recomendación: trabajar el sector más lento y la consistencia entre vueltas.")


def _reglas(modo: str, evento: str, d: dict) -> str:
    if modo == "escuela":
        if evento == "infraccion":
            return f"{d.get('infraccion', 'Falta')}. Recuerda: el límite aquí es {d.get('limite_kmh', 50)} km/h y la prioridad es del peatón."
        if evento == "fin_escuela":
            return f"Nota {d.get('nota')}/20. {'Aprobaste, buen manejo.' if d.get('aprobado') else 'Aún no estás listo, practica más.'}"
        return "Ajusta el cinturón, mira los espejos y respeta las señales. ¡Empezamos!"
    if evento == "vuelta":
        if d.get("es_mejor"):
            return f"Vuelta rápida, {d.get('tiempo_s', 0):.3f}. Mantén ese ritmo."
        return f"{d.get('tiempo_s', 0):.3f}. Pierdes {d.get('perdida_s', 0):.2f}s en el sector {d.get('sector_mas_lento', 1)}: frena antes y acelera a la salida."
    if evento == "fin_pista":
        return f"Bandera a cuadros. Mejor vuelta {d.get('mejor_vuelta_s', 0):.3f}. Buen trabajo."
    return "Radio check OK. Objetivo: tres vueltas consistentes."
