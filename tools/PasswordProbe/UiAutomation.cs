using System.Runtime.InteropServices;

namespace PasswordProbe;

/// <summary>Il minimo di UI Automation via COM, senza pacchetti: gli indici sono le posizioni dei metodi
/// nelle interfacce di UIAutomationClient.h.</summary>
internal sealed unsafe class UiAutomation
{
    private const int GetFocusedElementSlot = 8;
    private const int AddFocusChangedSlot = 39;
    private const int PutConnectionTimeoutSlot = 61;
    private const int PutTransactionTimeoutSlot = 63;

    private readonly nint _automation;

    public UiAutomation(uint timeoutMs)
    {
        var clsid = new Guid("e22ad333-b25f-460c-83d0-0581107395c9");   // CUIAutomation8
        var iid = new Guid("34723aff-0c9d-49d0-9896-7ab52df8cd8a");     // IUIAutomation2
        const uint inprocServer = 1;
        Marshal.ThrowExceptionForHR(CoCreateInstance(clsid, 0, inprocServer, iid, out _automation));

        // Un'app che non risponde non deve tenerci fermi.
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, uint, int>)Slot(_automation, PutConnectionTimeoutSlot))(_automation, timeoutMs));
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, uint, int>)Slot(_automation, PutTransactionTimeoutSlot))(_automation, timeoutMs));
    }

    /// <summary>L'elemento col fuoco (da rilasciare con Marshal.Release), o l'errore.</summary>
    public int GetFocusedElement(out nint element)
    {
        nint found = 0;
        int hr = ((delegate* unmanaged<nint, nint*, int>)Slot(_automation, GetFocusedElementSlot))(_automation, &found);
        element = found;
        return hr;
    }

    public void AddFocusChangedHandler(IFocusChangedHandler handler)
    {
        nint pointer = Marshal.GetComInterfaceForObject<IFocusChangedHandler, IFocusChangedHandler>(handler);
        try
        {
            Marshal.ThrowExceptionForHR(
                ((delegate* unmanaged<nint, nint, nint, int>)Slot(_automation, AddFocusChangedSlot))(_automation, 0, pointer));
        }
        finally { Marshal.Release(pointer); }
    }

    internal static void* Slot(nint instance, int index) => (*(void***)instance)[index];

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);
}

[ComImport, Guid("c270f6b5-5c69-4290-9745-7a7f97169468"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFocusChangedHandler
{
    [PreserveSig] int HandleFocusChangedEvent(nint sender);
}

/// <summary>Ciò che serve sapere dell'elemento col fuoco. Mai il testo scritto né il nome del campo.</summary>
internal sealed record FocusedField(string Id, int ProcessId, string Type, string ClassName, bool? IsPassword)
{
    private const int GetPropertyExSlot = 11;
    private const int RuntimeIdProperty = 30000, ProcessIdProperty = 30002, LocalizedTypeProperty = 30004,
                      ClassNameProperty = 30012, IsPasswordProperty = 30019;

    public static FocusedField Read(nint element) => new(
        Get(element, RuntimeIdProperty) is int[] id ? string.Join('.', id) : "?",
        Get(element, ProcessIdProperty) as int? ?? 0,
        Get(element, LocalizedTypeProperty) as string ?? "?",
        Get(element, ClassNameProperty) as string ?? "",
        Get(element, IsPasswordProperty) as bool?);   // null = l'app non lo dichiara

    private static unsafe object? Get(nint element, int property)
    {
        byte* variant = stackalloc byte[24];   // VARIANT a 64 bit
        new Span<byte>(variant, 24).Clear();
        // ignoreDefaultValue = 1: distingue "no" da "l'app non lo dice".
        int hr = ((delegate* unmanaged<nint, int, int, byte*, int>)UiAutomation.Slot(element, GetPropertyExSlot))(element, property, 1, variant);
        Marshal.ThrowExceptionForHR(hr);
        try { return Marshal.GetObjectForNativeVariant((nint)variant); }
        finally { VariantClear((nint)variant); }
    }

    [DllImport("oleaut32.dll")]
    private static extern int VariantClear(nint variant);
}
