using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Monitorizare.Agent.Tracking;

/// <summary>
/// Citește doar titlul ferestrei active și numele procesului. Nu înregistrează tastele apăsate:
/// GetLastInputInfo dă numai momentul ultimei activități, nu și ce s-a tastat.
/// </summary>
public sealed class Win32Probe : IWindowProbe
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern int GetWindowTextLengthW(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    public (string Process, string Title) GetForeground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return ("", "");

        var len = GetWindowTextLengthW(hwnd);
        var sb = new StringBuilder(Math.Min(len, 1024) + 1);
        GetWindowTextW(hwnd, sb, sb.Capacity);

        GetWindowThreadProcessId(hwnd, out var pid);
        string process;
        try { using var p = Process.GetProcessById((int)pid); process = p.ProcessName; }
        catch (Exception) { process = ""; }

        return (process, sb.ToString());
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
