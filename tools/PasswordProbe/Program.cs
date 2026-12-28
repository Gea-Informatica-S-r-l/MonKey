using System.Diagnostics;
using System.Text;
using PasswordProbe;

// Prova: mentre si passa da un campo all'altro scrive se quello col fuoco è un campo password.
// Non legge e non scrive mai il testo dei campi. Si chiude con Ctrl+C.

const uint TimeoutMs = 1000;   // attesa massima di un'app che non risponde
const int PollMs = 300;        // controllo periodico: trova ciò che gli avvisi non dicono (es. "mostra password")

Console.OutputEncoding = Encoding.UTF8;
var automation = new UiAutomation(TimeoutMs);
var gate = new object();
FocusedField? last = null;
string? lastError = null;

Console.WriteLine("Passa da un campo all'altro nelle app che usi. Ctrl+C per finire.");
Console.WriteLine("avviso = segnalato dall'app; controllo = trovato dal controllo periodico.");
Console.WriteLine();
Console.WriteLine($"{"ora",-13}{"password",-14}{"app",-22}{"tipo",-22}{"classe",-28}{"trovato da",-12}lettura");

automation.AddFocusChangedHandler(new FocusHandler(element => Report(element, "avviso", Stopwatch.GetTimestamp())));

while (true)
{
    long start = Stopwatch.GetTimestamp();
    int hr = automation.GetFocusedElement(out nint element);
    if (hr < 0) Fail($"0x{hr:X8}");
    else if (element != 0)
    {
        try { Report(element, "controllo", start); }
        finally { System.Runtime.InteropServices.Marshal.Release(element); }
    }
    Thread.Sleep(PollMs);
}

void Report(nint element, string source, long start)
{
    FocusedField field;
    try { field = FocusedField.Read(element); }
    catch (Exception e) { Fail($"0x{e.HResult:X8}"); return; }
    double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

    lock (gate)
    {
        lastError = null;
        if (field == last) return;
        last = field;
        if (field.IsPassword == true) Console.ForegroundColor = ConsoleColor.Yellow;
        string answer = field.IsPassword switch { true => "SÌ", false => "no", null => "non lo dice" };
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {answer,-14}{Cut(ProcessName(field.ProcessId), 20),-22}{Cut(field.Type, 20),-22}{Cut(field.ClassName, 26),-28}{source,-12}{ms:0} ms");
        Console.ResetColor();
    }
}

void Fail(string error)
{
    lock (gate)
    {
        if (error == lastError) return;
        lastError = error;
        last = null;
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} non leggibile ({error})");
    }
}

static string Cut(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";

static string ProcessName(int id)
{
    try { using var process = Process.GetProcessById(id); return process.ProcessName; }
    catch (Exception) { return $"processo {id}"; }
}

internal sealed class FocusHandler(Action<nint> changed) : IFocusChangedHandler
{
    public int HandleFocusChangedEvent(nint sender)
    {
        if (sender != 0) changed(sender);
        return 0;
    }
}
