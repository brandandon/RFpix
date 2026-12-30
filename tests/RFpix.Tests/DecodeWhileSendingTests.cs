// DecodeWhileSendingTests.cs - Settings > Misc "Decode while sending" (Dan, Dec 30, 2026): ticked (as it starts),
// RFpix goes on decoding the radio's sound while it transmits; unticked, the receivers get nothing then, and only a
// picture already arriving is finished.

using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RFpix.Analog;
using RFpix.Audio;
using RFpix.HamDrm;
using RFpix.Hybrid;
using RFpix.Imaging;
using RFpix.Radio;
using RFpix.Settings;
using RFpix.Tests.Bench;
using RFpix.Upload;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

[Collection("Pictures folder changed, on its own")]
public class DecodeWhileSendingTests
{
    [Fact]
    public void Decoding_while_sending_is_on_to_start_with() => Assert.True(new AppSettings().DecodeWhileSending);

    [AvaloniaFact]
    public void With_the_box_ticked_what_arrives_while_sending_is_decoded() =>
        With(PictureMode.Analog, page =>
        {
            AppSettings.Current.DecodeWhileSending = true;
            SendSupport.OnTheAir = true;
            Feed(page, "_input", Robot36());
            Assert.Single(Kept(page));
        });

    [AvaloniaFact]
    public void Unticked_nothing_that_arrives_while_sending_is_decoded_and_afterwards_it_is_again() =>
        With(PictureMode.Analog, page =>
        {
            AppSettings.Current.DecodeWhileSending = false;
            SendSupport.OnTheAir = true;
            Feed(page, "_input", Robot36());
            Assert.Empty(Kept(page));

            SendSupport.OnTheAir = false;
            Feed(page, "_input", Robot36());
            Assert.Single(Kept(page));
        });

    [AvaloniaFact]
    public void Unticked_a_recording_played_while_sending_is_still_decoded() =>
        With(PictureMode.Analog, page =>
        {
            AppSettings.Current.DecodeWhileSending = false;
            SendSupport.OnTheAir = true;
            Feed(page, "_player", Robot36());
            Assert.Single(Kept(page));
        });

    [AvaloniaFact]
    public void Unticked_an_analog_picture_arriving_when_sending_starts_is_kept_as_far_as_it_got() =>
        With(PictureMode.Analog, page =>
        {
            AppSettings.Current.DecodeWhileSending = false;
            var sound = Robot36();
            Feed(page, "_input", sound[..(sound.Length * 3 / 4)]);
            Assert.Empty(Kept(page));                       // still arriving
            SendSupport.OnTheAir = true;
            Feed(page, "_input", new float[48000]);
            Assert.Single(Kept(page));
        });

    [AvaloniaFact]
    public void Unticked_a_partly_received_DRM_file_keeps_its_pieces_for_a_fix_request() =>
        With(PictureMode.Drm, page =>
        {
            AppSettings.Current.DecodeWhileSending = false;
            var data = new byte[9000];
            new Random(3).NextBytes(data);
            var settings = new TransmitSettings(HamDrmMode.B, HamDrmBandwidth.Wide, 16, HamDrmInterleave.Long, HamDrmProtection.High);
            var sound = new HamDrmTransmitter("tower.jp2", data, settings, "N0CALL").Audio();
            var receiver = (HamDrmReceiver)Private(page, "_receiver");
            ReceivedFile? received = null;
            receiver.FileReceived += f => received = f;

            int cut = sound.Length * 3 / 5;
            Feed(page, "_input", sound[..cut]);
            Assert.NotNull(receiver.Heard);                 // arriving
            SendSupport.OnTheAir = true;
            Feed(page, "_input", sound[cut..]);             // (the rest, which would complete it if it were decoded)
            Feed(page, "_input", new float[5 * 48000]);

            Assert.Null(receiver.Heard);
            Assert.Null(received);
            var incomplete = Assert.Single(receiver.Incomplete);
            Assert.Equal("tower.jp2", incomplete.File.Name);
            Assert.NotEmpty(incomplete.File.Missing);
        });

    [AvaloniaFact]
    public async Task Unticked_an_RF_Hybrid_picture_arriving_when_sending_starts_is_still_finished()
    {
        using var setup = new Setup(PictureMode.Hybrid);
        AppSettings.Current.DecodeWhileSending = false;
        var mode = HybridMode.Quick;
        var picture = SstvEncoder.Fit(HfPictureBench.Pictures().First(p => p.Name == "astronaut").Picture, mode.Width, mode.Height);
        var sound = HybridPicture.Transmit(picture, mode, "N0CALL", "live.jpg");
        var hybrid = (HybridLiveReceiver)Private(setup.Page, "_hybrid");

        // Arriving until it's found and most of it is in.
        int fed = 0;
        while (fed < sound.Length * 7 / 10 || hybrid.Heard is null)
        {
            Assert.True(fed < sound.Length * 9 / 10, "The picture was never found.");
            int n = Math.Min(48000, sound.Length - fed);
            Feed(setup.Page, "_input", sound[fed..(fed + n)]);
            fed += n;
            await Task.Delay(150);
        }

        SendSupport.OnTheAir = true;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(120);
        while (hybrid.Heard is not null || !setup.Saved())
        {
            Assert.True(DateTime.UtcNow < until, "The picture was never finished.");
            Feed(setup.Page, "_input", new float[48000]);
            await Task.Delay(150);
        }
    }

    [Fact]
    public async Task A_transmission_counts_as_on_the_air_only_while_its_sound_goes_out()
    {
        var settings = AppSettings.Current;               // in memory only: put back below
        var (was, radio) = (settings.OutputDeviceId, settings.Radio);
        try
        {
            (settings.OutputDeviceId, settings.Radio) = ("pretend", new RadioSettings());
            var output = new PretendOutput();
            Assert.False(SendSupport.OnTheAir);
            bool whilePreparing = true;
            await SendSupport.SendSoundAsync(() => { whilePreparing = SendSupport.OnTheAir; return new float[4800]; }, "a test",
                                             output, () => 1, _ => { }, new Progress<double>(), CancellationToken.None);
            Assert.False(whilePreparing);
            Assert.True(output.OnTheAirWhilePlaying);
            Assert.False(SendSupport.OnTheAir);

            output.Fail = true;
            await Assert.ThrowsAsync<AudioException>(() => SendSupport.SendSoundAsync(() => new float[4800], "a test", output,
                () => 1, _ => { }, new Progress<double>(), CancellationToken.None));
            Assert.False(SendSupport.OnTheAir);
        }
        finally { (settings.OutputDeviceId, settings.Radio) = (was, radio); }
    }

    private sealed class PretendOutput : IAudioOutput
    {
        public bool OnTheAirWhilePlaying { get; private set; }
        public bool Fail { get; set; }

        public IReadOnlyList<AudioDeviceInfo> GetDevices() => new[] { new AudioDeviceInfo("pretend", "Pretend output") };

        public Task PlayAsync(string deviceId, float[] samples, int sampleRate, Func<double>? level, IProgress<double>? progress,
                              CancellationToken cancel)
        {
            OnTheAirWhilePlaying = SendSupport.OnTheAir;
            return Fail ? Task.FromException(new AudioException("It broke.")) : Task.CompletedTask;
        }

        public void Dispose() { }
    }

    // ---- a Receive page on its own, fed as the sound card or the recording player would ----

    /// <summary>A Receive page saving into a folder of its own; the settings are put back afterwards.</summary>
    private sealed class Setup : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("rfpix-sending-");
        private readonly (UploadSettings, string?, PictureMode, bool) _was;

        public ReceivePage Page { get; }

        /// <summary>Whether a received picture has been saved in the pictures folder.</summary>
        public bool Saved() => Directory.Exists(AppSettings.Current.PicturesFolder)
            && Directory.EnumerateFiles(AppSettings.Current.PicturesFolder!, "*.png", SearchOption.AllDirectories).Any();

        public Setup(PictureMode mode)
        {
            var s = AppSettings.Current;   // in memory only
            _was = (s.Upload, s.PicturesFolder, s.Mode, s.DecodeWhileSending);
            s.PicturesFolder = Path.Combine(_folder.FullName, "pictures");
            s.Upload = new UploadSettings { Folder = Path.Combine(_folder.FullName, "web"), SaveCopies = false, Upload = false };
            s.SetMode(mode, save: false);
            Page = new ReceivePage();
        }

        public void Dispose()
        {
            SendSupport.OnTheAir = false;
            Page.Dispose();
            var s = AppSettings.Current;
            var (upload, pictures, mode, decode) = _was;
            (s.Upload, s.PicturesFolder, s.DecodeWhileSending) = (upload, pictures, decode);
            s.SetMode(mode, save: false);
            try { _folder.Delete(recursive: true); } catch (IOException) { /* still in use: the system clears it later */ }
        }
    }

    private static void With(PictureMode mode, Action<ReceivePage> test)
    {
        using var setup = new Setup(mode);
        test(setup.Page);
    }

    // A whole Robot 36 picture, with a second of quiet after it.
    private static float[] Robot36()
    {
        var grey = new byte[320 * 240 * 4];
        Array.Fill(grey, (byte)128);
        var audio = SstvEncoder.Audio(new DecodedPicture(320, 240, grey), SstvModes.Get(SstvMode.Robot36));
        Array.Resize(ref audio, audio.Length + 48000);
        return audio;
    }

    /// <summary>Feeds sound as <paramref name="from"/> ("_input", the radio; "_player", a recording) and waits until it's
    /// been processed.</summary>
    private static void Feed(ReceivePage page, string from, float[] audio)
    {
        var onSamples = typeof(ReceivePage).GetMethod("OnSamples",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var source = Private(page, from);
        var pump = (AudioPump)Private(page, "_pump");
        const int chunk = 4800;
        for (int pos = 0, n = 0; pos < audio.Length; pos += chunk, n++)
        {
            int count = Math.Min(chunk, audio.Length - pos);
            onSamples.Invoke(page, new object[] { source, new AudioSamplesEventArgs(audio[pos..(pos + count)], count, 48000) });
            if (n % 200 == 199) pump.Flush();      // (never more waiting than the queue holds)
        }
        pump.Flush();
        Dispatcher.UIThread.RunJobs();
    }

    private static System.Collections.IList Kept(ReceivePage page) => (System.Collections.IList)Private(page, "_kept");

    private static object Private(object of, string field) =>
        of.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(of)!;
}
