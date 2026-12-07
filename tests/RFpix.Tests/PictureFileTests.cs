// PictureFileTests.cs - checks opening pictures and making and reading JPEG and AVIF,
// which Magick.NET does (see Pictures.cs).

using RFpix.Imaging;
using RFpix.Send;
using Xunit;

namespace RFpix.Tests;

public class PictureFileTests
{
    private static DecodedPicture Photo(int w, int h) => PictureScaler.Resize(OptimizerTests.TestPhoto(), w, h);

    private static double Difference(DecodedPicture a, DecodedPicture b)
    {
        double sum = 0;
        for (int i = 0; i < a.Bgra.Length; i++) sum += Math.Abs(a.Bgra[i] - b.Bgra[i]);
        return sum / a.Bgra.Length;
    }

    /// <summary>A BMP file written byte by byte (not by Magick.NET): 24-bit, 32-bit or 8-bit with a palette;
    /// top-down when <paramref name="topDown"/>; with <paramref name="extra"/> bytes on the end that the
    /// header's file size doesn't count (as some paint programs leave). Red on the left half, blue on the right.</summary>
    private static byte[] Bmp(int bits, bool topDown = false, int w = 64, int h = 48, int extra = 0)
    {
        int bytesPer = bits / 8, row = (w * bytesPer + 3) / 4 * 4, palette = bits == 8 ? 256 * 4 : 0;
        int offset = 14 + 40 + palette, size = offset + row * h;
        var b = new byte[size + extra];
        void U16(int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); }
        void U32(int at, int v) { U16(at, v & 0xFFFF); U16(at + 2, (v >> 16) & 0xFFFF); }
        b[0] = (byte)'B'; b[1] = (byte)'M'; U32(2, size); U32(10, offset);
        U32(14, 40); U32(18, w); U32(22, topDown ? -h : h); U16(26, 1); U16(28, bits); U32(34, row * h); U32(38, 2835); U32(42, 2835);
        if (bits == 8) { U32(46, 256); b[54 + 1 * 4 + 2] = 255; b[54 + 2 * 4 + 0] = 255; }   // colour 1 red, colour 2 blue (BGR0)
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int at = offset + y * row + x * bytesPer;
                bool left = x < w / 2;
                if (bits == 8) b[at] = (byte)(left ? 1 : 2);
                else { b[at] = (byte)(left ? 0 : 255); b[at + 1] = 0; b[at + 2] = (byte)(left ? 255 : 0); if (bits == 32) b[at + 3] = 255; }
            }
        return b;
    }

    [Theory]
    [InlineData(24, false)]
    [InlineData(24, true)]
    [InlineData(32, false)]
    [InlineData(8, false)]
    [InlineData(24, false, 40)]   // KO3D's "73 COLORFUL DAY.bmp": 40 bytes more than its header says
    public void BMP_pictures_open_for_sending(int bits, bool topDown, int extra = 0)
    {
        // KO3D (Dec 6, 2026): "Program won't accept any of my bitmaps". His file's header gave its
        // size as 40 bytes less than it is; ImageMagick refused it, while other programs open it.
        string folder = Path.Combine(Path.GetTempPath(), "rfpix-bmp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"73 COLORFUL DAY {bits}.bmp");
        File.WriteAllBytes(path, Bmp(bits, topDown, extra: extra));
        try
        {
            DecodedPicture picture;
            try { picture = Pictures.Load(path); }
            catch (PictureException ex) { throw new Xunit.Sdk.XunitException($"{ex.Message} ({ex.InnerException?.GetType().Name}: {ex.InnerException?.Message})"); }
            Assert.Equal((64, 48), (picture.Width, picture.Height));
            int left = (24 * 64 + 8) * 4, right = (24 * 64 + 56) * 4;   // BGRA
            Assert.True(picture.Bgra[left + 2] > 200 && picture.Bgra[left] < 50, "the left half is red");
            Assert.True(picture.Bgra[right] > 200 && picture.Bgra[right + 2] < 50, "the right half is blue");
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void AVIF_comes_back_looking_like_the_picture()
    {
        var picture = Photo(640, 480);
        var file = Pictures.EncodeAvif(picture, 50);
        Assert.Equal(PictureFormat.Avif, PictureFormats.Detect(file));
        var back = Pictures.Decode(file);
        Assert.Equal((640, 480), (back.Width, back.Height));
        Assert.True(Difference(picture, back) < 10, $"average difference {Difference(picture, back):0.0}");
    }

    [Fact]
    public void JPEG_comes_back_looking_like_the_picture()
    {
        var picture = Photo(320, 240);
        var file = Pictures.EncodeJpeg(picture, 80);
        Assert.Equal(PictureFormat.Jpeg, PictureFormats.Detect(file));
        var back = Pictures.Decode(file);
        Assert.Equal((320, 240), (back.Width, back.Height));
        Assert.True(Difference(picture, back) < 8, $"average difference {Difference(picture, back):0.0}");
    }

    [Fact]
    public void Higher_quality_makes_bigger_files()
    {
        var picture = Photo(320, 240);
        Assert.True(Pictures.EncodeAvif(picture, 30).Length < Pictures.EncodeAvif(picture, 70).Length);
        Assert.True(Pictures.EncodeJpeg(picture, 30).Length < Pictures.EncodeJpeg(picture, 70).Length);
    }

    [Fact]
    public void A_picture_file_opens_for_sending()
    {
        // A test picture (a JPEG) saved to a file, then opened as the operator would.
        string path = Path.Combine(Path.GetTempPath(), $"rfpix-open-test-{Guid.NewGuid():N}.jpg");
        try
        {
            File.WriteAllBytes(path, TestTransmissions.All[0].Picture());
            var picture = Pictures.Load(path);
            Assert.True(picture.Width > 100 && picture.Height > 100);
            Assert.All(Enumerable.Range(0, picture.Width * picture.Height), i => Assert.Equal(255, picture.Bgra[i * 4 + 3]));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_file_that_isnt_a_picture_gives_a_plain_message()
    {
        string path = Path.Combine(Path.GetTempPath(), $"rfpix-open-test-{Guid.NewGuid():N}.jpg");
        try
        {
            File.WriteAllText(path, "not a picture");
            Assert.Throws<PictureException>(() => Pictures.Load(path));
            Assert.Throws<PictureException>(() => Pictures.Decode(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Auto_fits_an_AVIF_into_two_minutes_with_a_bigger_picture_than_JPEG_2000()
    {
        var fitter = new PictureFitter(Pictures.Encode);
        var photo = OptimizerTests.TestPhoto();
        var avif = fitter.Auto(photo, "tower", PictureFormat.Avif, SendProfile.NetRepeater);
        var jp2 = fitter.Auto(photo, "tower", PictureFormat.Jpeg2000, SendProfile.NetRepeater);
        Assert.True(avif.FitsTarget, $"{avif.Duration}");
        Assert.Equal("tower.avif", avif.FileName);
        Assert.True(avif.Picture.Width > jp2.Picture.Width, $"AVIF {avif.Picture.Width}, JPEG 2000 {jp2.Picture.Width}");
        Assert.Equal(avif.Picture.Width, Pictures.Decode(avif.File).Width);
    }

    [Fact]
    public void An_AVIF_with_Reed_Solomon_goes_over_the_air_and_arrives_exactly()
    {
        var profile = SendProfile.NetRepeater with { Qam = 64, ReedSolomon = 1, TargetSeconds = 30 };
        var fitted = new PictureFitter(Pictures.Encode).Auto(OptimizerTests.TestPhoto(), "tower", PictureFormat.Avif, profile);
        Assert.Equal("tower.rs1", fitted.SendName);
        var (received, _, _) = TransmitterTests.Receive(fitted.Transmitter("KD9DD"));
        Assert.Equal("tower.avif", received?.Name);
        Assert.Equal(fitted.File, received!.Data);
        Assert.Equal(fitted.Picture.Width, Pictures.Decode(received.Data).Width);
    }
}
