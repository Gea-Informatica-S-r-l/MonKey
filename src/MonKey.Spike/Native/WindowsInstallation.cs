using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;
using MonKey.Spike.Update;

namespace MonKey.Spike.Native;

/// <summary>
/// L'installazione fatta da installer\MonKey.iss: la cartella la dice la chiave di disinstallazione di Inno
/// (stesso AppId del setup), la scelta del controllo degli aggiornamenti HKLM\Software\MonKey\CheckUpdates,
/// la lingua dell'interfaccia HKLM\Software\MonKey\Language.
/// </summary>
internal sealed class WindowsInstallation : IInstallation
{
    // Da tenere allineati con installer\MonKey.iss.
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{1BB579E9-EFE4-4397-AAE1-96D7D4270CBC}_is1";
    private const string SettingsKey = @"SOFTWARE\MonKey";
    // Il setup aggiorna senza pagine né messaggi e, con /restart=1, riapre MonKey alla fine.
    private const string SilentArguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /restart=1";
    private const int ERROR_CANCELLED = 1223;

    public WindowsInstallation()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        var location = hklm.OpenSubKey(UninstallKey)?.GetValue("InstallLocation") as string;
        IsInstalled = location != null && SameFolder(location, AppContext.BaseDirectory);
        using var settings = hklm.OpenSubKey(SettingsKey);
        CheckUpdatesByDefault = settings?.GetValue("CheckUpdates") is not int value || value != 0;
        // La lingua conta solo per MonKey installato: una cartella di sviluppo segue Windows.
        if (IsInstalled) Language = settings?.GetValue("Language") as string;
    }

    public bool IsInstalled { get; }

    public bool CheckUpdatesByDefault { get; }

    public string? Language { get; }

    public string SetupFileName(Version version) => $"MonKey-Setup-{version.ToString(3)}.exe";

    public bool StartSetup(string setupFile)
    {
        try
        {
            // ShellExecute: il setup chiede da sé il permesso di amministratore. Torna dopo la risposta.
            using var process = Process.Start(new ProcessStartInfo(setupFile, SilentArguments) { UseShellExecute = true });
            return process != null;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == ERROR_CANCELLED)
        {
            return false;
        }
    }

    private static bool SameFolder(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
