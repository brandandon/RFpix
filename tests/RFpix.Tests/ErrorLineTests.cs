using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using RFpix.Audio;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

/// <summary>The OK button beside an error (0.9.4; Dan, Dec 24, 2026).</summary>
public class ErrorLineTests
{
    private static (ErrorLine Line, TextBlock Text, Button Ok) Make()
    {
        var text = new TextBlock();
        var line = new ErrorLine { Children = { text } };
        return (line, text, line.Children.OfType<Button>().Single());
    }

    [AvaloniaFact]
    public void OK_shows_only_beside_an_error_and_clears_it()
    {
        var (line, text, ok) = Make();
        Assert.False(ok.IsVisible);
        StatusLine.Show(text, "Sent.", problem: false, "Test");
        Assert.False(ok.IsVisible);

        int clicked = 0;
        line.Acknowledged += () => clicked++;
        for (int i = 0; i < 2; i++)   // the same error can come back after OK
        {
            StatusLine.Show(text, "The remote station stopped the transmission.", problem: true, "Test");
            Assert.True(ok.IsVisible);
            Assert.Same(Brushes.OrangeRed, text.Foreground);
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(ok.IsVisible);
            Assert.Equal("", text.Text);
            Assert.NotSame(Brushes.OrangeRed, text.Foreground);
        }
        Assert.Equal(2, clicked);
    }

    [AvaloniaFact]
    public void A_later_message_takes_an_errors_place_and_its_OK_goes()
    {
        var (_, text, ok) = Make();
        StatusLine.Show(text, "It went wrong.", problem: true, "Test");
        StatusLine.Show(text, "Transmitting…", problem: false, "Test");
        Assert.False(ok.IsVisible);
        StatusLine.Clear(text);
        Assert.Equal("Transmitting…", text.Text);   // only errors are cleared

        StatusLine.Show(text, "It went wrong.", problem: true, "Test");
        text.Text = "Written straight to the line.";
        Assert.False(ok.IsVisible);
        Assert.NotSame(Brushes.OrangeRed, text.Foreground);
    }

    [AvaloniaFact]
    public void A_hidden_line_takes_no_room()
    {
        var text = new TextBlock { IsVisible = false };
        var line = new ErrorLine { Children = { text } };
        Assert.False(line.IsVisible);
        text.IsVisible = true;
        Assert.True(line.IsVisible);
    }

    [AvaloniaFact]
    public async Task The_next_transmission_clears_an_old_error_about_sending()
    {
        var (sending, text, _) = Make();
        sending.ClearsOnSend = true;
        var (_, other, _) = Make();
        try
        {
            StatusLine.Show(text, "The remote station stopped the transmission.", problem: true, "Test");
            StatusLine.Show(other, "Couldn't save it.", problem: true, "Test");
            using var stopped = new CancellationTokenSource();
            stopped.Cancel();
            // It goes no further than starting: no sound output of that name (or stopped already).
            await Assert.ThrowsAnyAsync<Exception>(() => SendSupport.SendSoundAsync(() => new float[10], "a test", new UnsupportedAudioOutput(),
                () => 0, _ => { }, new Progress<double>(), stopped.Token));
            Assert.Equal("", text.Text);
            Assert.Equal("Couldn't save it.", other.Text);
        }
        finally { sending.ClearsOnSend = false; }
    }
}
