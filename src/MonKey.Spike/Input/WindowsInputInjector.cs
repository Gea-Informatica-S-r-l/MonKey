using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MonKey.Spike.Native;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike.Input;

/// <summary>Codici tasto virtuali Windows usati dal prototipo.</summary>
internal enum Vk : ushort
{
    Back = 0x08, Tab = 0x09, Enter = 0x0D, Shift = 0x10, Control = 0x11, Alt = 0x12,
    Escape = 0x1B, Space = 0x20, PageUp = 0x21, PageDown = 0x22, End = 0x23, Home = 0x24,
    Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28,
    Snapshot = 0x2C, Delete = 0x2E, D0 = 0x30, A = 0x41, C = 0x43, V = 0x56, X = 0x58, Z = 0x5A,
    LWin = 0x5B, F1 = 0x70,
    RMenu = 0xA5,   // Alt destro: sui layout europei è Alt Gr
}

/// <summary>
/// Invia tasti e mouse al sistema con SendInput: arrivano all'applicazione che ha il fuoco,
/// come se venissero da tastiera e mouse fisici.
/// </summary>
internal sealed class WindowsInputInjector
{
    private static readonly int InputSize = Marshal.SizeOf<INPUT>();

    // Tasti che richiedono il flag "esteso" (frecce, Canc, Win, ...).
    private static readonly HashSet<Vk> Extended = new()
    {
        Vk.Left, Vk.Up, Vk.Right, Vk.Down, Vk.Home, Vk.End, Vk.PageUp, Vk.PageDown,
        Vk.Delete, Vk.LWin, Vk.RMenu, Vk.Snapshot,
    };

    /// <summary>Scrive del testo come caratteri Unicode: il risultato non dipende dal layout di tastiera.</summary>
    public void SendText(string text)
    {
        var inputs = new List<INPUT>();
        foreach (var ch in text)
        {
            inputs.Add(Key(0, ch, KEYEVENTF_UNICODE));
            inputs.Add(Key(0, ch, KEYEVENTF_UNICODE | KEYEVENTF_KEYUP));
        }
        Send(inputs);
    }

    /// <summary>Preme una combinazione: modificatori giù, tasto giù/su, modificatori su in ordine inverso.</summary>
    public void SendChord(params Vk[] keys)
    {
        var inputs = new List<INPUT>();
        foreach (var k in keys) inputs.Add(VirtualKey(k, up: false));
        for (int i = keys.Length - 1; i >= 0; i--) inputs.Add(VirtualKey(keys[i], up: true));
        Send(inputs);
    }

    public void MoveMouse(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        Send(new List<INPUT> { Mouse(MOUSEEVENTF_MOVE, dx, dy, 0) });
    }

    public void Click(bool right = false)
    {
        var (down, up) = right ? (MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP) : (MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP);
        Send(new List<INPUT> { Mouse(down, 0, 0, 0), Mouse(up, 0, 0, 0) });
    }

    /// <summary>Rotellina: 120 = uno scatto. Positivo = su / destra.</summary>
    public void Scroll(int vertical, int horizontal)
    {
        var inputs = new List<INPUT>();
        if (vertical != 0) inputs.Add(Mouse(MOUSEEVENTF_WHEEL, 0, 0, vertical));
        if (horizontal != 0) inputs.Add(Mouse(MOUSEEVENTF_HWHEEL, 0, 0, horizontal));
        if (inputs.Count > 0) Send(inputs);
    }

    private static INPUT VirtualKey(Vk vk, bool up)
    {
        uint flags = up ? KEYEVENTF_KEYUP : 0;
        if (Extended.Contains(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
        var scan = (ushort)MapVirtualKey((uint)vk, 0 /* MAPVK_VK_TO_VSC */);
        return Key((ushort)vk, scan, flags);
    }

    private static INPUT Key(ushort vk, ushort scan, uint flags) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } },
    };

    private static INPUT Mouse(uint flags, int dx, int dy, int data) => new()
    {
        type = INPUT_MOUSE,
        u = new InputUnion { mi = new MOUSEINPUT { dx = dx, dy = dy, mouseData = data, dwFlags = flags } },
    };

    private static void Send(List<INPUT> inputs)
    {
        var sent = Win32.SendInput((uint)inputs.Count, inputs.ToArray(), InputSize);
        if (sent != inputs.Count)
            Console.Error.WriteLine($"SendInput: inviati {sent} di {inputs.Count}, errore {Marshal.GetLastWin32Error()}");
    }
}
