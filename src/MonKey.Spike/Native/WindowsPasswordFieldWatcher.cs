using System.Diagnostics;
using System.Runtime.InteropServices;
using MonKey.Spike.Input;
using static MonKey.Spike.Native.Win32;

#pragma warning disable CA1416   // solo Windows: su macOS ci sarà un'altra implementazione

namespace MonKey.Spike.Native;

/// <summary>
/// Campi password su Windows con UI Automation, l'interfaccia dei lettori di schermo (COM, senza pacchetti).
/// Tutto avviene su un thread a parte: un'applicazione lenta a rispondere non ferma i tasti.
/// Del campo legge identificativo, posizione, nome e se è una password, mai il testo; non salva niente.
/// </summary>
/// <remarks>
/// Non vede le applicazioni avviate come amministratore (UIPI, serve uiAccess), né quelle che non dichiarano i
/// loro campi (terminali, desktop remoto).
/// </remarks>
internal sealed unsafe class WindowsPasswordFieldWatcher : IPasswordFieldWatcher
{
    private const uint TimeoutMs = 1000;   // attesa massima di un'applicazione che non risponde
    private const int PollMs = 500;        // controllo periodico: un campo può diventare password senza nessun avviso

    // Posizioni dei metodi nelle interfacce di UIAutomationClient.h.
    private const int GetFocusedElementSlot = 8;
    private const int AddFocusChangedSlot = 39;
    private const int PutConnectionTimeoutSlot = 61;
    private const int PutTransactionTimeoutSlot = 63;
    private const int GetPropertySlot = 10;   // IUIAutomationElement
    private const int RuntimeIdProperty = 30000;
    private const int BoundsProperty = 30001;
    private const int NameProperty = 30005;
    private const int IsPasswordProperty = 30019;

    private readonly AutoResetEvent wake = new(false);   // il fuoco è cambiato, o si chiude
    private volatile bool stopped;
    private nint automation;
    private bool isPassword;

    // I campi password già visti nella finestra attiva: con "mostra password" un campo diventa testo normale,
    // e il tocco sull'occhio può spostare il fuoco e riportarlo lì. Resta protetto finché non si cambia finestra.
    // Ogni campo c'è due volte: come identificativo e come posizione e nome, perché alcune applicazioni
    // (Windows Forms) per mostrare la password ricreano il campo, con un identificativo nuovo.
    private readonly HashSet<string> knownPasswords = new();
    private IntPtr window;

    public event Action<bool>? Changed;

    public void Start() => new Thread(Run) { IsBackground = true, Name = "Campi password" }.Start();

    public void Dispose()
    {
        stopped = true;
        wake.Set();
    }

    private void Run()
    {
        try { Connect(); }
        catch (Exception e)
        {
            Debug.WriteLine($"MonKey: campi password non riconoscibili ({e.Message})");
            return;
        }
        while (!stopped)
        {
            bool now;
            try { now = Check(); }
            catch (Exception e)   // campo sparito, applicazione che non risponde: vale l'ultima risposta di questa finestra
            {
                Debug.WriteLine($"MonKey: campo col fuoco non leggibile ({e.Message})");
                now = isPassword && GetForegroundWindow() == window;
            }
            if (now != isPassword)
            {
                isPassword = now;
                Changed?.Invoke(now);
            }
            wake.WaitOne(PollMs);
        }
    }

    private void Connect()
    {
        var clsid = new Guid("e22ad333-b25f-460c-83d0-0581107395c9");   // CUIAutomation8
        var iid = new Guid("34723aff-0c9d-49d0-9896-7ab52df8cd8a");     // IUIAutomation2
        const uint inprocServer = 1;
        Marshal.ThrowExceptionForHR(CoCreateInstance(clsid, 0, inprocServer, iid, out automation));
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, uint, int>)Slot(automation, PutConnectionTimeoutSlot))(automation, TimeoutMs));
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, uint, int>)Slot(automation, PutTransactionTimeoutSlot))(automation, TimeoutMs));

        // L'avviso sveglia soltanto il ciclo, che rilegge il campo: le letture stanno tutte su un thread.
        var handler = Marshal.GetComInterfaceForObject<IFocusChangedHandler, IFocusChangedHandler>(new FocusHandler(wake));
        try
        {
            Marshal.ThrowExceptionForHR(
                ((delegate* unmanaged<nint, nint, nint, int>)Slot(automation, AddFocusChangedSlot))(automation, 0, handler));
        }
        finally { Marshal.Release(handler); }   // UI Automation tiene il suo riferimento
    }

    /// <summary>Il campo col fuoco è una password, o lo era in questa finestra.</summary>
    private bool Check()
    {
        var foreground = GetForegroundWindow();
        if (foreground != window)
        {
            window = foreground;
            knownPasswords.Clear();
        }
        // Nessun campo password in MonKey: non si interroga la nostra stessa interfaccia.
        GetWindowThreadProcessId(foreground, out uint process);
        if (foreground == IntPtr.Zero || process == (uint)Environment.ProcessId) return false;

        nint element = 0;
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged<nint, nint*, int>)Slot(automation, GetFocusedElementSlot))(automation, &element));
        if (element == 0) return false;
        try
        {
            var id = Get(element, RuntimeIdProperty) is int[] parts ? "id " + string.Join('.', parts) : null;
            var place = Get(element, BoundsProperty) is double[] { Length: 4 } bounds && bounds[2] > 0
                ? $"{string.Join(' ', bounds)} {Get(element, NameProperty)}" : null;
            if (Get(element, IsPasswordProperty) is not true)
                return (id != null && knownPasswords.Contains(id)) || (place != null && knownPasswords.Contains(place));
            if (id != null) knownPasswords.Add(id);
            if (place != null) knownPasswords.Add(place);
            return true;
        }
        finally { Marshal.Release(element); }
    }

    private static object? Get(nint element, int property)
    {
        byte* variant = stackalloc byte[24];   // VARIANT a 64 bit
        new Span<byte>(variant, 24).Clear();
        Marshal.ThrowExceptionForHR(
            ((delegate* unmanaged<nint, int, byte*, int>)Slot(element, GetPropertySlot))(element, property, variant));
        try { return Marshal.GetObjectForNativeVariant((nint)variant); }
        finally { VariantClear((nint)variant); }
    }

    private static void* Slot(nint instance, int index) => (*(void***)instance)[index];

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    [DllImport("oleaut32.dll")]
    private static extern int VariantClear(nint variant);

    [ComImport, Guid("c270f6b5-5c69-4290-9745-7a7f97169468"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFocusChangedHandler
    {
        [PreserveSig] int HandleFocusChangedEvent(nint sender);
    }

    private sealed class FocusHandler(AutoResetEvent wake) : IFocusChangedHandler
    {
        public int HandleFocusChangedEvent(nint sender)
        {
            wake.Set();
            return 0;
        }
    }
}
