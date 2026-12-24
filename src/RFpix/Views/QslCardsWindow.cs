// QslCardsWindow.cs - your QSL cards (0.9.0): opened by "QSL Card Editor" at the bottom of the Template window.
// Up to four cards, each shown filled in with a sample contact: New card…, Edit… (the template editor in its QSL
// mode), Delete, and "Send this one", the card the Send tab's QSL choice sends.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public sealed class QslCardsWindow : Window
{
    private readonly TemplateFields _fields;
    private readonly WrapPanel _tiles = new();
    private readonly Button _new = new() { Content = "New card…" };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    public QslCardsWindow(TemplateFields fields)
    {
        _fields = fields with { Preview = true };
        Title = "RFpix – QSL cards";
        Width = 880;
        Height = 700;
        MinWidth = 560;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime { MainWindow: { } main })
            Icon = main.Icon;

        var close = new Button { Content = "Close", MinWidth = 90, IsCancel = true };
        close.Click += (_, _) => Close();
        _new.Click += async (_, _) => await EditAsync(null);
        ToolTip.SetTip(_new, $"Make a QSL card (up to {QslCards.Most}), starting from a plain one with the contact's details on it.");

        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        bottom.Children.Add(_new);
        var status = new ErrorLine { Children = { _status }, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(status, 1);
        bottom.Children.Add(status);
        Grid.SetColumn(close, 2);
        bottom.Children.Add(close);

        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), RowSpacing = 12, Margin = new Thickness(18) };
        var top = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "QSL cards", FontSize = 18, FontWeight = FontWeight.SemiBold },
                new TextBlock
                {
                    Classes = { "Hint" }, TextWrapping = TextWrapping.Wrap,
                    Text = $"Up to {QslCards.Most} cards, sent with QSL on the Send tab as the last picture of a QSO, filled in with the contact: " +
                           "their call, the time (UTC), frequency, band, mode and report. Each is shown here with a made-up contact. " +
                           "★ marks the one QSL sends (right-click QSL on the Send tab to switch).",
                },
            },
        };
        layout.Children.Add(top);
        var scroll = new ScrollViewer { Content = _tiles };
        Grid.SetRow(scroll, 1);
        layout.Children.Add(scroll);
        Grid.SetRow(bottom, 2);
        layout.Children.Add(bottom);
        Content = layout;
        Fill();
    }

    private void Fill()
    {
        _tiles.Children.Clear();
        var cards = QslCards.All();
        var settings = AppSettings.Current;
        string? sent = cards.Any(c => c.Name == settings.QslCard) ? settings.QslCard : cards.FirstOrDefault()?.Name;
        foreach (var card in cards) _tiles.Children.Add(Tile(card, card.Name == sent));
        _new.IsEnabled = cards.Count < QslCards.Most;
        if (cards.Count == 0) _status.Text = "No QSL cards yet: click New card… to make one.";
        else if (cards.Count >= QslCards.Most) _status.Text = $"That's {QslCards.Most} cards, the most: delete one to make another.";
        else _status.Text = "";
    }

    private Control Tile(OverlayTemplate card, bool sent)
    {
        var image = new Image { Width = 384, Height = 384.0 * QslCards.Height / QslCards.Width, Stretch = Stretch.Uniform };
        _ = ShowAsync(image, card);
        var edit = new Button { Content = "Edit…" };
        edit.Click += async (_, _) => await EditAsync(card);
        var use = new Button { Content = "Send this one", IsEnabled = !sent };
        ToolTip.SetTip(use, "The card QSL sends on the Send tab.");
        use.Click += (_, _) =>
        {
            AppSettings.Current.QslCard = card.Name;
            AppSettings.Current.Save();
            Fill();
        };
        var delete = new Button { Content = "Delete" };
        bool armed = false;
        delete.Click += (_, _) =>
        {
            if (!armed) { armed = true; delete.Content = "Click again to delete"; return; }
            try
            {
                QslCards.Delete(card);
                if (AppSettings.Current.QslCard == card.Name) { AppSettings.Current.QslCard = null; AppSettings.Current.Save(); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StatusLine.Show(_status, $"Couldn't delete it: {ex.Message}", problem: true, "QSL cards"); }
            Fill();
        };
        return new Border
        {
            Margin = new Thickness(0, 0, 14, 14), Padding = new Thickness(8), CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(sent ? 2 : 1),
            BorderBrush = sent ? Brushes.Orange : Brushes.Gray,
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    image,
                    new TextBlock { Text = (sent ? "★ " : "") + card.Name, FontWeight = FontWeight.SemiBold },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { edit, use, delete } },
                },
            },
        };
    }

    private async Task ShowAsync(Image image, OverlayTemplate card)
    {
        var drawn = await Task.Run(() => QslCards.Drawn(card, _fields));
        image.Source = Bitmaps.From(drawn);
    }

    /// <summary>The template editor in its QSL mode, for a card (null: a new one).</summary>
    private async Task EditAsync(OverlayTemplate? card)
    {
        if (card is null)
        {
            var names = QslCards.All().Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string name = "My QSL card";
            for (int n = 2; names.Contains(name); n++) name = $"My QSL card {n}";
            card = QslCards.Starter(name);
        }
        var editor = new TemplateEditorWindow(card, QslCards.Background(card), _fields);
        await editor.ShowDialog(this);
        Fill();
    }
}
