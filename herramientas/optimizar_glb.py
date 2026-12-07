"""Optimiza el GLB del Aventador SVJ para VR en laptop.

- Quita accesorios que no se ven al manejar (cámaras GoPro, iPhone, soporte de celular).
- Simplifica por agrupamiento de vértices las mallas muy densas (llantas y suspensión).
- Reempaqueta el binario sin datos huérfanos.
Uso: python optimizar_glb.py entrada.glb salida.glb
"""
import json
import struct
import sys

import numpy as np

QUITAR = ("goprodummy", "iphone", "vehicle mobile phone holder")
UMBRAL_TRIS = 15000        # mallas con más triángulos que esto se simplifican
OBJETIVO_TRIS = 5000

TIPOS = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
COMP = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def leer_glb(ruta):
    with open(ruta, "rb") as f:
        datos = f.read()
    _, _, _ = struct.unpack_from("<4sII", datos, 0)
    l0, _ = struct.unpack_from("<I4s", datos, 12)
    js = json.loads(datos[20:20 + l0])
    p = 20 + l0
    l1, _ = struct.unpack_from("<I4s", datos, p)
    return js, datos[p + 8:p + 8 + l1]


def leer_accessor(js, binario, i):
    a = js["accessors"][i]
    bv = js["bufferViews"][a["bufferView"]]
    tipo = np.dtype(TIPOS[a["componentType"]])
    n = COMP[a["type"]]
    base = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    paso = bv.get("byteStride", tipo.itemsize * n)
    if paso == tipo.itemsize * n:
        arr = np.frombuffer(binario, dtype=tipo, count=a["count"] * n, offset=base).reshape(a["count"], n)
    else:
        bruto = np.frombuffer(binario, dtype=np.uint8, count=paso * (a["count"] - 1) + tipo.itemsize * n, offset=base)
        filas = np.lib.stride_tricks.as_strided(bruto, shape=(a["count"], tipo.itemsize * n), strides=(paso, 1))
        arr = np.ascontiguousarray(filas).view(tipo).reshape(a["count"], n)
    return arr.copy()


def simplificar(pos, idx, objetivo):
    tri = idx.reshape(-1, 3)
    extension = pos.max(0) - pos.min(0)
    celda = max(extension) / 60.0
    for _ in range(25):
        claves = np.floor((pos - pos.min(0)) / celda).astype(np.int64)
        _, rep, inv = np.unique(claves, axis=0, return_index=True, return_inverse=True)
        inv = inv.reshape(-1)
        t = inv[tri]
        ok = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])
        t = t[ok]
        _, unicos = np.unique(np.sort(t, axis=1), axis=0, return_index=True)
        t = t[np.sort(unicos)]
        if len(t) <= objetivo * 1.15:
            break
        celda *= 1.25
    return rep, inv, t


def main(entrada, salida):
    js, binario = leer_glb(entrada)
    # Unity (pipeline integrado) no admite un tercer set de UV ni estas extensiones
    for m in js.get("materials", []):
        for k in [k for k, v in m.items() if isinstance(v, dict) and v.get("texCoord", 0) >= 2]:
            del m[k]
        m.get("extensions", {}).pop("KHR_materials_specular", None)
        m.get("extensions", {}).pop("KHR_materials_emissive_strength", None)
        if not m.get("extensions"): m.pop("extensions", None)
    js["extensionsUsed"] = [e for e in js.get("extensionsUsed", []) if e not in ("KHR_materials_specular", "KHR_materials_emissive_strength")]
    for malla in js["meshes"]:
        for p in malla["primitives"]:
            p["attributes"].pop("TEXCOORD_2", None)
    # Las dos rotaciones de -90° y +90° de Sketchfab se anulan: se quitan para que Unity no deje el auto parado
    for n in js["nodes"]:
        if n.get("name") in ("Sketchfab_model", "GLTF_SceneRootNode"):
            n.pop("matrix", None)
    quitados = simplificadas = 0
    tris_antes = tris_despues = 0

    for n in js["nodes"]:
        if "mesh" in n and any(k in (n.get("name") or "").lower() for k in QUITAR):
            del n["mesh"]; quitados += 1
    # nombres de nodos padres también sirven (las mallas Object_N cuelgan de nodos con nombre)
    padres = {}
    for i, n in enumerate(js["nodes"]):
        for c in n.get("children", []):
            padres[c] = i
    def ancestros(i):
        while i in padres:
            i = padres[i]
            yield (js["nodes"][i].get("name") or "").lower()
    for i, n in enumerate(js["nodes"]):
        if "mesh" in n and any(any(k in a for k in QUITAR) for a in ancestros(i)):
            del n["mesh"]; quitados += 1

    usadas = sorted({n["mesh"] for n in js["nodes"] if "mesh" in n})
    # mallas de ruedas/suspensión/motor: no se ven desde la cabina, se simplifican más
    exteriores = {n["mesh"] for i, n in enumerate(js["nodes"]) if "mesh" in n and
                  any(a.startswith(("susp_", "engine", "exhaust")) for a in ancestros(i))}
    nuevos_datos = {}   # accessor -> np.array (reemplazo)
    for mi in usadas:
        for p in js["meshes"][mi]["primitives"]:
            ia = p["indices"]
            idx = leer_accessor(js, binario, ia).reshape(-1).astype(np.int64)
            ntri = len(idx) // 3
            tris_antes += ntri
            umbral = 4000 if mi in exteriores else UMBRAL_TRIS
            if ntri <= umbral or p.get("_hecho"):
                tris_despues += ntri
                continue
            pos = leer_accessor(js, binario, p["attributes"]["POSITION"])
            rep, inv, t = simplificar(pos.astype(np.float64), idx, 2500 if mi in exteriores else OBJETIVO_TRIS)
            usados = np.unique(t)
            mapa = -np.ones(len(rep), np.int64); mapa[usados] = np.arange(len(usados))
            nuevos_idx = mapa[t].reshape(-1).astype(np.uint32)
            for nombre, acc in list(p["attributes"].items()):
                orig = leer_accessor(js, binario, acc)
                if nombre == "POSITION":
                    suma = np.zeros((len(rep), 3)); np.add.at(suma, inv, pos)
                    cuenta = np.bincount(inv, minlength=len(rep))[:, None]
                    val = (suma / cuenta)[usados].astype(np.float32)
                else:
                    val = orig[rep][usados]
                nuevo = len(js["accessors"])
                a = dict(js["accessors"][acc]); a["count"] = len(val)
                if nombre == "POSITION":
                    a["min"] = val.min(0).tolist(); a["max"] = val.max(0).tolist()
                js["accessors"].append(a); nuevos_datos[nuevo] = val
                p["attributes"][nombre] = nuevo
            a = dict(js["accessors"][ia]); a["count"] = len(nuevos_idx); a["componentType"] = 5125
            a.pop("min", None); a.pop("max", None)
            nuevo = len(js["accessors"]); js["accessors"].append(a); nuevos_datos[nuevo] = nuevos_idx.reshape(-1, 1)
            p["indices"] = nuevo; p["_hecho"] = True
            simplificadas += 1
            tris_despues += len(nuevos_idx) // 3

    # Solo se conservan las mallas usadas y sus accessors
    mapa_mesh = {m: k for k, m in enumerate(usadas)}
    js["meshes"] = [js["meshes"][m] for m in usadas]
    for n in js["nodes"]:
        if "mesh" in n: n["mesh"] = mapa_mesh[n["mesh"]]
    ref = set()
    for m in js["meshes"]:
        for p in m["primitives"]:
            p.pop("_hecho", None)
            ref.add(p["indices"]); ref.update(p["attributes"].values())

    # Reempaquetar binario
    salida_bin = bytearray(); vistas = []; accs = []; mapa_acc = {}
    def agregar(bytes_, objetivo=None):
        while len(salida_bin) % 4: salida_bin.append(0)
        v = {"buffer": 0, "byteOffset": len(salida_bin), "byteLength": len(bytes_)}
        if objetivo: v["target"] = objetivo
        salida_bin.extend(bytes_); vistas.append(v); return len(vistas) - 1
    for i in sorted(ref):
        a = dict(js["accessors"][i])
        arr = nuevos_datos[i] if i in nuevos_datos else leer_accessor(js, binario, i)
        arr = np.ascontiguousarray(arr.astype(TIPOS[a["componentType"]]))
        es_indice = any(p["indices"] == i for m in js["meshes"] for p in m["primitives"])
        a["bufferView"] = agregar(arr.tobytes(), 34963 if es_indice else 34962)
        a.pop("byteOffset", None)
        mapa_acc[i] = len(accs); accs.append(a)
    for m in js["meshes"]:
        for p in m["primitives"]:
            p["indices"] = mapa_acc[p["indices"]]
            p["attributes"] = {k: mapa_acc[v] for k, v in p["attributes"].items()}
    for img in js.get("images", []):
        bv = js["bufferViews"][img["bufferView"]]
        o = bv.get("byteOffset", 0)
        img["bufferView"] = agregar(binario[o:o + bv["byteLength"]])
    js["accessors"] = accs; js["bufferViews"] = vistas
    js["buffers"] = [{"byteLength": len(salida_bin)}]
    while len(salida_bin) % 4: salida_bin.append(0)
    jbytes = json.dumps(js, separators=(",", ":")).encode()
    jbytes += b" " * ((4 - len(jbytes) % 4) % 4)
    total = 12 + 8 + len(jbytes) + 8 + len(salida_bin)
    with open(salida, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(jbytes), b"JSON")); f.write(jbytes)
        f.write(struct.pack("<I4s", len(salida_bin), b"BIN\x00")); f.write(salida_bin)
    print(f"Mallas quitadas: {quitados} · simplificadas: {simplificadas}")
    print(f"Triángulos: {tris_antes:,} -> {tris_despues:,}  ·  Tamaño: {total / 1e6:.1f} MB")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
