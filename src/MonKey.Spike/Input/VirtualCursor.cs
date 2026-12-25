using MonKey.Spike.Native;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike.Input;

/// <summary>
/// Posizione del puntatore gestita da MonKey, indipendente dal cursore di sistema
/// e sempre fuori dallo schermo della tastiera. Il cursore di sistema viene portato
/// qui solo quando serve davvero: prima di un clic o della rotellina.
/// </summary>
internal sealed class VirtualCursor
{
    private readonly Func<IntPtr> keyboardWindow;
    private readonly Action<POINT> moved;

    public VirtualCursor(Func<IntPtr> keyboardWindow, Action<POINT> moved)
    {
        this.keyboardWindow = keyboardWindow;
        this.moved = moved;
    }

    /// <summary>Posizione corrente (pixel fisici del desktop).</summary>
    public POINT Position { get; private set; }

    public void Reset(POINT p)
    {
        Position = p;
        moved(p);
    }

    /// <summary>Sposta di (dx, dy) pixel fisici; se il punto cade fuori o sulla tastiera prova i due assi separati.</summary>
    public void MoveBy(int dx, int dy)
    {
        var p = Position;
        var both = new POINT { X = p.X + dx, Y = p.Y + dy };
        var onlyX = new POINT { X = p.X + dx, Y = p.Y };
        var onlyY = new POINT { X = p.X, Y = p.Y + dy };
        if (IsAllowed(both)) Position = both;
        else if (IsAllowed(onlyX)) Position = onlyX;
        else if (IsAllowed(onlyY)) Position = onlyY;
        else return;
        moved(Position);
    }

    /// <summary>Porta il cursore di sistema sulla punta del cursore virtuale (prima di clic e rotellina).</summary>
    public void Apply()
    {
        SetCursorPos(Position.X, Position.Y);
        Applied?.Invoke();
    }

    /// <summary>Il cursore di sistema è stato portato sulla freccia: sta per partire un clic o la rotellina.</summary>
    public event Action? Applied;

    /// <summary>Ammesso = su un monitor reale e non su quello della tastiera.</summary>
    private bool IsAllowed(POINT p)
    {
        var monitor = MonitorFromPoint(p, MONITOR_DEFAULTTONULL);
        if (monitor == IntPtr.Zero) return false;
        var hwnd = keyboardWindow();
        return hwnd == IntPtr.Zero || monitor != MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
    }
}
