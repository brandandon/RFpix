// StatusLine.cs - the line of text under a page's buttons that says what happened.
//
// Every page shows its messages the same way: in the normal colour, or orange when something
// went wrong, with a small OK button to clear it (ErrorLine.cs). A problem also goes into RFpix's log (Diagnostics/AppLog.cs), under the page's name.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RFpix.Diagnostics;

namespace RFpix.Views;

internal static class StatusLine
{
    /// <summary>Shows <paramref name="message"/> in <paramref name="line"/>; a problem in orange (and in
    /// the log, under <paramref name="area"/>).</summary>
    public static void Show(TextBlock line, string message, bool problem, string area)
    {
        if (problem) AppLog.Error(area, message);
        line.Text = message;
        line.SetValue(ErrorProperty, problem ? message : null);
        if (problem) line.Foreground = Brushes.OrangeRed;
        else line.ClearValue(TextBlock.ForegroundProperty);
    }

    /// <summary>The error a line was last given (null after any other message): what <see cref="ErrorLine"/> offers OK for.</summary>
    public static readonly AttachedProperty<string?> ErrorProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, string?>("Error", typeof(StatusLine));

    /// <summary>True while the line still shows an error (not once something else was written over it).</summary>
    public static bool ShowsError(TextBlock line) =>
        line.GetValue(ErrorProperty) is { Length: > 0 } error && line.IsVisible && line.Text == error;

    /// <summary>Clears an error; any other message stays.</summary>
    public static void Clear(TextBlock line)
    {
        if (!ShowsError(line)) return;
        line.Text = "";
        line.SetValue(ErrorProperty, null);
        line.ClearValue(TextBlock.ForegroundProperty);
    }
}
