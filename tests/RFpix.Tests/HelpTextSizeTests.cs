using RFpix.Help;
using RFpix.Settings;
using Xunit;

namespace RFpix.Tests;

public class HelpTextSizeTests
{
    [Fact]
    public void The_buttons_step_through_the_sizes_and_stop_at_the_ends()
    {
        int size = new AppSettings().HelpTextPercent;
        Assert.Equal(100, size);
        var up = new List<int>();
        for (int i = 0; i < 20; i++) up.Add(size = HelpTextSize.Next(size, larger: true));
        Assert.Equal(new[] { 115, 130, 150, 175, 200, 250, 300, 300 }, up.Take(8));
        for (int i = 0; i < 20; i++) size = HelpTextSize.Next(size, larger: false);
        Assert.Equal(80, size);
    }

    [Theory]
    [InlineData(0, 80)]
    [InlineData(-5, 80)]
    [InlineData(100, 100)]
    [InlineData(9999, 300)]
    public void A_damaged_setting_still_gives_a_size_that_can_be_read(int saved, int shown) => Assert.Equal(shown, HelpTextSize.Valid(saved));

    [Fact]
    public void A_size_in_between_goes_to_the_nearest_step_that_way()
    {
        Assert.Equal(130, HelpTextSize.Next(120, larger: true));
        Assert.Equal(115, HelpTextSize.Next(120, larger: false));
    }
}
