// AlphaTestingPage.axaml.cs - the code half of the Beta Testing page (the test transmissions).
//
// What happens here:
//   1. The test transmissions are listed, each with how long it takes; picking one
//      shows its picture.
//   2. The level is remembered between runs; the callsign is set in Settings (Operator tab). The sound output is the one
//      chosen in Settings (Radio tab), the keying on its Radio tab; a line beside Send says which.
//   3. Send: make the HamDRM sound (in the background, about a second), connect to
//      the radio if Settings hasn't already (and keying needs it), then key,
//      play and un-key (Transmission.SendAsync). Send becomes Stop meanwhile, and the
//      level slider still works: the sound follows it as it plays.
//   4. Save as sound file: the same sound, written to a WAV file instead.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using RFpix.Audio;
using RFpix.HamDrm;
using RFpix.Radio;
using RFpix.Send;
using RFpix.Settings;

namespace RFpix.Views;

/// <summary>One line of the test list.</summary>
public sealed record TestListItem(TestTransmission Test, string Title, string Detail);

public partial class AlphaTestingPage : UserControl, IDisposable
{
    private readonly IAudioOutput _output = AudioSystem.CreateOutput();
    private CancellationTokenSource? _sending;   // set while sending; cancelling it = Stop
    private bool _loading;
    private double _gain;   // the slider's level as a multiplier, read by the sound as it plays

    public AlphaTestingPage()
    {
        InitializeComponent();
        if (!OperatingSystem.IsWindows() && LevelHint.Text is { } level)
            LevelHint.Text = level.Replace("the radio's Windows volume",
                OperatingSystem.IsMacOS() ? "the radio's volume in the Mac's Sound settings" : "the radio's volume in the sound settings");
        _loading = true;
        TestList.ItemsSource = TestTransmissions.Everything.Select(t => new TestListItem(t,
            $"Test {t.Number}: {t.Purpose}", $"{t.SettingsText}  ·  {Duration(t)}")).ToList();
        LevelSlider.Value = Math.Clamp(Math.Round(AppSettings.Current.TransmitLevelDb), LevelSlider.Minimum, 0);
        LevelText.Text = LevelLabel;
        _gain = Gain;
        CwBox.IsChecked = AppSettings.Current.TestCw;
        _loading = false;
        // The sound output and keying are set on other pages: show them whenever this tab appears.
        AppSettings.TransmitLevelChanged += ShowShared;   // the level moved on the other page
        TestList.SelectedIndex = 0;
    }

    /// <summary>The test's sound, with the CW ID after it if ticked (0.9.0).</summary>
    private static float[] TestSound(TestTransmission test, string call) =>
        AppSettings.Current.TestCw ? MorseCode.AfterPicture(test.Audio(call), call) : test.Audio(call);

    private void OnCwChanged(object? sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppSettings.Current.TestCw = CwBox.IsChecked == true;
        AppSettings.Current.Save();
    }

    /// <summary>How long a test takes on the air, e.g. "41 s".</summary>
    private static string Duration(TestTransmission t)
    {
        return $"{t.Duration.TotalSeconds:0} s";
    }

    private TestTransmission? Selected => (TestList.SelectedItem as TestListItem)?.Test;

    private void OnTestChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (Selected is not { } test) return;
        using var stream = new MemoryStream(test.Picture());
        var old = Preview.Source as IDisposable;
        Preview.Source = new Bitmap(stream);
        old?.Dispose();
    }

    // ---- remembered choices ----


    /// <summary>The level is shared with the Send tab, the callsign set in Settings: show them as they are now.</summary>
    private void ShowShared()
    {
        _loading = true;
        LevelSlider.Value = Math.Clamp(Math.Round(AppSettings.Current.TransmitLevelDb), LevelSlider.Minimum, 0);
        LevelText.Text = LevelLabel;
        _gain = Gain;
        CwBox.IsChecked = AppSettings.Current.TestCw;
        _loading = false;
    }

    private void OnLevelChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (LevelText is null) return;   // still being built
        LevelText.Text = LevelLabel;
        Volatile.Write(ref _gain, Gain);   // a transmission in progress follows the slider at once
        if (_loading) return;
        AppSettings.Current.TransmitLevelDb = LevelSlider.Value;
        AppSettings.Current.Save();
        AppSettings.RaiseTransmitLevelChanged();
    }

    private string LevelLabel => SendSupport.LevelLabel(LevelSlider.Value);

    /// <summary>The level as a multiplier: 0 dB = 1, -20 dB = 0.1.</summary>
    private double Gain => SendSupport.Gain(LevelSlider.Value);

    // ---- sending ----

    private async void OnSendClick(object? sender, RoutedEventArgs e)
    {
        if (_sending is not null)   // the button says Stop
        {
            _sending.Cancel();
            ShowStatus("Stopping…", problem: false);
            return;
        }
        if (Selected is not { } test) return;
        string call = SendSupport.Callsign;
        if (SendSupport.Problem(_output, call) is { } problem) { ShowStatus(problem, problem: true); return; }

        _sending = new CancellationTokenSource();
        var cancel = _sending.Token;
        SendButton.Content = "Stop";
        SaveButton.IsEnabled = TestList.IsEnabled = false;
        Progress.Value = 0;
        Progress.IsVisible = true;
        try
        {
            // Noted as sent, so a request for its missing pieces (BSR) can be answered from here.
            // (RF-Hybrid has no missing pieces to ask for, and no FM treble boost: it's for HF.)
            if (test.Hybrid is null) test.RecordSent(SentLog.Current);
            await SendSupport.SendSoundAsync(() => TestSound(test, call), $"test {test.Number}", _output,
                () => Volatile.Read(ref _gain), m => ShowStatus(m, problem: false),
                new Progress<double>(f => Progress.Value = f), cancel, hamDrm: test.Hybrid is null);
            ShowStatus($"Sent test {test.Number} as {call}" + (AppSettings.Current.TestCw ? ", with your callsign in CW after it." : "."), problem: false);
        }
        catch (OperationCanceledException)
        {
            ShowStatus("Stopped. The transmitter is released.", problem: false);
        }
        catch (Exception ex) when (ex is AudioException or RadioException)
        {
            ShowStatus(ex.Message, problem: true);
        }
        finally
        {
            _sending.Dispose();
            _sending = null;
            SendButton.Content = "Send";
            SaveButton.IsEnabled = TestList.IsEnabled = true;
            Progress.IsVisible = false;
        }
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (Selected is not { } test || TopLevel.GetTopLevel(this) is not { } top) return;
        string call = SendSupport.Callsign;
        if (call.Length == 0) { ShowStatus("Set your callsign in Settings (Operator tab) first: it's sent with the transmission.", problem: true); return; }

        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the transmission as a sound file",
            SuggestedFileName = $"rfpix-test-{test.Number}.wav",
            DefaultExtension = "wav",
            FileTypeChoices = new[] { new FilePickerFileType("WAV sound file") { Patterns = new[] { "*.wav" } } },
        });
        if (file?.TryGetLocalPath() is not { } path) return;

        try
        {
            ShowStatus("Making the sound file…", problem: false);
            await SendSupport.SaveSoundAsync(() => TestSound(test, call), path, Gain);
            ShowStatus($"Saved {Path.GetFileName(path)}.", problem: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowStatus($"Couldn't save the sound file: {ex.Message}", problem: true);
        }
    }

    private void ShowStatus(string message, bool problem) => StatusLine.Show(StatusText, message, problem, "Testing");

    public void Dispose()
    {
        AppSettings.TransmitLevelChanged -= ShowShared;
        _sending?.Cancel();   // closing RFpix mid-send: stop (Transmission un-keys)
        _output.Dispose();
    }
}
