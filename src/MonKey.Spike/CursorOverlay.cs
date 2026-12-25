using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using MonKey.Spike.Native;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike;

/// <summary>
/// Il cursore virtuale disegnato: una freccia grande e colorata in una finestrella trasparente,
/// sempre in primo piano, che non prende il fuoco e lascia passare i clic.
/// La punta della freccia coincide con l'angolo in alto a sinistra della finestra.
/// </summary>
/// <remarks>
/// "Sempre in primo piano" in Windows vale solo fra finestre normali: fra quelle topmost
/// vince l'ultima attivata (menu, tooltip, barra delle applicazioni, altre app topmost).
/// Per questo il primo piano si riafferma a ogni movimento, a ogni cambio di finestra attiva
/// o apertura di menu, e con un timer di sicurezza.
/// </remarks>
internal sealed class CursorOverlay : Window
{
    // Opacità della freccia: 0,7 = 30% di trasparenza, per intravedere cosa c'è sotto.
    private const double ArrowOpacity = 0.7;

    private readonly DispatcherTimer keepOnTop = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private IntPtr hwnd;
    private IntPtr eventHook;
    private WinEventProc? eventProc;   // tenuto in un campo: il GC non deve raccoglierlo

    public CursorOverlay()
    {
        Title = "MonKey cursore";
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        CanResize = false;
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = 60;
        Height = 80;

        Content = new Avalonia.Controls.Shapes.Path
        {
            // Freccia classica, punta in (0,0).
            Data = Geometry.Parse("M0,0 L0,40 L11,30 L18,46 L25,43 L18,28 L32,28 Z"),
            Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x8C, 0x00)),
            Stroke = Brushes.White,
            StrokeThickness = 2,
            StrokeJoin = PenLineJoin.Round,
            RenderTransform = new ScaleTransform(1.5, 1.5),
            RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute),
            Margin = new Thickness(1),
            Opacity = ArrowOpacity,   // su tutta la freccia: il bordo bianco non si somma al riempimento
        };

        Opened += (_, _) =>
        {
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero) return;
            var ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE,
                new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_TRANSPARENT));

            // Avvisi di sistema dal cambio di finestra attiva all'apertura dei menu (0x0003-0x0006).
            eventProc = (_, _, _, _, _, _, _) => BringToFront();
            eventHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_MENUPOPUPSTART,
                IntPtr.Zero, eventProc, 0, 0, WINEVENT_OUTOFCONTEXT);

            keepOnTop.Tick += (_, _) => BringToFront();
            keepOnTop.Start();
            BringToFront();
        };

        Closed += (_, _) =>
        {
            keepOnTop.Stop();
            if (eventHook != IntPtr.Zero) UnhookWinEvent(eventHook);
        };
    }

    /// <summary>Porta la punta della freccia sul punto indicato (pixel fisici) e la rimette in cima.</summary>
    public void MoveTo(POINT tip)
    {
        if (hwnd == IntPtr.Zero)
        {
            Position = new PixelPoint(tip.X, tip.Y);   // prima dell'apertura: lo fa Avalonia
            return;
        }
        SetWindowPos(hwnd, HWND_TOPMOST, tip.X, tip.Y, 0, 0,
            SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_SHOWWINDOW);
    }

    private void BringToFront()
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_SHOWWINDOW);
    }
}
