using System.Runtime.InteropServices;
using UnityEngine;

// Mando conectado a la laptop (Xbox o compatible XInput, por cable o Bluetooth).
// Se lee directo de Windows (XInput), así funciona aunque la ventana del Meta XR Simulator tenga el foco
// y sin instalar paquetes. Se usa el primer mando conectado (de los 4 posibles).
//
//   Gatillo derecho (RT) ... acelerar          Gatillo izquierdo (LT) ... frenar
//   Stick izquierdo ........ volante           B ........................ reversa
//   Stick derecho .......... girar la cabeza   R3 (presionar stick der.)  mirar al frente
//   Start .................. menú              Y ........................ reiniciar
//   Back / View ............ vista amplia      A ........................ elegir / aceptar
//   Cruceta o stick izq. ... moverse en el menú
public static class Mando
{
    public enum Boton
    {
        Arriba = 0x0001, Abajo = 0x0002, Izquierda = 0x0004, Derecha = 0x0008,
        Start = 0x0010, Back = 0x0020, L3 = 0x0040, R3 = 0x0080,
        LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputGamepad { public ushort botones; public byte lt, rt; public short lx, ly, rx, ry; }
    [StructLayout(LayoutKind.Sequential)]
    struct XInputState { public uint paquete; public XInputGamepad pad; }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint GetState14(uint indice, out XInputState estado);
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern uint GetState91(uint indice, out XInputState estado);
#endif

    static int cuadro = -1;
    static XInputGamepad pad, padAnterior;
    static bool conectado;
    static int indice = -1;
    static float proximaBusqueda;
    static bool usar91, sinXInput;

    public static bool Conectado { get { Actualizar(); return conectado; } }

    static bool Leer(uint i, out XInputState s)
    {
        s = default;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (sinXInput) return false;
        try { return (usar91 ? GetState91(i, out s) : GetState14(i, out s)) == 0; }
        catch (System.DllNotFoundException)
        {
            if (!usar91) { usar91 = true; return Leer(i, out s); }
            sinXInput = true; return false;
        }
        catch { sinXInput = true; return false; }
#else
        return false;
#endif
    }

    static void Actualizar()
    {
        if (cuadro == Time.frameCount) return;
        cuadro = Time.frameCount;
        padAnterior = pad;
        if (vibrarHasta > 0f && Time.unscaledTime > vibrarHasta) { vibrarHasta = -1f; FijarVibracion(0f); }
        conectado = false;
        // Busca un mando cuando no hay ninguno (cada 2 s, para no consultar los 4 puertos en cada cuadro)
        if (indice < 0)
        {
            if (Time.unscaledTime < proximaBusqueda) { pad = default; return; }
            proximaBusqueda = Time.unscaledTime + 2f;
            for (uint i = 0; i < 4; i++)
                if (Leer(i, out _)) { indice = (int)i; Debug.Log("DriveLab: mando conectado (puerto " + i + ")"); break; }
            if (indice < 0) { pad = default; return; }
        }
        if (Leer((uint)indice, out var s) && EntradaTeclado.EnFoco()) { pad = s.pad; conectado = true; }
        else
        {
            if (!Leer((uint)indice, out _)) indice = -1;   // se desconectó
            pad = default;
        }
    }

    static float Eje(short v, float zonaMuerta)
    {
        float f = Mathf.Clamp(v / 32767f, -1f, 1f);
        float a = Mathf.Abs(f);
        if (a < zonaMuerta) return 0f;
        return Mathf.Sign(f) * (a - zonaMuerta) / (1f - zonaMuerta);
    }

    public static float StickIzqX { get { Actualizar(); return Eje(pad.lx, 0.18f); } }
    public static float StickIzqY { get { Actualizar(); return Eje(pad.ly, 0.25f); } }
    public static float StickDerX { get { Actualizar(); return Eje(pad.rx, 0.2f); } }
    public static float StickDerY { get { Actualizar(); return Eje(pad.ry, 0.2f); } }
    public static float GatilloDer { get { Actualizar(); return pad.rt < 12 ? 0f : pad.rt / 255f; } }
    public static float GatilloIzq { get { Actualizar(); return pad.lt < 12 ? 0f : pad.lt / 255f; } }

    public static bool Mantener(Boton b) { Actualizar(); return (pad.botones & (ushort)b) != 0; }
    public static bool Presionar(Boton b) { Actualizar(); return (pad.botones & (ushort)b) != 0 && (padAnterior.botones & (ushort)b) == 0; }

    // Vibración suave (choques, infracciones). Ignorada si no hay mando.
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    [StructLayout(LayoutKind.Sequential)] struct XInputVibration { public ushort izq, der; }
    [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")] static extern uint SetState14(uint indice, ref XInputVibration v);
#endif
    static float vibrarHasta = -1f;
    public static void Vibrar(float fuerza, float duracion = 0.35f)
    {
        FijarVibracion(fuerza);
        vibrarHasta = fuerza > 0f ? Time.unscaledTime + duracion : -1f;
    }

    static void FijarVibracion(float fuerza)
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (indice < 0 || sinXInput || usar91) return;
        try { var v = new XInputVibration { izq = (ushort)(Mathf.Clamp01(fuerza) * 65535), der = (ushort)(Mathf.Clamp01(fuerza) * 40000) }; SetState14((uint)indice, ref v); }
        catch { }
#endif
    }
}
