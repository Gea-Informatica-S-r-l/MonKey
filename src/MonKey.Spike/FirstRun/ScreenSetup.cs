using Avalonia;
using Avalonia.Platform;
using Avalonia.Threading;
using MonKey.Spike.Native;
using static MonKey.Spike.FirstRun.ScreenSetupWindow;

namespace MonKey.Spike.FirstRun;

/// <summary>
/// Primi due passi del primo avvio, prima che esista la tastiera: su quale schermo va la tastiera e se il tocco
/// arriva su quello schermo. Una <see cref="ScreenSetupWindow"/> per schermo; alla fine lo schermo scelto va nelle
/// opzioni e <c>finished</c> riceve i suoi limiti. Voce e fine li mostra poi la tastiera (<see cref="ReadyView"/>).
/// </summary>
/// <remarks>
/// Il tocco: MonKey vede su quale finestra arriva. Sulla finestra dello schermo scelto è abbinato bene; su un'altra,
/// "Abbina il tocco" apre lo strumento di Windows. Senza schermi touch la prova si salta.
/// </remarks>
internal sealed class ScreenSetup
{
    // Dopo il tocco giusto, il cerchio verde resta un momento prima di passare alla voce.
    private static readonly TimeSpan SuccessPause = TimeSpan.FromSeconds(1.2);

    private readonly Settings settings;
    private readonly Action<PixelRect> finished;
    private readonly List<(ScreenSetupWindow Window, Screen Screen)> pages = new();
    private ScreenSetupWindow? chosen;
    private bool done;

    public ScreenSetup(Settings settings, Action<PixelRect> finished)
    {
        this.settings = settings;
        this.finished = finished;
    }

    public void Start()
    {
        // Gli schermi da sinistra a destra, numerati da 1. La prima finestra serve anche per leggerli.
        var first = new ScreenSetupWindow(1);
        var screens = first.Screens.All.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToList();
        for (int i = 0; i < screens.Count; i++)
        {
            var window = i == 0 ? first : new ScreenSetupWindow(i + 1);
            window.PlaceOn(screens[i].Bounds);
            window.TouchSeen += OnTouchSeen;
            // Una pagina chiusa a mano (Alt+F4) chiude tutto: MonKey non parte e la procedura riparte al prossimo avvio.
            window.Closed += (_, _) =>
            {
                if (done) return;
                done = true;
                CloseAll();
            };
            pages.Add((window, screens[i]));
        }

        if (pages.Count == 1)
        {
            chosen = pages[0].Window;
            StartTouchTest();
        }
        else
        {
            foreach (var (window, _) in pages)
                window.ShowChoice(() => { chosen = window; StartTouchTest(); });
        }
        foreach (var (window, _) in pages) window.Show();
    }

    private void StartTouchTest()
    {
        if (!WindowsTouchSetup.HasTouch) { Finish(); return; }
        ShowTouch(TouchState.Waiting, 0);
    }

    private void ShowTouch(TouchState state, int wrongScreen)
    {
        foreach (var (window, _) in pages)
        {
            window.TouchTestActive = state != TouchState.Success;
            window.ShowTouchTest(state, chosen!.Number, wrongScreen, Pair, Finish);
        }
    }

    private void OnTouchSeen(ScreenSetupWindow window)
    {
        if (window == chosen)
        {
            ShowTouch(TouchState.Success, 0);
            DispatcherTimer.RunOnce(Finish, SuccessPause);
        }
        else ShowTouch(TouchState.Wrong, window.Number);
    }

    /// <summary>Lo strumento di Windows, con le pagine nascoste perché non lo coprano; poi si riprova il tocco.</summary>
    private async void Pair()
    {
        foreach (var (window, _) in pages) window.Hide();
        await WindowsTouchSetup.PairAsync();
        if (done) return;
        foreach (var (window, _) in pages) window.Show();
        ShowTouch(TouchState.Waiting, 0);
    }

    private void Finish()
    {
        if (done || chosen == null) return;
        done = true;
        var screen = pages.First(p => p.Window == chosen).Screen;
        settings.KeyboardScreen = Settings.ScreenKey(screen.Bounds);
        finished(screen.Bounds);   // apre la tastiera prima di chiudere le pagine: l'app non resta senza finestre
        CloseAll();
    }

    private void CloseAll()
    {
        foreach (var (window, _) in pages.ToList()) window.Close();
    }
}
