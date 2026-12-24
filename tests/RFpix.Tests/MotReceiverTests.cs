// MotReceiverTests.cs - HamDRM files put back together from odd or mixed pieces (code review, Dec 23, 2026): a longer
// picture's pieces whose header was missed, then a shorter one with the same number, made the Reed-Solomon repair fail, and
// fail again with every chunk of sound after, until listening was stopped.

using System.Text;
using RFpix.HamDrm;
using RFpix.HamDrm.Coding;
using RFpix.Imaging;
using Xunit;

namespace RFpix.Tests;

public class MotReceiverTests
{
    private static byte[] WithCrc(List<byte> b)
    {
        int crc = Crc.Crc16(b.ToArray());
        b.Add((byte)(crc >> 8)); b.Add((byte)crc);
        return b.ToArray();
    }

    // One packet holding a whole data group, both checksums right.
    private static byte[] Packet(int type, int segment, bool last, byte[] data, int id = 5)
    {
        var group = new List<byte> { (byte)(0x70 | type), 0, (byte)((last ? 0x80 : 0) | segment >> 8), (byte)segment, 0x12,
                                     (byte)(id >> 8), (byte)id, (byte)(data.Length >> 8), (byte)data.Length };
        group.AddRange(data);
        var packet = new List<byte> { 0xC0 };
        packet.AddRange(WithCrc(group));
        return WithCrc(packet);
    }

    private static byte[] Header(int size, string name)
    {
        var n = Encoding.Latin1.GetBytes(name);
        var h = new List<byte> { (byte)(size >> 20), (byte)(size >> 12), (byte)(size >> 4), (byte)((size & 15) << 4), 0, 0, 0,
                                 0xC0 | 12, (byte)(n.Length + 1), 0 };
        h.AddRange(n);
        return h.ToArray();
    }

    [Fact]
    public void Pieces_of_a_longer_file_whose_header_was_missed_dont_spoil_the_next_one()
    {
        var mot = new MotReceiver();
        for (int i = 0; i < 30; i++) if (i != 3) mot.AddPacket(Packet(4, i, i == 29, new byte[100]));
        // Then a shorter file with the same number: its header, and all its pieces.
        var file = Enumerable.Range(0, 900).Select(i => (byte)(i * 7)).ToArray();
        var sent = RsFile.Wrap(file, "jpg", 1);
        mot.AddPacket(Packet(3, 0, true, Header(sent.Length, "image.rs1")));
        ReceivedFile? got = null;
        int pieces = (sent.Length + 99) / 100;
        for (int i = 0; i < pieces; i++)
            if (i != 2) got ??= mot.AddPacket(Packet(4, i, i == pieces - 1, sent[(i * 100)..Math.Min(sent.Length, i * 100 + 100)]));
        got ??= mot.FinishWithRepairs();                          // the piece left out is repaired
        Assert.NotNull(got);
        Assert.Null(got.Problem);
        Assert.Equal(file, got.Data[..file.Length]);
    }

    [Fact]
    public void Odd_pieces_never_make_an_error()
    {
        var rnd = new Random(7);
        string[] names = { ".jpg", ".rs1", ".rs2", ".rs4", ".fc3", ".fc9", "" };
        for (int t = 0; t < 20000; t++)
        {
            var mot = new MotReceiver();
            int size = rnd.Next(1, 3000), piece = rnd.Next(8, 400), parts = rnd.Next(1, 14);
            string name = "a" + names[rnd.Next(names.Length)];
            for (int i = 0; i < parts; i++)
            {
                if (rnd.Next(4) == 0 || i == 0 && rnd.Next(2) == 0) mot.AddPacket(Packet(3, 0, true, Header(rnd.Next(6) == 0 ? rnd.Next(0, 200000) : size, name)));
                var data = new byte[rnd.Next(8) == 0 ? rnd.Next(0, 400) : piece];
                rnd.NextBytes(data);
                mot.AddPacket(Packet(4, rnd.Next(10) == 0 ? rnd.Next(0, 300) : i, rnd.Next(6) == 0, data));
            }
            mot.FinishWithRepairs();
            _ = mot.Unfinished();
            mot.EndOfTransmission();
        }
    }

    [Theory]
    [InlineData(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10 }, true)]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, true)]
    [InlineData(new byte[] { (byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a' }, true)]
    [InlineData(new byte[] { (byte)'B', (byte)'M', 0, 0 }, true)]
    [InlineData(new byte[] { (byte)'<', (byte)'s', (byte)'v', (byte)'g' }, false)]
    [InlineData(new byte[] { (byte)'h', (byte)'i' }, false)]
    public void Only_picture_files_are_opened_when_received(byte[] start, bool shown) =>
        Assert.Equal(shown, PictureFormats.IsShown(start));
}
