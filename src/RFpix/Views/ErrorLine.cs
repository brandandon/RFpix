// ErrorLine.cs - a page's message line with a small OK button beside it while it shows an error (0.9.4; Dan,
// Dec 24, 2026: an error stayed on the Send tab with no way to say "seen it").
//
// Put a TextBlock inside it and show messages with StatusLine. The button is there only while the text is the
// error StatusLine showed: any later message (progress, "Sent", a hint) takes its place and the button goes.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace RFpix.Views;

public sealed class ErrorLine : DockPanel
{
    private readonly Button _ok;
    private TextBlock? _line;
    private bool _clearsOnSend;

    /// <summary>OK was clicked, and the message cleared.</summary>
    public event Action? Acknowledged;

    public ErrorLine()
    {
        HorizontalAlignment = HorizontalAlignment.Left;   // the button follows the message, not the page's far edge
        _ok = new Button
        {
            Content = "OK", FontSize = 12, Padding = new Thickness(10, 2), Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top, IsVisible = false,
        };
        ToolTip.SetTip(_ok, "Clears this message. It stays in RFpix's log.");
        SetDock(_ok, Dock.Right);
        _ok.Click += (_, _) => Acknowledge();
        Children.Add(_ok);
        Children.CollectionChanged += (_, _) => Follow(Children.OfType<TextBlock>().FirstOrDefault());
    }

    /// <summary>For a message about sending: an old error is cleared as the next transmission starts, whichever page
    /// starts it. Only for pages that stay as long as RFpix does.</summary>
    public bool ClearsOnSend
    {
        get => _clearsOnSend;
        set
        {
            if (value == _clearsOnSend) return;
            _clearsOnSend = value;
            if (value) SendSupport.Starting += ClearOldError; else SendSupport.Starting -= ClearOldError;
        }
    }

    private void Acknowledge()
    {
        ClearOldError();
        Acknowledged?.Invoke();
    }

    private void ClearOldError()
    {
        if (_line is not null) StatusLine.Clear(_line);
    }

    private void Follow(TextBlock? line)
    {
        if (ReferenceEquals(line, _line)) return;
        if (_line is not null) _line.PropertyChanged -= OnLineChanged;
        _line = line;
        if (_line is not null) _line.PropertyChanged += OnLineChanged;
        Update();
    }

    private void OnLineChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        // Something else was written over an error: it's no longer one, nor orange.
        if (e.Property == TextBlock.TextProperty && _line is { } line
            && line.GetValue(StatusLine.ErrorProperty) is { } error && line.Text != error)
        {
            line.SetValue(StatusLine.ErrorProperty, null);
            line.ClearValue(TextBlock.ForegroundProperty);
        }
        if (e.Property == TextBlock.TextProperty || e.Property == IsVisibleProperty || e.Property == StatusLine.ErrorProperty) Update();
    }

    private void Update()
    {
        IsVisible = _line?.IsVisible ?? false;   // no gap in the page while its line is hidden
        _ok.IsVisible = _line is not null && StatusLine.ShowsError(_line);
    }
}
