// SendPage.Qsl.cs - QSL cards on the Send tab (0.9.0, designed with Dan, Dec 8, 2026).
//
//   - "QSL" is the last choice on the favourites row (shown once there's a card; right-click it to pick which card,
//     or to open the QSL Card Editor). Picking it sends the card instead of the picture: the card's background takes
//     the picture's place (the picture opened stays set aside, and comes back with any other choice), with the card's
//     items filled in and no other template.
//   - The card is never stretched: in a fixed mode it's filled to the frame and trimmed, centred (at most about 3%).
//   - %freq and %band need a frequency: the Frequency box is filled in from the radio when it can be read; if it
//     can't, one must be typed before the card can be sent. %mode is the mode it goes out in.
//   - After the card goes out, Log QSO opens, filled in (Cancel if you don't want to log it).

using Avalonia.Controls;
using RFpix.Imaging;
using RFpix.Logbook;
using RFpix.Settings;
using RFpix.Templates;

namespace RFpix.Views;

public partial class SendPage
{
    private bool _qsl;                    // sending a QSL card instead of the picture
    private DecodedPicture? _qslPicture;  // the card's background at 1280 x 992
    private string? _autoFreq;            // the frequency last filled in from the radio

    /// <summary>A QSL card was sent (the frequency in MHz, if known): the TX/RX page offers Log QSO.</summary>
    public event Action<double?>? QslSent;

    /// <summary>The picture being fitted and sent: the QSL card's background, the picture opened, or (a template
    /// chosen and no picture yet) the template on black (Dan, Dec 11, 2026).</summary>
    private DecodedPicture? Source => _qsl ? _qslPicture : _original ?? Blank;

    /// <summary>A template with no picture opened is shown and sent on this: black, 1280 × 960 (4:3, the shape of the
    /// analog modes, fitted down like any picture). Null without a template.</summary>
    private DecodedPicture? Blank => _original is null && _template is not null ? _blank ??= BlackPicture(1280, 960) : null;
    private DecodedPicture? _blank;

    public static DecodedPicture BlackPicture(int width, int height)
    {
        var bgra = new byte[width * height * 4];
        for (int i = 3; i < bgra.Length; i += 4) bgra[i] = 255;   // opaque black
        return new DecodedPicture(width, height, bgra);
    }

    /// <summary>The name it's sent and saved under: a template sent on its own goes by the template's name.</summary>
    private string PictureName => _qsl ? "QSL"
        : _original is null && _template is not null ? RFpix.Send.PictureFitter.BaseName(_template.Name + ".png") : _baseName;

    /// <summary>Fixed frames: a QSL card is always filled and trimmed, never shown whole with bars.</summary>
    private bool FitWhole => !_qsl && WholeButton.IsChecked == true;

    /// <summary>The card QSL sends: the one picked (right-click QSL), else the first.</summary>
    private static OverlayTemplate? ChosenCard(List<OverlayTemplate> cards) =>
        cards.FirstOrDefault(c => c.Name == AppSettings.Current.QslCard) ?? cards.FirstOrDefault();

    private void UseQsl()
    {
        if (ChosenCard(QslCards.All()) is not { } card) return;
        _qsl = true;
        _template = card;
        _qslPicture = QslCards.Background(card);
        ResetAdjustments();
        ShowTemplate();
        _ = FillFrequencyAsync();
        Refit(auto: true);
    }

    /// <summary>The QSL choice at the end of the favourites row (once there's a card).</summary>
    private void AddQslButton()
    {
        var cards = QslCards.All();
        if (cards.Count == 0) return;
        var chosen = ChosenCard(cards);
        var button = new RadioButton { Content = "QSL", GroupName = "TemplateFavourites", IsChecked = _qsl };
        ToolTip.SetTip(button, $"Send your QSL card \"{chosen?.Name}\" instead of the picture, filled in with the contact. " +
                               "Right-click to pick another card, or to change them.");
        button.IsCheckedChanged += (_, _) =>
        {
            if (button.IsChecked == true && !_qsl) Avalonia.Threading.Dispatcher.UIThread.Post(UseQsl);
        };
        var menu = new ContextMenu();
        foreach (var card in cards)
        {
            var item = new MenuItem { Header = (card.Name == chosen?.Name ? "✓ " : "    ") + card.Name };
            item.Click += (_, _) =>
            {
                AppSettings.Current.QslCard = card.Name;
                AppSettings.Current.Save();
                if (_qsl) UseQsl(); else ShowTemplate();
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var editor = new MenuItem { Header = "QSL Card Editor…" };
        editor.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            await new QslCardsWindow(Fields()).ShowDialog(owner);
            if (_qsl && QslCards.All().Count > 0) UseQsl();
            else { if (_qsl) UseTemplate(null); else ShowTemplate(); }
        };
        menu.Items.Add(editor);
        button.ContextMenu = menu;
        FavouritesPanel.Children.Add(button);
    }

    // ---- the frequency (%freq, %band) and mode (%mode) ----

    /// <summary>The template uses %freq or %band: the Frequency box shows, and is needed to send.</summary>
    private bool NeedsFrequency => Layout is { } t && TemplateArrangement.WithTexts(AppSettings.Current, t).ShowsFrequency();

    /// <summary>The frequency typed (or read from the radio), in MHz; null if there isn't a valid one.</summary>
    private double? FrequencyMHz => LogQsoWindow.ParseFrequency(FreqBox.Text);

    /// <summary>Fills the Frequency box from the radio if it's connected and answers (the box is left as it is if it holds a
    /// frequency typed by hand). Without a radio, the box keeps what was typed.</summary>
    private async Task FillFrequencyAsync()
    {
        if (!NeedsFrequency || RFpix.Radio.RadioService.Current is not { } radio) return;
        double? hz = null;
        try { hz = await Task.Run(() => radio.ReadFrequency()); }
        catch (Exception) { return; }   // not answering: type it
        if (hz is not double h || h <= 0) return;
        string text = TemplateFields.FreqText(h / 1e6);
        string now = (FreqBox.Text ?? "").Trim();
        if (now.Length == 0 || now == _autoFreq || FrequencyMHz is null)
        {
            _autoFreq = text;
            if (now != text) FreqBox.Text = text;   // (its own change saves it and draws the card again)
        }
    }

    private void ShowBandText() =>
        FreqBandText.Text = FrequencyMHz is double mhz ? Bands.For(mhz) ?? "not a ham band" : "";

    /// <summary>The mode it goes out in, as a card shows it (%mode).</summary>
    private string ModeName() =>
        _hybrid ? $"RF-Hybrid {HybridSpeed.Name}"
        : _analog ? AnalogMode.Name
        : _fm ? $"RF-FM+ FM {SendingSettings().FmSpeed}"
        : "DRM";

    /// <summary>Sending a QSL card needs a frequency if it shows one: false (and says so) if there isn't one.</summary>
    private bool FrequencyReady()
    {
        if (!FreqField.IsVisible || FrequencyMHz is not null) return true;
        ShowStatus("Type the frequency (in MHz) in the Frequency box first: RFpix couldn't read it from the radio, and the card shows it.", problem: true);
        FreqBox.Focus();
        return false;
    }

    /// <summary>After a picture goes out: the contact's start, if it's the first picture to its call (Dec 12, 2026); after a
    /// QSL card, Log QSO too.</summary>
    private Action? AfterSending
    {
        get
        {
            var started = DateTime.UtcNow;
            bool qsl = _qsl;
            return () =>
            {
                RFpix.Logbook.Contact.Picture(RFpix.Logbook.Contact.Call, started);
                if (qsl) QslSent?.Invoke(FrequencyMHz);
            };
        }
    }
}
