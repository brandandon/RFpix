using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

/// <summary>The Send tab in a narrow window (0.9.5; Dan, Dec 25, 2026): the Profile box ran under the Send button, and the
/// WF PIC button was cut off at every width.</summary>
public class SendLayoutTests
{
    [AvaloniaTheory]
    [InlineData(529)]    // RFpix's narrowest window
    [InlineData(674)]
    [InlineData(1100)]
    public void The_boxes_and_buttons_keep_to_their_columns(double width)
    {
        var page = new SendPage();
        var window = new Window { Width = width, Height = 960, Content = page };
        window.Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());   // the controls' real shapes
        window.Show();
        try
        {
            page.GetVisualDescendants().OfType<RadioButton>().First(b => b.Content as string == "DRM").IsChecked = true;   // (analog has no profiles)
            for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); }
            Rect Of(string name)
            {
                var control = page.FindControl<Control>(name)!;
                return new Rect(control.TranslatePoint(new Point(0, 0), page)!.Value, control.Bounds.Size);
            }
            Assert.True(Of("ProfileBox").Right <= Of("SendButton").Left, $"Profile {Of("ProfileBox")}, Send {Of("SendButton")}");
            Assert.True(Of("ProfileBox").Width >= 90);
            foreach (string name in new[] { "CwButton", "TuneButton", "IdButton", "WfTextButton", "WfPicButton" })
                Assert.True(Of(name).Right <= page.Bounds.Width, $"{name} {Of(name)} in {page.Bounds.Width}");
        }
        finally { window.Close(); }
    }
}
