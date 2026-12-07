using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// Lee el teclado aunque la ventana del Meta XR Simulator tenga el foco (en Windows usa GetAsyncKeyState).
// Solo responde si la ventana activa pertenece a Unity o al simulador, para no reaccionar a otras apps.
public static class EntradaTeclado
{
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
#endif
    struct Estado { public int cuadro; public bool ahora, antes; }
    static readonly Dictionary<KeyCode, Estado> estados = new Dictionary<KeyCode, Estado>();
    static int cuadroFoco = -1; static bool foco;
    static uint pidPropio;

    internal static bool EnFoco()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (cuadroFoco == Time.frameCount) return foco;
        cuadroFoco = Time.frameCount;
        try
        {
            if (pidPropio == 0) pidPropio = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
            if (pid == pidPropio) { foco = true; return foco; }
            string nombre = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant();
            foco = nombre.Contains("unity") || nombre.Contains("simulator") || nombre.Contains("meta") || nombre.Contains("oculus");
        }
        catch { foco = Application.isFocused; }
        return foco;
#else
        return Application.isFocused;
#endif
    }

    static int CodigoVirtual(KeyCode k)
    {
        if (k >= KeyCode.A && k <= KeyCode.Z) return 0x41 + (k - KeyCode.A);
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return 0x30 + (k - KeyCode.Alpha0);
        switch (k)
        {
            case KeyCode.LeftArrow: return 0x25; case KeyCode.UpArrow: return 0x26;
            case KeyCode.RightArrow: return 0x27; case KeyCode.DownArrow: return 0x28;
            case KeyCode.Return: return 0x0D; case KeyCode.KeypadEnter: return 0x0D;
            case KeyCode.Space: return 0x20; case KeyCode.Escape: return 0x1B;
            case KeyCode.LeftShift: return 0xA0; case KeyCode.Tab: return 0x09;
        }
        return -1;
    }

    static bool Leer(KeyCode k)
    {
        if (Input.GetKey(k)) return true;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        int vk = CodigoVirtual(k);
        if (vk > 0 && EnFoco()) return (GetAsyncKeyState(vk) & 0x8001) != 0;   // 0x0001: se presionó desde la última lectura (toques cortos)
#endif
        return false;
    }

    static Estado Actualizar(KeyCode k)
    {
        estados.TryGetValue(k, out var e);
        if (e.cuadro != Time.frameCount)
        {
            e.antes = e.cuadro == Time.frameCount - 1 ? e.ahora : e.ahora && e.cuadro > 0;
            e.ahora = Leer(k); e.cuadro = Time.frameCount;
            estados[k] = e;
        }
        return e;
    }

    public static bool Mantener(KeyCode k) => Actualizar(k).ahora;
    public static bool Presionar(KeyCode k) { var e = Actualizar(k); return e.ahora && !e.antes; }
}
