// TxRxPage.axaml.cs - the code half of the TX/RX page. The two tabs do most of the work
// (ReceivePage and SendPage). This page also answers requests for missing pieces (BSR):
//   1. The Receive tab hears a request (BsrHeard).
//   2. If it's for one of the last 6 pictures sent from here (SentLog), the bar above the
//      tabs says who asked, for which picture and how long the answer takes; nothing is
//      sent until "Send the pieces" is clicked. Otherwise a short note says it was for
//      someone else.
//   3. "Send the pieces" sends only those pieces (a "fix"), with the picture's own settings.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RFpix.Audio;
using RFpix.HamDrm;
using RFpix.Radio;
using RFpix.Send;
using RFpix.Settings;

namespace RFpix.Views;

public partial class TxRxPage : UserControl, IDisposable
{
    private readonly IAudioOutput _output = AudioSystem.CreateOutput();
    private readonly DispatcherTimer _noteTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    private FixPlan? _plan;                  // the request on show
    private readonly List<string> _askers = new();   // who asked, for a repair-coded picture's combined answer
    private CancellationTokenSource? _fixing;

    public TxRxPage()
    {
        InitializeComponent();
        ReceiveTab.BsrHeard += OnBsrHeard;
        ReceiveTab.FmRequestHeard += OnFmRequestHeard;
        ReceiveTab.LevelCheckHeard += result => SendTab.ShowOwnLevelCheck(result);   // a level check this station heard back
        SendTab.QslSent += mhz => _ = LogQsoAsync(mhz is double m ? m * 1e6 : null);   // after a QSL card: offer Log QSO (0.9.0)
        _noteTimer.Tick += (_, _) => { _noteTimer.Stop(); NoteBar.IsVisible = false; };
        // Popped out when RFpix last closed: pop out again once the main window is up.
        Loaded += (_, _) => { if (AppSettings.Current.ReceivePoppedOut && _receiveWindow is null) PopOut(); };
    }

    // ---- Log QSO ----

    private void OnLogQsoClick(object? sender, RoutedEventArgs e) => _ = LogQsoAsync(null);

    /// <param name="knownHz">The frequency already known (a QSL card's), else it's read from the radio if connected.</param>
    private async Task LogQsoAsync(double? knownHz)
    {
        var s = AppSettings.Current;
        // The frequency, if a radio is connected (read in the background: it asks the radio).
        double? hz = knownHz;
        if (hz is null && RFpix.Radio.RadioService.Current is { } radio)
        {
            try { hz = await Task.Run(() => radio.ReadFrequency()); }
            catch (Exception) { /* not answering: the box is left for typing */ }
        }
        // The contact as typed here or on the Send tab (Dec 12, 2026); its end now (just after the card went out).
        var draft = RFpix.Logbook.Contact.Draft(ReceiveTab.LastPicture, DateTime.UtcNow, hz, s.Callsign, s.GridSquare);
        var window = new LogQsoWindow(draft);
        if (TopLevel.GetTopLevel(this) is Window owner) await window.ShowDialog(owner);
        else { window.Show(); return; }
        if (window.Logged is not { } qso || window.Result is not { } result) return;
        string where = result.Saved && result.Sent ? "saved in RFpix's log and sent to your logging program"
                     : result.Saved ? (s.Logging.SendToLogger ? $"saved in RFpix's log, but couldn't be sent to your logging program: {result.SendProblem}"
                                                               : "saved in RFpix's log")
                     : $"sent to your logging program, but couldn't be saved in RFpix's log: {result.SaveProblem}";
        NoteText.Text = $"Logged {qso.Call}" + (qso.Band is { } band ? $" on {band}" : "") + $": {where}.";
        NoteBar.IsVisible = true;
        _noteTimer.Stop();
        _noteTimer.Start();
    }

    // ---- the Receive tab in its own window ----

    private ReceiveWindow? _receiveWindow;
    private bool _closing;   // RFpix is closing: remember the window was out

    private void OnPopOutClick(object? sender, RoutedEventArgs e)
    {
        if (_receiveWindow is null) PopOut();
        else _receiveWindow.Close();   // brings it back (Closed)
    }

    private void PopOut()
    {
        TabsHost.Children.Remove(ReceiveTab);
        ReceiveTab.IsVisible = true;
        _receiveWindow = new ReceiveWindow(ReceiveTab);
        _receiveWindow.Closed += (_, _) => PutBack();
        ReceiveTabItem.IsVisible = false;
        Tabs.SelectedIndex = 1;
        PopOutButton.Content = "Bring Receive back";
        AppSettings.Current.ReceivePoppedOut = true;
        AppSettings.Current.Save();
        _receiveWindow.Show();
    }

    private void PutBack()
    {
        if (_receiveWindow is null) return;
        _receiveWindow.TakeBack();
        _receiveWindow = null;
        TabsHost.Children.Insert(0, ReceiveTab);
        ReceiveTabItem.IsVisible = true;
        PopOutButton.Content = "Pop out Receive";
        if (_closing) return;
        Tabs.SelectedIndex = 0;
        ReceiveTab.IsVisible = true;
        SendTab.IsVisible = false;
        AppSettings.Current.ReceivePoppedOut = false;
        AppSettings.Current.Save();
    }

    // Show the chosen tab and hide the other (both keep running).
    private void OnTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ReceiveTab is null || SendTab is null) return;   // still being built
        if (_receiveWindow is not null) { SendTab.IsVisible = true; return; }   // Receive is in its own window
        ReceiveTab.IsVisible = Tabs.SelectedIndex == 0;
        SendTab.IsVisible = Tabs.SelectedIndex == 1;
    }

    /// <summary>Shows the Send tab with this picture opened (the Gallery's "Send this picture").</summary>
    public async void ShowSendTab(string picturePath)
    {
        Tabs.SelectedIndex = 1;
        SendTab.IsVisible = true;
        await SendTab.OpenPictureAsync(picturePath);
    }

    // ---- requests for missing pieces ----

    private void OnBsrHeard(HeardBsr heard) =>
        ShowRequest(string.IsNullOrEmpty(heard.Callsign) ? "A station" : heard.Callsign, SentLog.Current.Answer(heard.Request));

    /// <summary>A station asked for more pieces of a picture sent with RFpix's FM signal.</summary>
    private void OnFmRequestHeard(RFpix.FmSignal.FmRequest request) =>
        ShowRequest(string.IsNullOrEmpty(request.Callsign) ? "A station" : request.Callsign, SentLog.Current.Answer(request));

    private void ShowRequest(string who, FixPlan? plan)
    {
        if (plan is null)
        {
            NoteText.Text = $"{who} asked for missing pieces of a picture that wasn't sent from here.";
            NoteBar.IsVisible = true;
            _noteTimer.Stop();
            _noteTimer.Start();
            return;
        }
        if (_fixing is not null) return;   // already answering one: this one can be asked again

        // A repair-coded picture: requests heard while one is on show combine into one answer, since
        // new repair pieces fill every station's gaps.
        if (_plan is { } shown && RequestBar.IsVisible && SentLog.Combine(shown, plan) is { } both) plan = both;
        else _askers.Clear();
        if (!_askers.Contains(who)) _askers.Add(who);

        _plan = plan;
        var seconds = plan.Seconds + plan.File.LeadInSeconds;
        string time = $"{(int)seconds / 60}:{(int)seconds % 60:00}";
        if (plan.Fresh)
        {
            string askers = _askers.Count == 1 ? _askers[0]
                          : string.Join(", ", _askers.Take(_askers.Count - 1)) + " and " + _askers[^1];
            RequestTitle.Text = $"{askers} asked for missing pieces of {plan.File.ShownName}";
            RequestText.Text = $"You sent it at {plan.File.Sent:HH:mm}, with the fountain code: {plan.Pieces.Count} new repair pieces " +
                               $"fill the gaps{(plan.Stations > 1 ? $" for all {plan.Stations} stations at once" : "")}. " +
                               $"Sending them takes about {time} on the air, with the picture's own settings" +
                               (plan.File.FmMode is { } fm ? $" (RFpix {fm.ShortName})." : ".");
        }
        else
        {
            RequestTitle.Text = $"{who} asked for {plan.Pieces.Count} missing piece{(plan.Pieces.Count == 1 ? "" : "s")} of {plan.File.ShownName}";
            RequestText.Text = $"You sent it at {plan.File.Sent:HH:mm}. Sending the pieces takes about {time} " +
                               "on the air, with the picture's own settings.";
        }
        RequestText.ClearValue(TextBlock.ForegroundProperty);
        SendPiecesButton.Content = "Send the pieces";
        SendPiecesButton.IsVisible = NotNowButton.IsVisible = true;
        NotNowButton.Content = "Not now";
        RequestBar.IsVisible = true;
    }

    private async void OnSendPiecesClick(object? sender, RoutedEventArgs e)
    {
        if (_fixing is not null) { _fixing.Cancel(); return; }   // the button says Stop
        if (_plan is not { } plan) return;
        string call = SendSupport.Callsign;
        if (SendSupport.Problem(_output, call) is { } problem) { ShowRequestStatus(problem, problem: true); return; }
        if (SendSupport.IsSending) { ShowRequestStatus("RFpix is already transmitting. Wait for it to finish, then click again.", problem: true); return; }

        _fixing = new CancellationTokenSource();
        SendPiecesButton.Content = "Stop";
        NotNowButton.IsVisible = false;
        RequestProgress.Value = 0;
        RequestProgress.IsVisible = true;
        bool done = false;
        string pieces = plan.Fresh ? $"{plan.Pieces.Count} new repair pieces" : $"{plan.Pieces.Count} pieces";
        SentLog.Current.Sending(plan);   // new repair pieces: the next answer's are numbered on from these
        try
        {
            await SendSupport.SendSoundAsync(() => plan.Audio(call),
                $"{pieces} of {plan.File.ShownName}", _output, SendSupport.SavedGain,
                m => ShowRequestStatus(m, problem: false), new Progress<double>(f => RequestProgress.Value = f),
                _fixing.Token, TimeSpan.FromSeconds(plan.File.LeadInSeconds), hamDrm: true);
            done = true;
            ShowRequestStatus($"Sent the {pieces} of {plan.File.ShownName}.", problem: false);
        }
        catch (OperationCanceledException)
        {
            ShowRequestStatus("Stopped. The transmitter is released.", problem: false);
        }
        catch (Exception ex) when (ex is AudioException or RadioException)
        {
            ShowRequestStatus(ex.Message, problem: true);
        }
        finally
        {
            _fixing.Dispose();
            _fixing = null;
            RequestProgress.IsVisible = false;
            SendPiecesButton.Content = "Send the pieces";
            NotNowButton.IsVisible = true;
            if (done)
            {
                // Done: the bar stays, saying so, until Close. The answer itself is finished with: a request heard
                // from now on starts a new one (combining with this one sent the same pieces again).
                _plan = null;
                _askers.Clear();
                SendPiecesButton.IsVisible = false;
                NotNowButton.Content = "Close";
            }
        }
    }

    private void OnNotNowClick(object? sender, RoutedEventArgs e)
    {
        RequestBar.IsVisible = false;
        NotNowButton.Content = "Not now";
        _plan = null;
        _askers.Clear();
    }

    private void ShowRequestStatus(string message, bool problem) => StatusLine.Show(RequestText, message, problem, "BSR");

    public void Dispose()
    {
        _noteTimer.Stop();
        _closing = true;
        _receiveWindow?.Close();   // the Receive tab comes back here (and the window remembers its place)
        _fixing?.Cancel();      // closing RFpix mid-fix: stop (Transmission un-keys)
        _output.Dispose();
        SendTab.Dispose();      // stops a transmission in progress (the radio is released)
        ReceiveTab.Dispose();   // stops listening, keeps a recording in progress
    }
}
