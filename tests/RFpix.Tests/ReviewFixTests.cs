// ReviewFixTests.cs - checks for the problems found in the second pass of the Dec 23, 2026 code review: damaged
// template files, sound samples that can't be sound, requests answered twice, and pictures received during a move.

using System.Text;
using RFpix.Audio;
using RFpix.FmSignal;
using RFpix.Gallery;
using RFpix.HamDrm;
using RFpix.HamDrm.Coding;
using RFpix.Imaging;
using RFpix.Send;
using RFpix.Templates;
using Xunit;

namespace RFpix.Tests;

public class ReviewFixTests
{
    [Theory]
    [InlineData("""{"Name":null,"Items":null}""")]
    [InlineData("""{"Name":"x","Items":[null]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Text","Text":null}]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Text","Field":"Name","Label":null,"Font":null}]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Table","Columns":[null]}]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Table","Columns":[{"Kind":"Date","Heading":null}]}]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Image","ImageData":"AAAA"}]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Image","ImageData":""}]}""")]
    [InlineData("""{"Name":"x","Items":[{"Kind":"Image","ImageData":"not base64!"}]}""")]
    public void A_template_file_with_something_missing_can_still_be_shown(string json)
    {
        var t = OverlayTemplate.FromJson(json);
        var picture = new DecodedPicture(64, 48, Enumerable.Repeat((byte)128, 64 * 48 * 4).ToArray());
        var fields = TemplateFields.Sample("N0CALL", "AA00");
        t.Codes();
        t.ShowsFrequency();
        foreach (var item in t.Items) item.Describe();
        Assert.Equal(64, OverlayRenderer.Draw(picture, t.Copy(), fields).Width);
        Assert.NotNull(QslCards.WithLogItems(t));
    }

    [Fact]
    public void Samples_that_cant_be_sound_are_made_silence()
    {
        var sound = new[] { 0.5f, float.NaN, -1f, float.PositiveInfinity, float.NegativeInfinity, 1e30f, 2f, float.NaN };
        Assert.Equal(4, CleanSound.Clean(sound, 7));
        Assert.Equal(new[] { 0.5f, 0, -1f, 0, 0, 0, 2f }, sound[..7]);
        Assert.True(float.IsNaN(sound[7]));   // past the count: not touched
    }

    [Fact]
    public void A_picture_is_still_received_after_samples_that_cant_be_sound()
    {
        var data = new byte[1500];
        new Random(3).NextBytes(data);
        var mode = FmSignalMode.ById(1)!;
        var (wrapped, k) = FountainFile.Wrap(data, "jp2", mode.PieceBytes, 20);
        var sound = FmSignalTransmitter.Audio(wrapped, k, mode, 77, new FmFileInfo("N0CALL", "a.jp2"));
        var lead = new float[48000];
        lead[1000] = float.NaN;
        lead[2000] = 1e30f;
        var receiver = new FmSignalLiveReceiver();
        int got = 0;
        receiver.FileReceived += (_, _) => got++;
        foreach (var part in new[] { lead, sound })
            foreach (var chunk in part.Chunk(4800))
            {
                CleanSound.Clean(chunk, chunk.Length);   // as the Receive tab does with all its sound
                receiver.AddSamples(chunk, chunk.Length, 48000);
            }
        receiver.EndOfAudio();
        Assert.Equal(1, got);
    }

    [Fact]
    public void A_request_that_lists_the_same_pieces_over_and_over_isnt_one()
    {
        var text = new StringBuilder("5\nH_OK\n100\n0\n");
        while (text.Length < 99_000) text.Append("-1\n32767\n0\n");
        Assert.Null(BsrRequest.Parse(Encoding.Latin1.GetBytes(text.ToString())));
        // A real request, with one long run, still reads.
        var run = BsrRequest.Parse(Encoding.Latin1.GetBytes("5\nH_OK\n100\n0\n-1\n32767\n-99\n"))!;
        Assert.Equal(32768, run.Missing.Count);
    }

    [Theory]
    [InlineData(30, 10)]   // the second station needs fewer than were sent
    [InlineData(10, 30)]   // ... or more
    [InlineData(20, 20)]
    public void An_answer_combined_with_one_already_sent_has_only_new_pieces(int sentNeed, int newNeed)
    {
        var picture = new byte[20000];
        new Random(1).NextBytes(picture);
        var settings = new TransmitSettings(HamDrmMode.B, HamDrmBandwidth.Wide, 16, HamDrmInterleave.Long, HamDrmProtection.High);
        var (name, data) = FountainFile.WrapFor(picture, "jp2", "a", settings, 10);
        var log = new SentLog();
        var sent = log.Add(name, "a.jp2", data, settings);
        FixPlan Ask(int n) => log.Answer(new BsrRequest(sent.TransportId, sent.PieceSize, Enumerable.Range(0, n).ToList()))!;
        var first = Ask(sentNeed);
        log.Sending(first);
        var second = Ask(newNeed);
        foreach (var both in new[] { SentLog.Combine(first, second)!, SentLog.Combine(second, first)! })
        {
            Assert.True(both.Pieces[0] > first.Pieces[^1], "it sends pieces that already went out");
            Assert.Equal(Math.Max(first.Pieces.Count, second.Pieces.Count), both.Pieces.Count);
            Assert.Equal(both.Pieces[^1] + 1, both.File.Pieces);
            // The pieces are the right ones: any of them rebuild the picture with the rest of the source.
            int k = FountainFile.SourcePiecesOf(name)!.Value, lost = both.Pieces.Count;
            var back = FountainFile.Unwrap(both.File.Data, k, sent.PieceSize, i => i >= lost && i < k || both.Pieces.Contains(i));
            Assert.Equal(picture, back!.Value.File);
        }
    }

    [Fact]
    public void A_sound_output_that_stops_asking_for_sound_is_noticed()
    {
        var watch = new StallWatch(TimeSpan.FromSeconds(3));
        var t = new DateTime(2026, 12, 23, 19, 0, 0);
        for (int i = 0; i < 100; i++) Assert.False(watch.Stalled(i, t = t.AddSeconds(0.1)));   // playing
        Assert.False(watch.Stalled(99, t.AddSeconds(2.9)));
        Assert.True(watch.Stalled(99, t.AddSeconds(3)));
        Assert.False(watch.Stalled(100, t.AddSeconds(3.1)));                                   // it carried on
    }

    [Fact]
    public void Pictures_received_while_the_others_are_moving_come_too()
    {
        string old = Path.Combine(Path.GetTempPath(), "rfpix-late-" + Guid.NewGuid().ToString("N")), fresh = old + "-new";
        try
        {
            string digital = Path.Combine(old, "Received", "Digital");
            Directory.CreateDirectory(digital);
            File.WriteAllBytes(Path.Combine(digital, "first.jp2"), new byte[] { 1 });
            var result = PictureFolders.Move(old, fresh, (_, _) =>
            {
                File.WriteAllBytes(Path.Combine(digital, "late.jp2"), new byte[] { 2 });
                GalleryIndex.Add(digital, new GalleryEntry("late.jp2", new DateTime(2026, 12, 23, 19, 0, 0), "late.jp2", "W9ABC", "Mode B"));
            });
            Assert.Null(result.Problem);
            Assert.Equal(1, result.Moved);
            Assert.True(File.Exists(Path.Combine(digital, "late.jp2")));
            var late = PictureFolders.Move(old, fresh, except: result.Files);
            Assert.Equal(1, late.Moved);
            var there = GalleryIndex.List(Path.Combine(fresh, "Received", "Digital"));
            Assert.Equal(2, there.Count);
            Assert.Equal("W9ABC", there.Single(e => e.File == "late.jp2").Callsign);
            Assert.False(Directory.Exists(digital));
        }
        finally
        {
            foreach (string f in new[] { old, fresh }) if (Directory.Exists(f)) Directory.Delete(f, true);
        }
    }
}
