using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace MonKey.Spike.Keyboard;

/// <summary>
/// Disegna la pagina corrente su una griglia 8 x 4 e la ridisegna a ogni cambio di stato
/// (pagina, variante dei simboli, modificatori, Fn).
/// </summary>
internal sealed class KeyboardView : Grid
{
    private const double KeyGap = 6;   // metà dello spazio fra due tasti

    private static readonly IBrush KeypadBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x36, 0x48));
    private static readonly IBrush ToggleBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x4E, 0x8C));
    private static readonly IBrush OnceBrush = new SolidColorBrush(Color.FromRgb(0x2F, 0x6F, 0xD6));
    private static readonly IBrush LockedBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x82, 0x2B));

    private readonly KeyboardController controller;
    private bool renderQueued;

    public KeyboardView(KeyboardController controller)
    {
        this.controller = controller;
        ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*,*");
        RowDefinitions = new RowDefinitions("*,*,*,*");

        // Il ridisegno si fa dopo il Click: il tasto toccato non sparisce mentre gestisce il suo evento.
        controller.State.Changed += () =>
        {
            if (renderQueued) return;
            renderQueued = true;
            Dispatcher.UIThread.Post(Render);
        };
        Render();
    }

    private void Render()
    {
        renderQueued = false;
        Children.Clear();
        foreach (var key in KeyboardLayouts.For(controller))
            Children.Add(CreateKey(key));
    }

    private static Button CreateKey(KeyDef def)
    {
        var key = new Button
        {
            Content = def.Label,
            FontSize = def.FontSize,
            FontWeight = def.Style == KeyStyle.Label ? FontWeight.Normal : FontWeight.Medium,
            Focusable = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
        };

        switch (def.Style)
        {
            case KeyStyle.Keypad: key.Background = KeypadBrush; break;
            case KeyStyle.Toggle: key.Background = ToggleBrush; key.Foreground = Brushes.White; break;
            case KeyStyle.ModifierOnce: key.Background = OnceBrush; key.Foreground = Brushes.White; break;
            case KeyStyle.ModifierLocked: key.Background = LockedBrush; key.Foreground = Brushes.Black; break;
            case KeyStyle.Label: key.Foreground = Brushes.LightGray; break;
        }

        key.Click += (_, _) => def.Press();
        SetRow(key, def.Row);
        SetColumn(key, def.Column);
        SetColumnSpan(key, def.Span);
        return key;
    }
}
