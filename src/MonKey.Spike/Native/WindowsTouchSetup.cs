using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MonKey.Spike.Native;

/// <summary>
/// Tocco su Windows per la procedura del primo avvio: se c'è uno schermo touch e lo strumento di Windows che lo
/// abbina allo schermo giusto (Pannello di controllo > Impostazioni Tablet PC > Configura).
/// </summary>
internal static class WindowsTouchSetup
{
    private const int SM_MAXIMUMTOUCHES = 95;
    private const int ERROR_CANCELLED = 1223;   // l'utente ha detto no alla richiesta di amministratore

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    /// <summary>C'è almeno un digitalizzatore touch pronto.</summary>
    public static bool HasTouch => GetSystemMetrics(SM_MAXIMUMTOUCHES) > 0;

    /// <summary>
    /// Apre <c>MultiDigiMon.exe -touch</c>: su ogni schermo, a turno, Windows chiede di toccarlo se è quello touch
    /// (Invio per passare al successivo). Lo strumento chiede sempre il permesso di amministratore.
    /// Finisce quando lo strumento è chiuso; <c>false</c> se non è partito (permesso negato, strumento mancante).
    /// </summary>
    public static async Task<bool> PairAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "MultiDigiMon.exe"),
                Arguments = "-touch",
                UseShellExecute = true,   // serve per la richiesta di amministratore (il suo manifest la vuole)
            });
            if (process == null) return false;
            await process.WaitForExitAsync();
            return true;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == ERROR_CANCELLED)
        {
            return false;
        }
        catch (Win32Exception e)
        {
            Debug.WriteLine($"MonKey: MultiDigiMon non avviato: {e.Message}");
            return false;
        }
    }
}
