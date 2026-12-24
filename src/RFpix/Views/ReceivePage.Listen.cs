// ReceivePage.Listen.cs - part of ReceivePage (ReceivePage.axaml.cs): what the Receive tab listens for. Only one
// kind of picture at a time (decided by Dan, Nov 23, 2026): on a busy or noisy frequency (an FM repeater's noise
// between pictures, say) noise could pass for an analog picture's VIS code and take over the picture and the boxes
// while digital pictures were being sent; listening only for the kind in use stops that.
// Since 0.8.0 (Dan, Dec 4, 2026) the kind is one choice shown on both the Send and Receive tabs, kept in step
// (AppSettings.Mode): Analog SSTV, DRM (HamDRM only), RF-FM+ (RFpix's own FM signal only) or RF-Hybrid.

using Avalonia.Controls;
using Avalonia.Threading;
using RFpix.Diagnostics;
using RFpix.Settings;

namespace RFpix.Views;

public partial class ReceivePage
{
    internal enum ListenFor { Analog, Drm, Fm, Hybrid }

    internal static ListenFor Listening(AppSettings settings) => settings.Mode switch
    {
        PictureMode.Analog => ListenFor.Analog,
        PictureMode.Fm => ListenFor.Fm,
        PictureMode.Hybrid => ListenFor.Hybrid,
        _ => ListenFor.Drm,
    };

    internal static string ListenText(ListenFor listen) => listen switch
    {
        ListenFor.Analog => "Listening for analog SSTV pictures",
        ListenFor.Fm => "Listening for RF-FM+ pictures",
        ListenFor.Hybrid => "Listening for RF-Hybrid pictures",
        _ => "Listening for DRM (HamDRM) pictures",
    };

    private ListenFor _listening = Listening(AppSettings.Current);

    /// <summary>On the pump's thread: what to listen for now. If the kind changed, whatever was arriving of the
    /// old kind is finished first (a picture part way through is shown and saved as far as it got).</summary>
    private ListenFor ListenNow()
    {
        var now = Listening(AppSettings.Current);
        if (now == _listening) return now;
        var before = _listening;
        _listening = now;   // first, so an error finishing the old kind can't come back with every chunk of sound
        switch (before)
        {
            case ListenFor.Drm:
                _receiver.EndOfAudio(); _receiver.Reset();
                break;
            case ListenFor.Fm:
                _fm.EndOfAudio(); _fm.Reset();
                break;
            case ListenFor.Analog:
                _sstv.End();
                break;
            case ListenFor.Hybrid:
                _hybrid.EndOfAudio(); _hybrid.Reset();
                break;
        }
        return now;
    }

    private RadioButton ListenButton(PictureMode mode) => mode switch
    {
        PictureMode.Analog => ListenAnalogButton,
        PictureMode.Fm => ListenFmButton,
        PictureMode.Hybrid => ListenHybridButton,
        _ => ListenDrmButton,
    };

    private bool _showingListen;   // true while code (not the operator) ticks the choice

    /// <summary>Sets up the choice (from the constructor): picking one here changes it on the Send tab too.</summary>
    private void SetUpListenChoice()
    {
        foreach (var mode in Enum.GetValues<PictureMode>())
        {
            var button = ListenButton(mode);
            button.IsCheckedChanged += (_, _) =>
            {
                if (_showingListen || button.IsChecked != true) return;
                if (AppSettings.Current.Mode == mode) return;
                AppLog.Info("Receive", $"Picked {mode switch { PictureMode.Analog => "Analog SSTV", PictureMode.Fm => "RF-FM+", PictureMode.Hybrid => "RF-Hybrid", _ => "DRM" }} on the Receive tab.");
                AppSettings.Current.SetMode(mode);
            };
        }
        AppSettings.ModeChanged += () => Dispatcher.UIThread.Post(ShowListening);
        ShowListening();
    }

    /// <summary>Ticks the kind in use (picked here or on the Send tab); not changeable while sending.</summary>
    private void ShowListening()
    {
        var mode = AppSettings.Current.Mode;
        var button = ListenButton(mode);
        if (button.IsChecked != true)
        {
            _showingListen = true;
            button.IsChecked = true;
            _showingListen = false;
        }
        bool sending = SendSupport.IsSending;
        foreach (var m in Enum.GetValues<PictureMode>()) ListenButton(m).IsEnabled = !sending;
        OtherSignalButton.IsEnabled = !sending;
        // Auto slant and Weak signals (with ‹ Earlier and Later ›) are for analog pictures only (Dan, Dec 5, 2026).
        bool analog = mode == PictureMode.Analog;
        AutoSlantBox.IsVisible = WeakRow.IsVisible = analog;
        if (!analog && _browsing is not null) BackToLive();   // (an earlier analog picture on the screen: back to what arrives)
    }
}
