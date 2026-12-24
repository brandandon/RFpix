// RadioSettings.cs - how RFpix reaches the radio, saved with the other settings.
//
// RadioChoices lists the radios on the Radio page, each with the settings that
// suit it to start with (so picking "Icom IC-9700" fills in what worked in QSSTV).

namespace RFpix.Radio;

/// <summary>How the transmitter is keyed.</summary>
public enum PttMethod
{
    /// <summary>A command over the control cable (CAT / CI-V).</summary>
    Cat,
    /// <summary>The control port's RTS line.</summary>
    Rts,
    /// <summary>The control port's DTR line.</summary>
    Dtr,
    /// <summary>The radio keys itself when it hears RFpix's audio; RFpix sends no key command.</summary>
    Vox,
}

public sealed class RadioSettings
{
    /// <summary>Which entry of <see cref="RadioChoices.All"/> (by its Id). "none" = no radio control.</summary>
    public string Choice { get; set; } = "none";

    /// <summary>Hamlib's number for the radio model (only used for "Other radio").</summary>
    public int OtherModel { get; set; }

    /// <summary>The control port, e.g. "COM4", or for a network program "localhost:4532".</summary>
    public string? Port { get; set; }

    public int BaudRate { get; set; } = 38400;

    /// <summary>Icom only: the radio's CI-V address in hex, e.g. "A2" (the IC-9700's default).</summary>
    public string? CivAddress { get; set; }

    public PttMethod Ptt { get; set; } = PttMethod.Cat;

    /// <summary>"Other radio" on a COM port: the serial handshake. "Default" (the radio's own, from Hamlib; if the radio
    /// doesn't answer, RFpix tries again with none), "None" or "Hardware" (RTS/CTS). Virtual ports such as SmartSDR CAT's
    /// (FlexRadio) need None. Since 0.8.3.</summary>
    public string Handshake { get; set; } = "Default";

    /// <summary>"Other radio" on a COM port: data bits, "Default" (the radio's own, from Hamlib), "7" or "8". As WSJT-X
    /// offers beside its handshake, for a nearby Hamlib model or a serial box whose framing differs. Since 0.9.0.</summary>
    public string DataBits { get; set; } = "Default";

    /// <summary>"Other radio" on a COM port: stop bits, "Default" (the radio's own, from Hamlib), "1" or "2". Since 0.9.0.</summary>
    public string StopBits { get; set; } = "Default";

    /// <summary>Switch the radio into data mode while transmitting (USB → USB-D) and back afterwards.</summary>
    public bool DataModeForTransmit { get; set; }

    /// <summary>On FM (read from the connected radio), add FM's treble boost (pre-emphasis) to RFpix's
    /// HamDRM sound before sending: radios in data mode send flat, and receivers in plain FM cut the
    /// treble. On to start with.</summary>
    public bool FmPreEmphasis { get; set; } = true;

    /// <summary>How the transmitter is really keyed: with no radio control it can only be VOX,
    /// whatever <see cref="Ptt"/> says (it may hold an older choice).</summary>
    public PttMethod Keying() => RadioChoices.Find(Choice).Connection == "none" ? PttMethod.Vox : Ptt;
}

/// <summary>A radio on the Radio page's list.</summary>
/// <param name="HamlibModel">Hamlib's model number (0 = no radio control, -1 = typed in by the user).</param>
/// <param name="Connection">"serial" (a COM port), "network" (another program), or "none".</param>
public sealed record RadioChoice(string Id, string Name, int HamlibModel, string Connection,
                                 int BaudRate, string? CivAddress, PttMethod Ptt, bool DataMode, string Hint)
{
    public override string ToString() => Name;   // what the drop-down shows
}

public static class RadioChoices
{
    public static readonly IReadOnlyList<RadioChoice> All = new RadioChoice[]
    {
        new("ft991a", "Yaesu FT-991A", 1035, "serial", 38400, null, PttMethod.Cat, true,
            "Use the \"Enhanced COM Port\". The baud rate must match the radio's menu 031 CAT RATE. " +
            "For RFpix's sound to go out when keyed by CAT, set the menus for the mode you use to REAR and USB " +
            "(data modes: 070 and 072; FM: 074 and 077; SSB: 106 and 109)."),
        new("ic9700", "Icom IC-9700", 3081, "serial", 19200, "A2", PttMethod.Rts, true,
            "Use the first of the radio's two COM ports. CI-V address A2 is the radio's default; " +
            "PTT by RTS is what worked in QSSTV (CAT works too)."),
        new("other", "Other radio (Hamlib model number)", -1, "serial", 9600, null, PttMethod.Cat, false,
            "Hamlib knows hundreds of radios: type part of yours below (such as \"7300\") and pick it from the list."),
        new(OtherNetworkId, "Other radio over the network (Hamlib model number and address)", -1, "network", 0, null, PttMethod.Cat, false,
            "For a radio Hamlib reaches over the network. A FlexRadio: pick FlexRadio 6xxx and type localhost:5002 " +
            "(add a TCP port in SmartSDR CAT; 5002 is its usual number), or pick SmartSDR Slice A and type the radio's IP address."),
        new(PttPortId, "PTT port only: RTS or DTR, no radio control (as MMSSTV)", 1, "serial", 9600, null, PttMethod.Rts, false,
            "RFpix only switches the port's RTS or DTR line to key the radio, as MMSSTV's PTT port does; it sends no radio commands. " +
            "A FlexRadio: add a PTT port in SmartSDR CAT (its pin set to RTS or DTR) and pick it here. Also for a simple PTT interface cable."),
        new("rigctld", "Shared through rigctld (another program owns the radio)", 2, "network", 0, null, PttMethod.Cat, false,
            "When another program already has the radio's port, run Hamlib's rigctld; RFpix connects to it: localhost:4532 on this computer, usually. " +
            "For a remote-control program on another computer, type that computer's address and the port it gives, e.g. 192.168.1.50:4533."),
        new("flrig", "Shared through flrig", 4, "network", 0, null, PttMethod.Cat, false,
            "When flrig controls the radio, RFpix goes through it (usually localhost:12345)."),
        new(HrdId, "Shared through Ham Radio Deluxe", 0, "network", 0, null, PttMethod.Cat, false,
            "When Ham Radio Deluxe's Rig Control has the radio, RFpix goes through it (usually localhost:7809). " +
            "Start HRD and connect it to the radio first. PTT is HRD's TX button (or VOX)."),
        new("none", "No radio control (VOX only)", 0, "none", 0, null, PttMethod.Vox, false,
            "RFpix sends no commands: the radio's VOX keys it when RFpix's audio starts."),
    };

    public static RadioChoice Find(string? id) => All.FirstOrDefault(c => c.Id == id) ?? All[^1];

    /// <summary>Ham Radio Deluxe (not through Hamlib: HamRadioDeluxe.cs).</summary>
    public const string HrdId = "hrd";

    /// <summary>"Other radio" reached over the network: a Hamlib model and an address (since 0.8.3).</summary>
    public const string OtherNetworkId = "othernet";

    /// <summary>Keying only, by a COM port's RTS or DTR line, as MMSSTV's PTT port (since 0.8.3): Hamlib's pretend radio
    /// with only a PTT port.</summary>
    public const string PttPortId = "pttport";

    /// <summary>Choices where the model comes from Hamlib's list.</summary>
    public static bool UsesHamlibModel(string? id) => id is "other" or OtherNetworkId;

    /// <summary>The choices RFpix can switch data mode for while transmitting: the IC-9700 (by CI-V),
    /// the FT-991A (by Hamlib's data modes: FM → DATA-FM, USB → DATA-USB, LSB → DATA-LSB), and
    /// radios shared through HRD (by HRD's data-mode button).</summary>
    public static bool CanSwitchDataMode(string? id) => id is "ic9700" or "ft991a" or HrdId;

    /// <summary>Common baud rates for the drop-down.</summary>
    public static readonly int[] BaudRates = { 4800, 9600, 19200, 38400, 57600, 115200 };
}
