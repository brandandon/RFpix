// WatchOtherModesTests.cs - Settings > Misc "Watch for other picture types" (Dan, Jan 1, 2027), and those checks
// pausing by themselves while the sound processing is behind (KA9SQQ's laptop).

using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RFpix.Analog;
using RFpix.Audio;
using RFpix.Receive;
using RFpix.Settings;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

[Collection("Pictures folder changed, on its own")]
public class WatchOtherModesTests
{
    private const int Rate = 48000;

    [Fact]
    public void Watching_is_on_to_start_with() => Assert.True(new AppSettings().WatchOtherModes);

    [Fact]
    public void Unticked_nothing_is_told_and_ticked_again_it_is()
    {
        var others = new OtherSignals(inline: true);
        var heard = new List<PictureMode>();
        others.Heard += heard.Add;

        Add(others, Analog(), watch: false);
        Assert.Empty(heard);
        Add(others, Analog(), watch: true);
        Assert.Contains(PictureMode.Analog, heard);
    }

    [Fact]
    public void Behind_the_checks_pause_and_start_again_once_caught_up_for_a_while()
    {
        var others = new OtherSignals(inline: true);
        var heard = new List<PictureMode>();
        others.Heard += heard.Add;

        Add(others, new float[Rate], behind: 4);
        Assert.False(others.Paused);                    // not far enough behind
        Add(others, Analog(), behind: 6);
        Assert.True(others.Paused);
        Assert.Empty(heard);
        Add(others, new float[10 * Rate], behind: 3);   // 35 s since pausing, but not caught up
        Assert.True(others.Paused);
        Add(others, new float[Rate], behind: 0.5);
        Assert.False(others.Paused);
        Add(others, Analog());
        Assert.Contains(PictureMode.Analog, heard);
    }

    [Fact]
    public void Caught_up_at_once_they_still_wait_half_a_minute()
    {
        var others = new OtherSignals(inline: true);
        Add(others, new float[Rate], behind: 6);
        Add(others, new float[20 * Rate]);
        Assert.True(others.Paused);
        Add(others, new float[11 * Rate]);
        Assert.False(others.Paused);
        Add(others, new float[Rate], behind: 6);
        others.Reset();                                 // listening stopped: nothing is behind any more
        Assert.False(others.Paused);
    }

    [AvaloniaFact]
    public void On_the_Receive_page_sound_left_waiting_pauses_the_checks()
    {
        var was = (AppSettings.Current.Mode, AppSettings.Current.WatchOtherModes);
        var page = new ReceivePage();
        try
        {
            AppSettings.Current.SetMode(PictureMode.Drm, save: false);
            AppSettings.Current.WatchOtherModes = true;
            var pump = (AudioPump)Private(page, "_pump");
            using var hold = new ManualResetEventSlim();
            pump.Post(() => hold.Wait(TimeSpan.FromSeconds(30)));   // as a computer too busy to keep up
            var onSamples = typeof(ReceivePage).GetMethod("OnSamples",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var input = Private(page, "_input");
            for (int i = 0; i < 100; i++)                           // 10 s of sound
                onSamples.Invoke(page, new object[] { input, new AudioSamplesEventArgs(new float[4800], 4800, Rate) });
            hold.Set();
            pump.Flush();
            Dispatcher.UIThread.RunJobs();

            Assert.True(((OtherSignals)Private(page, "_others")).Paused);
        }
        finally
        {
            page.Dispose();
            AppSettings.Current.SetMode(was.Mode, save: false);
            AppSettings.Current.WatchOtherModes = was.WatchOtherModes;
        }
    }

    // The VIS code and about 50 lines of an analog picture, with a second of quiet each side.
    private static float[] Analog()
    {
        var grey = new byte[320 * 256 * 4];
        Array.Fill(grey, (byte)128);
        var sound = SstvEncoder.Audio(new RFpix.Imaging.DecodedPicture(320, 256, grey), SstvModes.Get(SstvMode.Martin1));
        return new float[Rate].Concat(sound[..(25 * Rate)]).Concat(new float[Rate]).ToArray();
    }

    // Sound given to the checks in tenths of a second, listening for DRM.
    private static void Add(OtherSignals others, float[] sound, bool watch = true, double behind = 0)
    {
        for (int at = 0; at < sound.Length; at += 4800)
        {
            int n = Math.Min(4800, sound.Length - at);
            others.AddSamples(sound[at..(at + n)], n, Rate, PictureMode.Drm, holdAnalog: false, watch, behind);
        }
    }

    private static object Private(object of, string field) =>
        of.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(of)!;
}
