using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Citește doar numele procesului activ. Nu înregistrează tastele apăsate:
/// GetLastInputInfo dă numai momentul ultimei activități, nu și ce s-a tastat.
/// </summary>
public sealed class Win32Probe : IWindowProbe
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    public (string Process, string Title) GetForeground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return ("", "");

        GetWindowThreadProcessId(hwnd, out var pid);
        string process;
        try { using var p = Process.GetProcessById((int)pid); process = p.ProcessName; }
        catch (Exception) { process = ""; }

        return (process, "");
    }

    public TimeSpan GetIdleTime()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
        // Ambele valori sunt pe 32 de biți; scăderea fără semn gestionează depășirea după ~49 de zile.
        var idleMs = unchecked((uint)Environment.TickCount - info.dwTime);
        return TimeSpan.FromMilliseconds(idleMs);
    }
}

