// RadioPage.axaml.cs - the code half of the Radio page.
//
// What happens here:
//   1. The radio list, COM ports and baud rates are filled in, and the saved settings shown.
//   2. Picking a radio fills in the settings that suit it (e.g. the IC-9700's CI-V address).
//   3. Connect saves the settings and opens the radio through Hamlib (in the background:
//      a radio that doesn't answer can take a few seconds to time out). The connection
//      belongs to RadioService, so the Send page uses it too (and may open it itself).
//   4. While connected, the frequency and mode are read once a second.
//   5. Test PTT keys the transmitter for 2 seconds (switching to data mode first if that's
//      ticked) and then releases it, reporting each step.
//   6. The IC-9700's data-mode box is saved and used the moment it's changed, connected or not.
//      Everything else is saved as it's changed (so Send uses what the page shows, even
//      without connecting first), and can't change while connected.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using RFpix.Diagnostics;
using RFpix.Radio;
using RFpix.Settings;

namespace RFpix.Views;

public partial class RadioPage : UserControl, IDisposable
{
    /// <summary>Under the Test PTT note: the Settings page puts the sound devices here.</summary>
    public Panel Below => BelowPanel;

    private static RadioConnection? Connection => RadioService.Current;
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _busy;       // a radio command is running in the background
    private bool _loading;    // filling in the controls, so changes aren't "the user picked"
    private bool _ready;      // the saved settings are shown, so changes can be saved

    public RadioPage()
    {
        InitializeComponent();
        RadioBox.ItemsSource = RadioChoices.All;
        ModelBox.ItemsSource = HamlibModels.All();   // every radio Hamlib knows, for "Other radio"
        BaudBox.ItemsSource = RadioChoices.BaudRates;
        _pollTimer.Tick += async (_, _) => await PollAsync();
        RadioService.Changed += OnConnectionChanged;
        RadioService.KeyedTooLong += OnKeyedTooLong;
        LoadPorts();
        ShowSettings(AppSettings.Current.Radio);

        // Any change on the page is saved at once (the radio drop-down saves in OnRadioChanged).
        ModelBox.TextChanged += (_, _) => SaveSettings();
        PortBox.SelectionChanged += (_, _) => SaveSettings();
        BaudBox.SelectionChanged += (_, _) => SaveSettings();
        CivBox.TextChanged += (_, _) => SaveSettings();
        AddressBox.TextChanged += (_, _) => SaveSettings();
        HandshakeBox.SelectionChanged += (_, _) => SaveSettings();
        DataBitsBox.SelectionChanged += (_, _) => SaveSettings();
        StopBitsBox.SelectionChanged += (_, _) => SaveSettings();
        foreach (var ptt in new[] { PttCat, PttRts, PttDtr, PttVox })
            ptt.IsCheckedChanged += (_, _) => SaveSettings();
        _ready = true;
    }

    // Any setting changed on the page: save it, so Send (which connects by itself) uses it.
    private void SaveSettings()
    {
        if (!_ready || _loading || Connection is not null) return;
        AppSettings.Current.Radio = ReadSettings();
        AppSettings.Current.Save();
    }

    // ---- showing and reading the settings ----

    private void ShowSettings(RadioSettings s)
    {
        _loading = true;
        RadioBox.SelectedItem = RadioChoices.Find(s.Choice);
        var model = s.OtherModel > 0 ? HamlibModels.Find(s.OtherModel) : null;
        ModelBox.SelectedItem = model;
        ModelBox.Text = model?.ToString() ?? (s.OtherModel > 0 ? s.OtherModel.ToString() : "");
        BaudBox.SelectedItem = RadioChoices.BaudRates.Contains(s.BaudRate) ? s.BaudRate : 38400;
        CivBox.Text = s.CivAddress ?? "";
        HandshakeBox.SelectedItem = HandshakeBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == s.Handshake)
                                    ?? HandshakeBox.Items.OfType<ComboBoxItem>().First();
        SelectTag(DataBitsBox, s.DataBits);
        SelectTag(StopBitsBox, s.StopBits);
        var choice = RadioChoices.Find(s.Choice);
        if (choice.Connection == "network") AddressBox.Text = s.Port ?? "";
        else SelectPort(s.Port);
        ShowPtt(s.Ptt);
        DataModeBox.IsChecked = s.DataModeForTransmit;
        FmBoostBox.IsChecked = s.FmPreEmphasis;
        _loading = false;
        UpdateVisibility();
    }

    private RadioSettings ReadSettings()
    {
        var choice = (RadioBox.SelectedItem as RadioChoice) ?? RadioChoices.Find("none");
        return new RadioSettings
        {
            Choice = choice.Id,
            OtherModel = ModelBox.SelectedItem is HamlibModel picked ? picked.Number : HamlibModels.NumberFrom(ModelBox.Text) ?? 0,
            Port = choice.Connection == "network" ? AddressBox.Text?.Trim() : (PortBox.SelectedItem as SerialPortInfo)?.Name,
            BaudRate = BaudBox.SelectedItem is int baud ? baud : 38400,
            CivAddress = string.IsNullOrWhiteSpace(CivBox.Text) ? null : CivBox.Text.Trim(),
            Handshake = choice.Id == "other" && HandshakeBox.SelectedItem is ComboBoxItem { Tag: string tag } ? tag : "Default",
            DataBits = choice.Id == "other" && DataBitsBox.SelectedItem is ComboBoxItem { Tag: string bits } ? bits : "Default",
            StopBits = choice.Id == "other" && StopBitsBox.SelectedItem is ComboBoxItem { Tag: string stops } ? stops : "Default",
            Ptt = PttVox.IsChecked == true ? PttMethod.Vox
                : PttRts.IsChecked == true ? PttMethod.Rts
                : PttDtr.IsChecked == true ? PttMethod.Dtr
                : PttMethod.Cat,
            DataModeForTransmit = DataModeBox.IsChecked == true && RadioChoices.CanSwitchDataMode(choice.Id),
            FmPreEmphasis = FmBoostBox.IsChecked != false,
        };
    }

    private void ShowPtt(PttMethod ptt)
    {
        PttCat.IsChecked = ptt == PttMethod.Cat;
        PttRts.IsChecked = ptt == PttMethod.Rts;
        PttDtr.IsChecked = ptt == PttMethod.Dtr;
        PttVox.IsChecked = ptt == PttMethod.Vox;
    }

    // Picking a radio fills in what suits it.
    private void OnRadioChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || RadioBox.SelectedItem is not RadioChoice choice) return;
        if (choice.BaudRate > 0) BaudBox.SelectedItem = choice.BaudRate;
        CivBox.Text = choice.CivAddress ?? "";
        ShowPtt(choice.Ptt);
        DataModeBox.IsChecked = choice.DataMode;
        if (choice.Connection == "network")
            AddressBox.Text = choice.Id switch
            {
                "flrig" => "localhost:12345",
                RadioChoices.HrdId => "localhost:7809",
                RadioChoices.OtherNetworkId => "localhost:5002",
                _ => "localhost:4532",
            };
        UpdateVisibility();
        SaveSettings();
    }

    // The FM treble-boost box counts at once (it's read as each transmission is prepared).
    private void OnFmBoostChanged(object? sender, RoutedEventArgs e)
    {
        if (_loading || StatusText is null) return;
        AppSettings.Current.Radio.FmPreEmphasis = FmBoostBox.IsChecked == true;
        AppSettings.Current.Save();
    }

    // The data-mode box counts at once: saved, and used by the open connection from its next transmission.
    private void OnDataModeChanged(object? sender, RoutedEventArgs e)
    {
        if (_loading || StatusText is null) return;
        bool on = DataModeBox.IsChecked == true;
        AppSettings.Current.Radio.DataModeForTransmit = on;
        AppSettings.Current.Save();
        if (Connection is { } radio)
        {
            radio.DataModeForTransmit = on;
            ShowStatus(on ? "Data mode switching is on, from the next transmission." : "Data mode switching is off.", problem: false);
        }
    }

    // Picks the item whose Tag is the setting, or the first ("Default").
    private static void SelectTag(ComboBox box, string? tag) =>
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == tag) ?? box.Items.OfType<ComboBoxItem>().First();

    private void UpdateVisibility()
    {
        var choice = (RadioBox.SelectedItem as RadioChoice) ?? RadioChoices.Find("none");
        RadioHint.Text = choice.Hint;
        ModelPanel.IsVisible = RadioChoices.UsesHamlibModel(choice.Id);
        SerialPanel.IsVisible = choice.Connection == "serial";
        CivPanel.IsVisible = choice.Id is "ic9700" or "other";
        HandshakePanel.IsVisible = choice.Id == "other";
        DataBitsPanel.IsVisible = StopBitsPanel.IsVisible = choice.Id == "other";
        BaudPanel.IsVisible = choice.Id != RadioChoices.PttPortId;   // a PTT port only switches a line
        NetworkPanel.IsVisible = choice.Connection == "network";
        // RTS and DTR are lines on a COM port; without radio control only VOX is possible. A PTT port only: RTS or DTR.
        bool pttOnly = choice.Id == RadioChoices.PttPortId;
        PttRts.IsEnabled = PttDtr.IsEnabled = choice.Connection == "serial";
        PttCat.IsEnabled = choice.Connection != "none" && !pttOnly;
        PttVox.IsEnabled = !pttOnly;
        if (pttOnly && PttRts.IsChecked != true && PttDtr.IsChecked != true) ShowPtt(PttMethod.Rts);
        // Data mode switching: the IC-9700 by its own commands, the FT-991A by Hamlib's data modes,
        // or any radio HRD has a data button for.
        DataModeBox.IsVisible = RadioChoices.CanSwitchDataMode(choice.Id);
        DataModeBox.Content = choice.Id switch
        {
            RadioChoices.HrdId => "Switch the radio to data mode while transmitting (through HRD: USB → USB-D, FM → FM-D), and back afterwards",
            "ft991a" => "Switch the FT-991A to data mode while transmitting (FM → DATA-FM, USB → DATA-USB, LSB → DATA-LSB), and back afterwards",
            _ => "Switch the IC-9700 to data mode while transmitting (FM → FM-D, USB → USB-D), and back afterwards",
        };
        // The FM treble boost needs to read the radio's mode, so only with radio control.
        FmBoostBox.IsVisible = choice.Connection != "none" && !pttOnly;
        ConnectButton.IsEnabled = choice.Connection != "none" || Connection is not null;
        if (choice.Connection == "none") { ShowPtt(PttMethod.Vox); DataModeBox.IsChecked = false; }
    }

    private void LoadPorts()
    {
        string? selected = (PortBox.SelectedItem as SerialPortInfo)?.Name ?? AppSettings.Current.Radio.Port;
        bool loading = _loading;
        _loading = true;   // refreshing the list isn't a new choice (and an unplugged port stays saved)
        PortBox.ItemsSource = SerialPorts.List();
        SelectPort(selected);
        _loading = loading;
    }

    private void SelectPort(string? name) =>
        PortBox.SelectedItem = (PortBox.ItemsSource as IEnumerable<SerialPortInfo>)?.FirstOrDefault(p => p.Name == name);

    private void OnRefreshPortsClick(object? sender, RoutedEventArgs e) => LoadPorts();

    // ---- connecting ----

    private async void OnConnectClick(object? sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (Connection is not null)
        {
            await DisconnectAsync("Disconnected.", _stillKeyed);
            return;
        }

        var settings = ReadSettings();
        AppSettings.Current.Radio = settings;
        AppSettings.Current.Save();

        _busy = true;
        ConnectButton.IsEnabled = false;
        ShowStatus("Connecting…", problem: false);
        try
        {
            await RadioService.ConnectAsync(settings);
            ShowStatus(RadioService.Current?.HrdRadio is { } hrdRadio
                ? $"Connected to Ham Radio Deluxe, which is controlling the {hrdRadio}."
                : $"Connected to the {RadioChoices.Find(settings.Choice).Name}.", problem: false);
        }
        catch (RadioException ex)
        {
            ShowStatus(ex.Message, problem: true);
        }
        finally
        {
            _busy = false;
            UpdateButtons();
        }
        await PollAsync();
    }

    private bool _stillKeyed;   // Disconnect was clicked, but the radio wouldn't un-key: clicking again disconnects anyway

    private async Task DisconnectAsync(string message, bool evenIfKeyed = false)
    {
        _busy = true;
        _stillKeyed = false;
        UpdateButtons();
        if (Connection is { IsKeyed: true }) ShowStatus("Un-keying the radio…", problem: false);
        try
        {
            await RadioService.DisconnectAsync(evenIfKeyed);   // releases PTT, restores the mode
        }
        catch (RadioException ex)
        {
            _stillKeyed = true;
            ShowStatus(ex.Message + " To disconnect anyway, click Disconnect again.", problem: true);
            return;
        }
        finally
        {
            _busy = false;
            UpdateButtons();
        }
        _pollTimer.Stop();
        FrequencyText.Text = "";
        ShowStatus(message, problem: false);
        UpdateButtons();
    }

    // The connection opened or closed, here or on another page (Send connects by itself).
    private void OnConnectionChanged() => Dispatcher.UIThread.Post(() =>
    {
        if (Connection is not null)
        {
            if (!_pollTimer.IsEnabled) _pollTimer.Start();
        }
        else
        {
            _pollTimer.Stop();
            FrequencyText.Text = "";
        }
        UpdateButtons();
    });

    private void OnKeyedTooLong() => Dispatcher.UIThread.Post(() =>
        ShowStatus("The transmit time limit was reached, so RFpix released the transmitter.", problem: true));

    private void UpdateButtons()
    {
        bool connected = Connection is not null;
        ConnectButton.Content = connected ? "Disconnect" : "Connect";
        ConnectButton.IsEnabled = !_busy && (connected || (RadioBox.SelectedItem as RadioChoice)?.Connection != "none");
        TestPttButton.IsEnabled = connected && !_busy;
        // The settings can't change under an open connection.
        RadioBox.IsEnabled = SerialPanel.IsEnabled = NetworkPanel.IsEnabled = ModelPanel.IsEnabled = PttPanel.IsEnabled = !connected;
    }

    // ---- frequency and mode, once a second ----

    private bool _pollFailing;   // said once in the log

    private async Task PollAsync()
    {
        if (_busy || Connection is not { } radio) return;
        if (radio.PttOnly) { FrequencyText.Text = "PTT port only: no frequency or mode to show"; return; }
        _busy = true;
        try
        {
            var (hz, mode) = await Task.Run(() => (radio.ReadFrequency(), radio.ReadMode()));
            FrequencyText.Text = $"{RadioConnection.FormatFrequency(hz)}   {RadioConnection.ModeName(mode)}";
            _pollFailing = _stillKeyed = false;
        }
        catch (RadioException ex) when (radio.IsKeyed || SendSupport.IsSending)
        {
            // Never disconnect while transmitting: the connection is what un-keys the radio (code review, Dec 23, 2026).
            // The next look tries again; once un-keyed, a radio that still doesn't answer is disconnected as below.
            if (!_pollFailing) AppLog.Info("Radio", $"The radio didn't answer while transmitting; staying connected so it can be un-keyed. ({ex.Message})");
            _pollFailing = true;
            return;
        }
        catch (RadioException ex)
        {
            await DisconnectAsync("Lost contact with the radio. " + ex.Message);
            if (!_stillKeyed) ShowStatus("Lost contact with the radio. " + ex.Message, problem: true);
        }
        finally
        {
            _busy = false;
            UpdateButtons();
        }
    }

    // ---- the PTT test ----

    private async void OnTestPttClick(object? sender, RoutedEventArgs e)
    {
        if (_busy || Connection is not { } radio) return;
        var settings = AppSettings.Current.Radio;
        _busy = true;
        UpdateButtons();
        try
        {
            ShowStatus(settings.Keying() == PttMethod.Vox
                ? "VOX: RFpix sends no key command" + (radio.DataModeForTransmit ? ", only switching data mode for 2 seconds…" : ". To check VOX trips, send a test from the Beta Testing page.")
                : "Transmitting for 2 seconds…", problem: false);

            // Key with a 5-second limit: even if something below went wrong, the radio is released.
            await Task.Run(() => radio.Key(TimeSpan.FromSeconds(5)));
            await Task.Delay(TimeSpan.FromSeconds(2));
            await Task.Run(radio.Unkey);

            string modes = radio.DataModeForTransmit && radio.LastDataModeReport.Length > 0
                ? $" Data mode: {radio.LastDataModeReport}." : "";
            ShowStatus(settings.Keying() == PttMethod.Vox
                ? $"Done.{modes}"
                : $"Done: keyed for 2 seconds and released.{modes} Did the radio show TX?", problem: false);
        }
        catch (RadioException ex)
        {
            ShowStatus(ex.Message, problem: true);
            try { await Task.Run(radio.Unkey); } catch (RadioException) { }
        }
        finally
        {
            _busy = false;
            UpdateButtons();
        }
    }

    private void ShowStatus(string message, bool problem) => StatusLine.Show(StatusText, message, problem, "Radio");

    public void Dispose()
    {
        _pollTimer.Stop();
        RadioService.Changed -= OnConnectionChanged;
        RadioService.KeyedTooLong -= OnKeyedTooLong;
        // MainWindow closes the connection itself (RadioService.Close) when RFpix closes.
    }
}
