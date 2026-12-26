using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonKey.Spike.Input;

namespace MonKey.Spike;

/// <summary>
/// Area che si comporta come un touchpad:
/// un dito trascinato sposta il puntatore, un tocco breve = clic sinistro,
/// due dita trascinate = rotellina, tocco breve a due dita = clic destro.
/// Reagisce solo al tocco (e alla penna): col mouse si creerebbe un circolo vizioso,
/// perché il puntatore che si muove genererebbe altri movimenti.
/// </summary>
internal sealed class TouchpadArea : Border
{
    private const double PointerGain = 1.6;      // moltiplicatore del movimento
    private const double ScrollGain = 4.0;       // unità rotellina per pixel di trascinamento
    private const double TapMaxMove = 12;        // oltre questa distanza non è più un tocco
    private const long TapMaxMs = 250;

    private readonly WindowsInputInjector injector;
    private readonly VirtualCursor cursor;
    private readonly Dictionary<int, Point> fingers = new();
    private readonly Stopwatch gesture = new();
    private int maxFingers;
    private double travelled;
    private double scrollRemainder;
    private double moveRemainderX, moveRemainderY;

    public TouchpadArea(WindowsInputInjector injector, VirtualCursor cursor)
    {
        this.injector = injector;
        this.cursor = cursor;
        Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2F, 0x3A));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x60, 0x75));
        BorderThickness = new Thickness(3);
        CornerRadius = new CornerRadius(16);
        Child = new TextBlock
        {
            Text = "Touchpad\n1 dito: sposta · tocco: clic\n2 dita: scorri · tocco a 2 dita: clic destro",
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Brushes.Gray,
            FontSize = 22,
            IsHitTestVisible = false,
        };
    }

    /// <summary>Vero mentre almeno un dito è appoggiato.</summary>
    public bool IsActive => fingers.Count > 0;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Mouse) return;
        if (fingers.Count == 0)
        {
            gesture.Restart();
            maxFingers = 0;
            travelled = 0;
        }
        fingers[e.Pointer.Id] = e.GetPosition(this);
        maxFingers = Math.Max(maxFingers, fingers.Count);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!fingers.TryGetValue(e.Pointer.Id, out var last)) return;
        var now = e.GetPosition(this);
        fingers[e.Pointer.Id] = now;
        var delta = now - last;
        travelled += Math.Abs(delta.X) + Math.Abs(delta.Y);

        if (fingers.Count == 1)
        {
            // Delta in pixel logici -> pixel fisici; accumula i resti (il tocco produce frazioni di pixel).
            var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
            moveRemainderX += delta.X * PointerGain * scale;
            moveRemainderY += delta.Y * PointerGain * scale;
            int dx = (int)moveRemainderX, dy = (int)moveRemainderY;
            moveRemainderX -= dx;
            moveRemainderY -= dy;
            cursor.MoveBy(dx, dy);
        }
        else if (fingers.Count == 2)
        {
            // Ogni dito contribuisce per metà: la media è lo spostamento del gesto.
            scrollRemainder += delta.Y * ScrollGain / 2;
            int wheel = (int)scrollRemainder;
            scrollRemainder -= wheel;
            if (wheel != 0) AfterTouch(() => { cursor.Apply(); injector.Scroll(wheel, 0); });   // scorrimento "naturale": il contenuto segue le dita
        }
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!fingers.Remove(e.Pointer.Id)) return;
        e.Pointer.Capture(null);
        if (fingers.Count == 0)
        {
            bool isTap = gesture.ElapsedMilliseconds <= TapMaxMs && travelled <= TapMaxMove;
            bool right = maxFingers >= 2;
            if (isTap) AfterTouch(() => { cursor.Apply(); injector.Click(right); });
            scrollRemainder = moveRemainderX = moveRemainderY = 0;
        }
        e.Handled = true;
    }

    /// <summary>
    /// Clic e rotellina partono appena finita la gestione del tocco, non dentro: un clic inviato mentre Avalonia
    /// sta ancora gestendo il tocco va perso nelle finestre di MonKey stessa (la finestra di modifica delle frasi).
    /// </summary>
    internal static void AfterTouch(Action send) => Dispatcher.UIThread.Post(send);

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        fingers.Remove(e.Pointer.Id);
    }
}
