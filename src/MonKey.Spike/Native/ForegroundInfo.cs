using System;
using System.Text;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike.Native;

/// <summary>Diagnostica: quale finestra riceve i tasti e se il suo processo è elevato.</summary>
internal static class ForegroundInfo
{
    public static string Describe(IntPtr ownWindow)
    {
        var hwnd = GetForegroundWindow();
        var title = new StringBuilder(256);
        GetWindowText(hwnd, title, title.Capacity);
        GetWindowThreadProcessId(hwnd, out var pid);
        GetCursorPos(out var cursor);

        var who = hwnd == ownWindow ? "MonKey (ERRORE: la tastiera ha preso il fuoco)" : $"\"{title}\"";
        var elevated = IsElevated(pid) switch
        {
            true => "sì (UIPI blocca i tasti)",
            false => "no",
            null => "sconosciuto (probabilmente sì)",
        };
        return $"Finestra attiva: {who}   |   Amministratore: {elevated}   |   Cursore: {cursor.X},{cursor.Y}";
    }

    private static bool? IsElevated(uint pid)
    {
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return null;
        try
        {
            if (!OpenProcessToken(process, TOKEN_QUERY, out var token)) return null;
            try
            {
                return GetTokenInformation(token, TokenElevation, out var elevation, sizeof(int), out _) ? elevation != 0 : null;
            }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }
}
