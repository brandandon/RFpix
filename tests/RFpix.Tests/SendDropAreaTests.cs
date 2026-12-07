// SendDropAreaTests.cs - checks that a picture can be dropped anywhere on the Send tab, not only
// on the parts that draw something. A tester found only the bottom of the page took a drop: the
// empty picture boxes showed the "no" cursor, because nothing there could be "hit".

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

public class SendDropAreaTests
{
    [AvaloniaFact]
    public void The_empty_picture_boxes_take_a_dropped_picture()
    {
        var page = new SendPage();
        var window = new Window { Content = page, Width = 1200, Height = 900, SizeToContent = SizeToContent.Manual };
        window.Show();
        try
        {
            window.UpdateLayout();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();   // hit testing uses the drawn scene
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            foreach (var name in new[] { "OriginalBox", "SentBox" })
            {
                var box = page.FindControl<Control>(name);
                Assert.NotNull(box);
                var middle = box!.TranslatePoint(new Point(box.Bounds.Width / 2, box.Bounds.Height / 2), window);
                Assert.NotNull(middle);

                var hit = window.InputHitTest(middle!.Value) as Visual;
                Assert.True(hit is not null && (hit == page || hit.GetVisualAncestors().Contains(page)),
                    $"The middle of {name} isn't part of the page (hit {hit?.GetType().Name ?? "nothing"}), so a drop there is refused.");
                Assert.True(DragDrop.GetAllowDrop(page));
            }
        }
        finally
        {
            // Closed, so nothing left over from this page (it listens for setting changes) can
            // lay anything out while the next test runs.
            window.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }
}
