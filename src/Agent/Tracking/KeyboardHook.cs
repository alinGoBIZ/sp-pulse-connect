using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Hook global de tastatură (WH_KEYBOARD_LL). Emite caractere tastate prin <see cref="KeyTyped"/>.
/// Vizibil și menționat în informarea angajatului; nu este ascuns. <see cref="Dispose"/> scoate hook-ul.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private readonly LowLevelKeyboardProc _proc; // păstrat ca să nu-l colecteze GC
    private IntPtr _hook = IntPtr.Zero;

    /// <summary>Un caracter tastat (deja tradus după aranjamentul de tastatură curent).</summary>
    public event Action<char>? KeyTyped;

    public KeyboardHook()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule!;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(module.ModuleName), 0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
        {
            var vk = (uint)Marshal.ReadInt32(lParam);
            foreach (var c in Translate(vk))
                if (!char.IsControl(c)) KeyTyped?.Invoke(c);
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static string Translate(uint vk)
    {
        var keyboardState = new byte[256];
        if (!GetKeyboardState(keyboardState)) return "";
        var scan = MapVirtualKey(vk, 0);
        var sb = new StringBuilder(8);
        var rc = ToUnicode(vk, scan, keyboardState, sb, sb.Capacity, 0);
        return rc > 0 ? sb.ToString() : "";
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);
    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] lpKeyState);
    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);
    [DllImport("user32.dll")]
    private static extern int ToUnicode(uint wVirtKey, uint wScanCode, byte[] lpKeyState,
        [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags);
}
