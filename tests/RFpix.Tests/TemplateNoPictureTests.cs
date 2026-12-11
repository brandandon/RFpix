// TemplateNoPictureTests.cs - a template sent with no picture opened, on black (Dan, Dec 11, 2026).

using RFpix.Send;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

public class TemplateNoPictureTests
{
    [Fact]
    public void The_background_is_opaque_black_and_the_template_name_makes_a_safe_picture_name()
    {
        var black = SendPage.BlackPicture(1280, 960);
        Assert.Equal((1280, 960), (black.Width, black.Height));
        for (int i = 0; i < black.Bgra.Length; i += 4)
            Assert.True(black.Bgra[i] == 0 && black.Bgra[i + 1] == 0 && black.Bgra[i + 2] == 0 && black.Bgra[i + 3] == 255);
        Assert.Equal("CQ-SSTV-net", PictureFitter.BaseName("CQ SSTV net.png"));
        Assert.Equal("Reply-with-their-picture", PictureFitter.BaseName("Reply with their picture.png"));
    }
}
