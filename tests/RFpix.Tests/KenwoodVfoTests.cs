using System.Net;
using System.Net.Sockets;
using System.Text;
using RFpix.Radio;
using Xunit;

namespace RFpix.Tests;

/// <summary>A Kenwood's A/B button (GitHub issue 63, a TS-570S; 0.9.5): RFpix went on showing the frequency of the VFO in use
/// when it connected, because Hamlib remembers which that was and wasn't asked to look again.</summary>
[Collection("Radio sharing, on its own")]
public class KenwoodVfoTests
{
    private const int Ts570S = 2016;   // Hamlib's number
    private const ulong Usb = 1ul << 2, Lsb = 1ul << 3;

    /// <summary>A pretend TS-570S on a network port: two VFOs, and the commands RFpix's reading uses.</summary>
    private sealed class PretendKenwood : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        public readonly long[] Hz = { 7_171_000, 14_230_000 };
        private readonly char[] _mode = { '1', '2' };   // LSB, USB
        public volatile int Vfo;                        // 0: A, 1: B, as the A/B button switches them
        public volatile bool Keyed;
        public volatile bool NoStatus;                  // doesn't know IF
        private int _statusAsked;
        public int StatusAsked => Volatile.Read(ref _statusAsked);

        public PretendKenwood()
        {
            _listener.Start();
            Address = $"127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
            _ = Task.Run(async () =>
            {
                try { while (true) { var client = await _listener.AcceptTcpClientAsync(); _ = Task.Run(() => Serve(client)); } }
                catch (Exception) { /* the test is over */ }
            });
        }

        public string Address { get; }

        private void Serve(TcpClient client)
        {
            try
            {
                var stream = client.GetStream();
                var command = new StringBuilder();
                for (int c; (c = stream.ReadByte()) >= 0;)
                {
                    if (c != ';') { command.Append((char)c); continue; }
                    string answer = Answer(command.ToString());
                    command.Clear();
                    if (answer.Length > 0) stream.Write(Encoding.ASCII.GetBytes(answer));
                }
            }
            catch (Exception) { /* closed */ }
        }

        private string Answer(string command)
        {
            switch (command)
            {
                case "ID": return "ID018;";
                case "AI": return "AI0;";
                case "PS": return "PS1;";
                case "FA": return $"FA{Hz[0]:00000000000};";
                case "FB": return $"FB{Hz[1]:00000000000};";
                case "MD": return $"MD{_mode[Vfo]};";
                case "SL": return "SL00;";   // the filter's width
                case "FR": return $"FR{Vfo};";
                case "FT": return $"FT{Vfo};";
                case "TX": case "TX0": Keyed = true; return "";
                case "RX": case "RX0": Keyed = false; return "";
                case "IF":
                    Interlocked.Increment(ref _statusAsked);
// Frequency, step, RIT (offset, off, off), memory channel, transmitting, mode, VFO, scan, split, tone.
                    return NoStatus ? "?;" : $"IF{Hz[Vfo]:00000000000}     +0000" + "00" + "000" + $"{(Keyed ? 1 : 0)}{_mode[Vfo]}{Vfo}" + "00" + "000 ;";
                default: return command.StartsWith("AI") || command.StartsWith("PS") ? "" : "?;";
            }
        }

        public void Dispose() => _listener.Stop();
    }

    private static RadioConnection Connect(PretendKenwood radio) =>
        RadioConnection.Open(new RadioSettings { Choice = RadioChoices.OtherNetworkId, OtherModel = Ts570S, Port = radio.Address });

    [Fact]
    public void The_AB_button_changes_the_frequency_shown()
    {
        using var kenwood = new PretendKenwood();
        using var radio = Connect(kenwood);
        Assert.Equal(7_171_000, radio.ReadFrequency());
        Assert.Equal(Lsb, radio.ReadMode());

        kenwood.Vfo = 1;               // A/B pressed
        Assert.Equal(14_230_000, Shown(radio, 14_230_000));
        Assert.Equal(Usb, radio.ReadMode());

        kenwood.Hz[1] = 14_233_000;    // the tuning knob, on VFO B
        Assert.Equal(14_233_000, Shown(radio, 14_233_000));

        kenwood.Vfo = 0;               // and back
        Assert.Equal(7_171_000, Shown(radio, 7_171_000));
    }

    /// <summary>The frequency once it's the one expected, looked at again and again as RFpix does (Hamlib remembers each
    /// reading for about half a second); or what it still is after 5 seconds.</summary>
    private static double Shown(RadioConnection radio, double expected)
    {
        double hz = 0;
        for (int look = 0; look < 10 && hz != expected; look++)
        {
            Thread.Sleep(500);
            hz = radio.ReadFrequency();
        }
        return hz;
    }

    [Fact]
    public void It_isnt_asked_which_VFO_while_transmitting()
    {
        using var kenwood = new PretendKenwood();
        using var radio = Connect(kenwood);
        radio.ReadFrequency();
        radio.Key(TimeSpan.FromSeconds(20));
        Assert.True(kenwood.Keyed);
        Thread.Sleep(700);
        int asked = kenwood.StatusAsked;
        Assert.Equal(7_171_000, radio.ReadFrequency());
        Assert.Equal(asked, kenwood.StatusAsked);
        radio.Unkey();
        Thread.Sleep(300);
        Assert.False(kenwood.Keyed);
    }

    [Fact]
    public void A_radio_that_cant_say_which_VFO_still_shows_its_frequency()
    {
        using var kenwood = new PretendKenwood();
        using var radio = Connect(kenwood);
        radio.ReadFrequency();
        kenwood.NoStatus = true;
        Thread.Sleep(700);
        Assert.Equal(7_171_000, radio.ReadFrequency());
        int asked = kenwood.StatusAsked;
        Thread.Sleep(700);
        Assert.Equal(7_171_000, radio.ReadFrequency());
        Assert.Equal(asked, kenwood.StatusAsked);   // and isn't asked again
    }
}
