// PcSoundTests.cs - "This PC's sound" (Audio/PcSound.cs): the choices' ids, which Windows can hear one program, and
// the clock that keeps time moving while nothing plays. (The capture itself needs Windows and a sound device: tried on
// the air.)

using RFpix.Audio;
using Xunit;

namespace RFpix.Tests;

public class PcSoundTests
{
    [Fact]
    public void The_choices_ids_say_what_they_listen_to()
    {
        string whole = PcSound.DeviceId("{0.0.0.00000000}.{abc}");
        Assert.True(PcSound.Is(whole));
        Assert.Equal("{0.0.0.00000000}.{abc}", PcSound.OutputOf(whole));
        Assert.Null(PcSound.ProgramOf(whole));

        string chrome = PcSound.ProgramId("Chrome");   // by name: its process number changes each run
        Assert.True(PcSound.Is(chrome));
        Assert.Equal("chrome", PcSound.ProgramOf(chrome));
        Assert.Null(PcSound.OutputOf(chrome));

        Assert.False(PcSound.Is("{0.0.1.00000000}.{a radio's input}"));
        Assert.False(PcSound.Is(null));
    }

    [Theory]
    [InlineData(10, 19045, false)]   // Windows 10 22H2: the whole output only
    [InlineData(10, 20348, true)]
    [InlineData(10, 22631, true)]    // Windows 11
    [InlineData(10, 26100, true)]
    [InlineData(6, 3, false)]
    public void One_program_on_its_own_needs_Windows_10_build_20348_or_newer(int major, int build, bool can) =>
        Assert.Equal(can, PcSound.CanHearOneProgram(new Version(major, 0, build)));

    [Fact]
    public void A_program_is_listed_by_its_description_or_its_name()
    {
        Assert.Equal("Google Chrome", PcSound.ProgramName("chrome", "Google Chrome"));
        Assert.Equal("Sdrsharp", PcSound.ProgramName("sdrsharp", null));
        Assert.Equal("Sdrsharp", PcSound.ProgramName("sdrsharp", "  "));
    }

    [Fact]
    public void While_sound_comes_no_silence_is_added()
    {
        var clock = new PcSoundClock(48000);
        for (double t = 0.01; t < 10; t += 0.01)
        {
            if ((int)(t * 100) % 2 == 0) clock.Heard(t);           // sound every 20 ms (looks every 10)
            else Assert.Equal(0, clock.SilenceNeeded(t));
        }
        // A pause shorter than a quarter of a second isn't a gap.
        clock.Heard(20);
        Assert.Equal(0, clock.SilenceNeeded(20.2));
    }

    [Fact]
    public void While_nothing_plays_silence_keeps_time_from_the_last_sound()
    {
        var clock = new PcSoundClock(48000);
        clock.Heard(1.0);
        long total = 0;
        for (double t = 1.01; t <= 3.0001; t += 0.01) total += clock.SilenceNeeded(t);
        Assert.InRange(total, 2 * 48000 - 48, 2 * 48000 + 48);   // two seconds of silence for two seconds of nothing (to a millisecond)
        // Sound again: nothing more until it stops for a quarter of a second.
        clock.Heard(3.5);
        Assert.Equal(0, clock.SilenceNeeded(3.6));
        Assert.InRange(clock.SilenceNeeded(3.8), 0.3 * 48000 - 1, 0.3 * 48000 + 1);   // from the last sound on
    }

    [Fact]
    public void Breaks_Windows_marks_in_the_sound_are_noted_now_and_then_but_not_its_start()
    {
        var losses = new PcSoundLosses();
        Assert.Null(losses.Heard(marked: true, afterQuiet: false, 0));        // the first chunk: only the start
        Assert.Null(losses.Heard(marked: false, afterQuiet: false, 1));
        Assert.Null(losses.Heard(marked: true, afterQuiet: true, 2));         // nothing was playing
        Assert.Contains("marked 1 break in it (1 since", losses.Heard(marked: true, afterQuiet: false, 3));
        Assert.Null(losses.Heard(marked: true, afterQuiet: false, 10));       // kept for the next note
        Assert.Null(losses.Heard(marked: true, afterQuiet: false, 20));
        Assert.Contains("marked 2 breaks in it (3 since", losses.Heard(marked: false, afterQuiet: false, 40));
        Assert.Equal(3, losses.Total);
    }

    [Fact]
    public void This_PCs_sound_is_known_by_its_name_on_Windows_and_Linux_alike()
    {
        Assert.True(PcSound.IsListed(PcSound.NamePrefix + "Speakers (Realtek)"));
        Assert.True(PcSound.IsListed(PcSound.NamePrefix + "Google Chrome"));
        Assert.False(PcSound.IsListed("Microphone (USB Audio CODEC)"));
        Assert.False(PcSound.IsListed(null));
    }

    [Fact]
    public void Hiding_this_PCs_sound_goes_back_to_the_input_picked_before_or_else_the_first()
    {
        var devices = new[]
        {
            new AudioDeviceInfo("mic", "Microphone"),
            new AudioDeviceInfo("usb", "USB Audio CODEC"),
            new AudioDeviceInfo(PcSound.DeviceId("spk"), PcSound.NamePrefix + "Speakers"),
            new AudioDeviceInfo("alsa.monitor", PcSound.NamePrefix + "Built-in Audio"),
        };
        Assert.Equal("usb", PcSound.InputAfterHiding(devices, "usb")?.Id);
        Assert.Equal("mic", PcSound.InputAfterHiding(devices, "unplugged")?.Id);
        Assert.Equal("mic", PcSound.InputAfterHiding(devices, null)?.Id);
        Assert.Null(PcSound.InputAfterHiding(devices[2..], "usb"));
    }
}
