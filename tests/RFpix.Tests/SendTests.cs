// SendTests.cs - checks the Send page's parts without a screen or sound card:
//   - the test transmissions: their pictures are built in, and every one decodes
//     in RFpix's receiver to the exact picture, with its settings and the callsign;
//   - the level, which follows the slider while the sound plays;
//   - the send sequence: the radio (Hamlib's pretend "Dummy" radio) is keyed before the
//     sound starts, stays keyed while it plays, and is always released: at the end,
//     on Stop, and when the sound device fails.

using RFpix.Audio;
using RFpix.HamDrm;
using RFpix.Radio;
using RFpix.Send;
using Xunit;

namespace RFpix.Tests;

public class SendTests
{
    // ---- the test transmissions ----

    [Fact]
    public void There_are_fourteen_tests_each_with_its_own_picture_and_settings()
    {
        // Tests 3, 7, 8 and 9 were retired (Nov 14, 2026); their numbers aren't reused. Tests 14 to 17
        // send RFpix's FM signal at FM 2 to FM 5, and test 21 at FM 6 (18 to 20 are RF-Hybrid's, in RFpix-Fast).
        var all = TestTransmissions.All;
        Assert.Equal(new[] { 1, 2, 4, 5, 6, 10, 11, 12, 13, 14, 15, 16, 17, 21 }, all.Select(t => t.Number));
        Assert.Equal(14, all.Select(t => (t.Settings, t.ReedSolomon, t.RepairPercent, t.FmSpeed)).Distinct().Count());
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0 }, all.Select(t => t.ReedSolomon));
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 20, 50, 75, 20, 20, 20, 20, 20 }, all.Select(t => t.RepairPercent));
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, all.Where(t => t.FmMode is not null).Select(t => t.FmSpeed));
        Assert.Equal("rfpix-test-10.rs2", all[5].SendName);   // sent wrapped, as QSSTV sends RS files
        Assert.Matches(@"^rfpix-test-12\.fc\d+$", all[7].SendName);
        // The fountain tests have test 10's settings, so they compare directly with RS2.
        Assert.All(all.Where(t => t.RepairPercent > 0 && t.FmMode is null), t => Assert.Equal(all[5].Settings, t.Settings));
        Assert.EndsWith("Fountain 50%", all[7].SettingsText);
        foreach (var t in all)
        {
            var picture = t.Picture();
            Assert.True(picture.Length is > 3000 and < 9000, $"{t.FileName} is {picture.Length} bytes");
            Assert.Equal(new byte[] { 0xFF, 0xD8 }, picture[..2]);   // a JPEG
            Assert.StartsWith("rfpix-test-", t.FileName);
        }
    }

    public static IEnumerable<object[]> Numbers() => TestTransmissions.All.Where(t => t.FmMode is null).Select(t => new object[] { t.Number });
    public static IEnumerable<object[]> FmNumbers() => TestTransmissions.All.Where(t => t.FmMode is not null).Select(t => new object[] { t.Number });

    [Theory]
    [MemberData(nameof(FmNumbers))]
    public void Every_FM_test_transmission_decodes_to_its_exact_picture(int number)
    {
        var test = TestTransmissions.All.Single(t => t.Number == number);
        Assert.InRange(test.Duration.TotalSeconds, 5, 30);
        var sound = test.Audio("N0CALL");
        Assert.Equal(test.Duration.TotalSeconds, sound.Length / 48000.0, 3);
        var live = new RFpix.FmSignal.FmSignalLiveReceiver();
        RFpix.FmSignal.FmReceivedFile? received = null;
        live.FileReceived += (f, _) => received = f;
        var all = new float[24000].Concat(sound).Concat(new float[48000 * 7]).ToArray();
        for (int pos = 0; pos + 480 <= all.Length; pos += 480) live.AddSamples(all[pos..(pos + 480)], 480, 48000);
        Assert.Equal(test.FileName, received?.Name);
        Assert.Equal("N0CALL", received!.Callsign);
        Assert.Equal(test.Picture(), received.Data);
        Assert.Equal(test.FmMode, received.Mode);
    }

    [Theory]
    [MemberData(nameof(Numbers))]
    public void Every_test_transmission_decodes_to_its_exact_picture(int number)
    {
        var test = TestTransmissions.All.Single(t => t.Number == number);
        var tx = test.Transmitter("KD9DD");
        Assert.InRange(tx.Duration.TotalSeconds, 20, test.ReedSolomon > 0 ? 120 : 90);   // short enough to send a few in a row

        var (received, callsigns, fac) = TransmitterTests.Receive(tx);

        Assert.Equal(test.FileName, received?.Name);
        Assert.Equal(test.Picture(), received!.Data);
        Assert.Contains("KD9DD", callsigns);
        Assert.Equal((test.Settings.Qam, test.Settings.Interleave, test.Settings.Protection, test.Settings.Bandwidth),
                     (fac!.Qam, fac.Interleave, fac.Protection, fac.Bandwidth));
    }

    [Fact]
    public void The_receiver_reports_each_setting_heard_for_the_screens_boxes()
    {
        var test = TestTransmissions.All.Single(t => t.Number == 10);   // B, 2.5 kHz, 16-QAM, long, high, RS2
        var signal = test.Transmitter("KD9DD").Audio();
        var audio = new float[signal.Length + 48000];
        Array.Copy(signal, 0, audio, 24000, signal.Length);
        var receiver = new HamDrmReceiver();
        HeardSettings? last = null;
        receiver.Decided += _ => { if (receiver.Heard is { Fac: not null, ReedSolomon: not null } h) last = h; };
        for (int pos = 0; pos + 480 <= audio.Length; pos += 480) receiver.AddSamples(audio[pos..(pos + 480)], 480, 48000);

        Assert.NotNull(last);
        Assert.Equal(HamDrmMode.B, last!.Mode);
        Assert.Equal((HamDrmBandwidth.Wide, 16, HamDrmInterleave.Long, HamDrmProtection.High),
                     (last.Fac!.Bandwidth, last.Fac.Qam, last.Fac.Interleave, last.Fac.Protection));
        Assert.Equal(2, last.ReedSolomon);
        Assert.Equal("KD9DD", last.Callsign);
    }

    // ---- the sound that goes to the radio ----

    [Fact]
    public void The_sound_has_a_lead_in_when_keyed_a_tail_always_and_the_chosen_level()
    {
        var signal = Enumerable.Repeat(0.5f, 48000).ToArray();
        var keyed = Transmission.Prepare(signal, 0.4, keyed: true);
        int lead = 48000 * 3 / 10, tail = 48000 / 2;
        Assert.Equal(lead + 48000 + tail, keyed.Length);
        Assert.All(keyed[..lead], s => Assert.Equal(0f, s));
        Assert.All(keyed[lead..(lead + 48000)], s => Assert.Equal(0.2f, s, 6));
        Assert.All(keyed[^tail..], s => Assert.Equal(0f, s));

        var vox = Transmission.Prepare(signal, 1.5, keyed: false);   // VOX: no silence before the sound
        Assert.Equal(0.5f, vox[0]);                                   // and the level never goes above 100%
        Assert.Equal(48000 + tail, vox.Length);
    }

    // ---- the level, live ----

    [Fact]
    public void Moving_the_level_during_sending_changes_the_sound_smoothly()
    {
        double wanted = 1;
        var ramp = new LevelRamp(() => wanted);
        var chunk = Enumerable.Repeat(1f, 480).ToArray();
        ramp.Apply(chunk, 0, 480);
        Assert.All(chunk, s => Assert.Equal(1f, s));

        wanted = 0.1;                                  // the slider moves from 0 dB to -20 dB
        chunk = Enumerable.Repeat(1f, 480).ToArray();
        ramp.Apply(chunk, 0, 480);
        Assert.Equal(0.1f, chunk[^1], 5);              // there by the end of the next 10 ms
        for (int i = 1; i < 480; i++)                  // in small, even steps: no click
            Assert.InRange(chunk[i - 1] - chunk[i], 0f, 0.0025f);

        chunk = Enumerable.Repeat(1f, 480).ToArray();
        ramp.Apply(chunk, 0, 480);
        Assert.All(chunk, s => Assert.Equal(0.1f, s, 5));
    }

    [Fact]
    public void The_level_never_goes_above_100_percent_or_below_silence()
    {
        double wanted = 3;
        var ramp = new LevelRamp(() => wanted);
        Assert.Equal(1, ramp.Current);
        wanted = -1;
        ramp.Apply(new float[10], 0, 10);
        Assert.Equal(0, ramp.Current);
    }

    [Fact]
    public async Task The_sound_is_played_with_the_level_the_page_gives()
    {
        using var radio = RadioConnection.Open(Dummy());
        var output = new FakeOutput();
        await Transmission.SendAsync(new float[4800], output, "radio", radio, () => 0.25, null, CancellationToken.None);
        Assert.Equal(0.25, output.LevelSeen);
    }

    // ---- keying around the sound ----

    private static RadioSettings Dummy(PttMethod ptt = PttMethod.Cat) =>
        new() { Choice = "other", OtherModel = RadioConnection.DummyModel, BaudRate = 9600, Ptt = ptt };

    [Fact]
    public async Task The_radio_is_keyed_while_the_sound_plays_and_released_after()
    {
        using var radio = RadioConnection.Open(Dummy());
        var output = new FakeOutput { WhilePlaying = () => radio.ReadPtt() };
        await Transmission.SendAsync(new float[4800], output, "radio", radio, null, null, CancellationToken.None);

        Assert.Equal(new[] { true }, output.KeyedWhilePlaying);
        Assert.False(radio.IsKeyed);
        Assert.False(radio.ReadPtt());
    }

    [Fact]
    public async Task Stop_releases_the_radio()
    {
        using var radio = RadioConnection.Open(Dummy());
        using var stop = new CancellationTokenSource();
        var output = new FakeOutput { WhilePlaying = () => { stop.Cancel(); return radio.ReadPtt(); } };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Transmission.SendAsync(new float[4800], output, "radio", radio, null, null, stop.Token));
        Assert.False(radio.IsKeyed);
        Assert.False(radio.ReadPtt());
    }

    [Fact]
    public async Task A_sound_device_failure_releases_the_radio_and_says_why()
    {
        using var radio = RadioConnection.Open(Dummy());
        var output = new FakeOutput { Failure = new AudioException("The sound device disappeared.") };

        var ex = await Assert.ThrowsAsync<AudioException>(() =>
            Transmission.SendAsync(new float[4800], output, "radio", radio, null, null, CancellationToken.None));
        Assert.Equal("The sound device disappeared.", ex.Message);
        Assert.False(radio.ReadPtt());
    }

    [Fact]
    public async Task With_VOX_nothing_is_keyed()
    {
        using var radio = RadioConnection.Open(Dummy(PttMethod.Vox));
        var output = new FakeOutput { WhilePlaying = () => radio.IsKeyed };
        await Transmission.SendAsync(new float[4800], output, "radio", radio, null, null, CancellationToken.None);
        Assert.Equal(new[] { true }, output.KeyedWhilePlaying);   // "transmitting", by RFpix's account
        Assert.False(radio.IsKeyed);
    }

    [Fact]
    public async Task The_output_gets_ready_before_the_radio_is_keyed_and_a_failure_there_never_keys_it()
    {
        // The network output connects and logs in here: a wrong password or address mustn't key the radio.
        using var radio = RadioConnection.Open(Dummy());
        var output = new FakeOutput { WhilePreparing = () => radio.ReadPtt() };
        await Transmission.SendAsync(new float[4800], output, "radio", radio, null, null, CancellationToken.None);
        Assert.Equal(new[] { false }, output.KeyedWhilePreparing);

        var refusing = new FakeOutput { WhilePreparing = () => radio.ReadPtt(),
                                        PrepareFailure = new AudioException("The remote station refused the sound: wrong password.") };
        var ex = await Assert.ThrowsAsync<AudioException>(() =>
            Transmission.SendAsync(new float[4800], refusing, "radio", radio, null, null, CancellationToken.None));
        Assert.Contains("wrong password", ex.Message);
        Assert.Equal(new[] { false }, refusing.KeyedWhilePreparing);
        Assert.False(refusing.Played);
        Assert.False(refusing.HungUp);
        Assert.False(radio.ReadPtt());
    }

    [Fact]
    public async Task If_the_radio_cant_be_keyed_the_output_is_told_nothing_will_play()
    {
        var radio = RadioConnection.Open(Dummy());
        radio.Dispose();                                          // keying it now fails
        var output = new FakeOutput();
        await Assert.ThrowsAsync<RadioException>(() =>
            Transmission.SendAsync(new float[4800], output, "radio", radio, null, null, CancellationToken.None));
        Assert.True(output.HungUp);
        Assert.False(output.Played);
    }

    /// <summary>A pretend sound device: notes what happened instead of playing.</summary>
    private sealed class FakeOutput : IAudioOutput
    {
        public Func<bool>? WhilePlaying { get; init; }
        public Exception? Failure { get; init; }
        public List<bool> KeyedWhilePlaying { get; } = new();
        public Func<bool>? WhilePreparing { get; init; }
        public Exception? PrepareFailure { get; init; }
        public List<bool> KeyedWhilePreparing { get; } = new();
        public bool Played { get; private set; }
        public bool HungUp { get; private set; }
        public void Unprepare() => HungUp = true;

        public Task PrepareAsync(string deviceId, int sampleRate, CancellationToken cancel)
        {
            if (WhilePreparing is not null) KeyedWhilePreparing.Add(WhilePreparing());
            return PrepareFailure is null ? Task.CompletedTask : Task.FromException(PrepareFailure);
        }
        public double? LevelSeen { get; private set; }

        public IReadOnlyList<AudioDeviceInfo> GetDevices() => new[] { new AudioDeviceInfo("radio", "Speakers (USB Audio CODEC)") };

        public async Task PlayAsync(string deviceId, float[] samples, int sampleRate, Func<double>? level, IProgress<double>? progress,
                                    CancellationToken cancel)
        {
            await Task.Yield();
            Played = true;
            if (Failure is not null) throw Failure;
            LevelSeen = level?.Invoke();
            if (WhilePlaying is not null) KeyedWhilePlaying.Add(WhilePlaying());
            cancel.ThrowIfCancellationRequested();
        }

        public void Dispose() { }
    }
}
