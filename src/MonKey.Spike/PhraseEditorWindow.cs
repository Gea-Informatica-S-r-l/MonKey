using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonKey.Spike.Phrases;
using MonKey.Spike.Speech;

namespace MonKey.Spike;

/// <summary>
/// Modifica delle frasi pronte (✎ della pagina frasi): una finestra normale sullo schermo delle applicazioni,
/// che prende il fuoco, così si scrive con la tastiera fisica o con MonKey stessa.
/// </summary>
/// <remarks>
/// Si apre sul gruppo scelto nella pagina frasi, con una frase nuova in fondo e il cursore nella sua casella:
/// il caso più comune (aggiungere una frase) non chiede clic. Frecce su e giù nella casella scelgono l'elemento
/// precedente o successivo, così si gira anche senza puntatore.
/// A sinistra i gruppi, a destra le frasi del gruppo scelto. Sotto ogni elenco la casella per scrivere
/// l'elemento scelto e i comandi: aggiungi, elimina, sposta su, sposta giù (e ▶ per ascoltare la frase).
/// Comandi a sola icona, senza parole, come nel resto dell'app. Ogni modifica si salva subito e la pagina frasi
/// si aggiorna. Invio nella casella di una frase ne aggiunge una nuova sotto; nella casella del gruppo passa
/// alle frasi. Eliminare chiede un secondo clic entro qualche secondo (il tasto diventa rosso): non c'è annulla.
/// </remarks>
internal sealed class PhraseEditorWindow : Window
{
    private const double ListFontSize = 22;
    private const double BoxFontSize = 24;
    private const double CommandIconSize = 22;
    private const double CommandSize = 52;
    private static readonly TimeSpan DeleteConfirmTime = TimeSpan.FromSeconds(3);

    private static readonly IBrush DeleteArmedBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0x30, 0x30));

    private readonly PhraseBook book;
    private readonly ISpeech speech;
    private readonly List<PhraseGroup> groups;   // copia di lavoro: ogni modifica la ripassa a PhraseBook
    private readonly ObservableCollection<string> groupItems = new();
    private readonly ObservableCollection<string> phraseItems = new();
    private readonly ListBox groupList = new();
    private readonly ListBox phraseList = new();
    private readonly TextBox groupBox = new();
    private readonly TextBox phraseBox = new();
    private bool updating;   // le modifiche fatte da qui non devono rientrare dagli eventi

    public PhraseEditorWindow(PhraseBook book, ISpeech speech, PixelRect screen, int group)
    {
        this.book = book;
        this.speech = speech;
        groups = book.Groups.Select(g => new PhraseGroup { Name = g.Name, Phrases = g.Phrases.ToList() }).ToList();

        Title = "MonKey";
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x22));
        // Al centro dello schermo delle applicazioni, grande più di metà.
        WindowStartupLocation = WindowStartupLocation.Manual;
        var size = new PixelSize(screen.Width * 6 / 10, screen.Height * 7 / 10);
        Position = screen.Position + new PixelPoint((screen.Width - size.Width) / 2, (screen.Height - size.Height) / 2);
        Opened += (_, _) =>
        {
            var scaling = RenderScaling;
            Width = size.Width / scaling;
            Height = size.Height / scaling;
            StartNewPhrase(group);
        };

        groupList.ItemsSource = groupItems;
        phraseList.ItemsSource = phraseItems;
        foreach (var g in groups) groupItems.Add(g.Name);

        groupList.SelectionChanged += (_, _) => { if (!updating) ShowGroup(); };
        phraseList.SelectionChanged += (_, _) => { if (!updating) ShowPhrase(); };
        groupBox.TextChanged += (_, _) => { if (!updating) RenameGroup(); };
        phraseBox.TextChanged += (_, _) => { if (!updating) EditPhrase(); };
        groupBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) phraseBox.Focus();
            else if (e.Key is Key.Up or Key.Down) Step(groupList, e.Key == Key.Up ? -1 : +1);
            else return;
            e.Handled = true;
        };
        phraseBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { if (SelectedPhrase is { Length: > 0 }) AddPhrase(); }   // non una vuota dopo l'altra
            else if (e.Key is Key.Up or Key.Down) Step(phraseList, e.Key == Key.Up ? -1 : +1);
            else return;
            e.Handled = true;
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1*,2*"),
            Margin = new Thickness(24),
            ColumnSpacing = 24,
        };
        grid.Children.Add(Column(Icons.Folder, groupList, groupBox,
            Command(Icons.Add, AddGroup),
            DeleteCommand(DeleteGroup),
            Command(Icons.Up, () => MoveGroup(-1)),
            Command(Icons.Down, () => MoveGroup(+1))));
        var phrasesColumn = Column(Icons.Message, phraseList, phraseBox,
            Command(Icons.Add, AddPhrase),
            DeleteCommand(DeletePhrase),
            Command(Icons.Up, () => MovePhrase(-1)),
            Command(Icons.Down, () => MovePhrase(+1)),
            Command(Icons.Play, () => { if (SelectedPhrase is { } p) speech.Speak(p); }));
        Grid.SetColumn(phrasesColumn, 1);
        grid.Children.Add(phrasesColumn);
        Content = grid;
        ShowGroup();
    }

    /// <summary>
    /// Sceglie il gruppo (se non ci sono gruppi ne crea uno, da scrivere) e aggiunge una frase vuota in fondo,
    /// con il cursore nella casella. Una frase lasciata vuota non arriva alla tastiera.
    /// </summary>
    public void StartNewPhrase(int group)
    {
        if (groups.Count == 0)
        {
            AddGroup();
            return;
        }
        updating = true;
        groupList.SelectedIndex = Math.Clamp(group, 0, groups.Count - 1);
        updating = false;
        ShowGroup();
        if (SelectedGroup is { } g && g.Phrases.Count > 0 && g.Phrases[^1].Length == 0)
        {
            phraseList.SelectedIndex = g.Phrases.Count - 1;   // c'è già una frase nuova vuota: si usa quella
            phraseBox.Focus();
            return;
        }
        updating = true;
        phraseList.SelectedIndex = phraseItems.Count - 1;
        updating = false;
        AddPhrase();
    }

    /// <summary>Frecce su e giù nelle caselle: elemento precedente o successivo dell'elenco.</summary>
    private static void Step(ListBox list, int delta)
    {
        int count = list.ItemCount;
        if (count == 0) return;
        list.SelectedIndex = Math.Clamp(list.SelectedIndex + delta, 0, count - 1);
    }

    private PhraseGroup? SelectedGroup => groupList.SelectedIndex is int i && i >= 0 && i < groups.Count ? groups[i] : null;

    private string? SelectedPhrase =>
        SelectedGroup is { } g && phraseList.SelectedIndex is int i && i >= 0 && i < g.Phrases.Count ? g.Phrases[i] : null;

    // --- Disegno ------------------------------------------------------------

    /// <summary>Un elenco con l'icona in alto, la casella per scrivere e i comandi sotto.</summary>
    private static Control Column(string icon, ListBox list, TextBox box, params Control[] commands)
    {
        list.FontSize = ListFontSize;
        box.FontSize = BoxFontSize;
        box.Margin = new Thickness(0, 12, 0, 12);
        var header = new TextBlock
        {
            Text = icon,
            FontFamily = Icons.Font,
            FontSize = 28,
            Foreground = Brushes.Gray,
            Margin = new Thickness(4, 0, 0, 12),
        };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var c in commands) bar.Children.Add(c);

        var dock = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(bar, Dock.Bottom);
        DockPanel.SetDock(box, Dock.Bottom);
        dock.Children.Add(header);
        dock.Children.Add(bar);
        dock.Children.Add(box);
        dock.Children.Add(new Border
        {
            Child = list,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x34, 0x3A, 0x46)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
        });
        return dock;
    }

    private static Button Command(string icon, Action action)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = icon, FontFamily = Icons.Font, FontSize = CommandIconSize },
            Width = CommandSize,
            Height = CommandSize,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>Elimina: il primo clic arma il tasto (rosso), il secondo entro qualche secondo elimina.</summary>
    private static Button DeleteCommand(Action delete)
    {
        var button = Command(Icons.Delete, () => { });
        var timer = new DispatcherTimer { Interval = DeleteConfirmTime };
        void Disarm()
        {
            timer.Stop();
            button.ClearValue(BackgroundProperty);
        }
        timer.Tick += (_, _) => Disarm();
        button.Click += (_, _) =>
        {
            if (timer.IsEnabled)
            {
                Disarm();
                delete();
            }
            else
            {
                button.Background = DeleteArmedBrush;
                timer.Start();
            }
        };
        return button;
    }

    // --- Gruppi -------------------------------------------------------------

    private void ShowGroup()
    {
        updating = true;
        groupBox.Text = SelectedGroup?.Name ?? "";
        groupBox.IsEnabled = SelectedGroup != null;
        phraseItems.Clear();
        foreach (var p in SelectedGroup?.Phrases ?? []) phraseItems.Add(p);
        phraseList.SelectedIndex = phraseItems.Count > 0 ? 0 : -1;
        updating = false;
        ShowPhrase();
    }

    private void RenameGroup()
    {
        // TextChanged arriva anche dopo un testo messo da qui (in ritardo): conta solo un testo diverso.
        if (SelectedGroup is not { } g || g.Name == (groupBox.Text ?? "")) return;
        g.Name = groupBox.Text ?? "";
        ReplaceItem(groupList, groupItems, groupList.SelectedIndex, g.Name);
        Save();
    }

    private void AddGroup()
    {
        int at = groupList.SelectedIndex + 1;
        groups.Insert(at, new PhraseGroup());
        updating = true;
        groupItems.Insert(at, "");
        groupList.SelectedIndex = at;
        updating = false;
        ShowGroup();
        Save();
        groupBox.Focus();
    }

    private void DeleteGroup()
    {
        int i = groupList.SelectedIndex;
        if (i < 0 || i >= groups.Count) return;
        groups.RemoveAt(i);
        updating = true;
        groupItems.RemoveAt(i);
        groupList.SelectedIndex = Math.Min(i, groups.Count - 1);
        updating = false;
        ShowGroup();
        Save();
    }

    private void MoveGroup(int delta)
    {
        int i = groupList.SelectedIndex, j = i + delta;
        if (i < 0 || j < 0 || j >= groups.Count) return;
        (groups[i], groups[j]) = (groups[j], groups[i]);
        updating = true;
        groupItems.Move(i, j);
        groupList.SelectedIndex = j;
        updating = false;
        Save();
    }

    // --- Frasi --------------------------------------------------------------

    private void ShowPhrase()
    {
        updating = true;
        phraseBox.Text = SelectedPhrase ?? "";
        phraseBox.IsEnabled = SelectedPhrase != null;
        updating = false;
    }

    private void EditPhrase()
    {
        if (SelectedGroup is not { } g || SelectedPhrase is not { } old || old == (phraseBox.Text ?? "")) return;
        int i = phraseList.SelectedIndex;
        g.Phrases[i] = phraseBox.Text ?? "";
        ReplaceItem(phraseList, phraseItems, i, g.Phrases[i]);
        Save();
    }

    private void AddPhrase()
    {
        if (SelectedGroup is not { } g) return;
        int at = phraseList.SelectedIndex + 1;
        g.Phrases.Insert(at, "");
        updating = true;
        phraseItems.Insert(at, "");
        phraseList.SelectedIndex = at;
        updating = false;
        ShowPhrase();
        Save();
        phraseBox.Focus();
    }

    private void DeletePhrase()
    {
        if (SelectedGroup is not { } g || SelectedPhrase == null) return;
        int i = phraseList.SelectedIndex;
        g.Phrases.RemoveAt(i);
        updating = true;
        phraseItems.RemoveAt(i);
        phraseList.SelectedIndex = Math.Min(i, g.Phrases.Count - 1);
        updating = false;
        ShowPhrase();
        Save();
    }

    private void MovePhrase(int delta)
    {
        if (SelectedGroup is not { } g) return;
        int i = phraseList.SelectedIndex, j = i + delta;
        if (i < 0 || j < 0 || j >= g.Phrases.Count) return;
        (g.Phrases[i], g.Phrases[j]) = (g.Phrases[j], g.Phrases[i]);
        updating = true;
        phraseItems.Move(i, j);
        phraseList.SelectedIndex = j;
        updating = false;
        Save();
    }

    // --- Comuni -------------------------------------------------------------

    /// <summary>Aggiorna la riga dell'elenco mentre si scrive, senza perdere la selezione.</summary>
    private void ReplaceItem(ListBox list, ObservableCollection<string> items, int index, string text)
    {
        updating = true;
        items[index] = text;
        list.SelectedIndex = index;
        updating = false;
    }

    /// <summary>Ripassa tutto a PhraseBook, che salva e aggiorna la pagina frasi (vuoti esclusi).</summary>
    private void Save() =>
        book.Replace(groups
            .Where(g => !string.IsNullOrWhiteSpace(g.Name))
            .Select(g => new PhraseGroup
            {
                Name = g.Name.Trim(),
                Phrases = g.Phrases.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList(),
            }));
}
