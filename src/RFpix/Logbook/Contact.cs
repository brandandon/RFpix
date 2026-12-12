// Contact.cs - the contact in progress (designed with Dan, Dec 12, 2026): one set of values for the QSL card and the
// log. It's typed in either the Send tab (its QSL details: call, name, reports, grid, comment, frequency) or the Log QSO
// window, kept in step: a change in one shows in the other and on the card. After Log, it's cleared for the next
// station (a net or round table); the frequency and mode stay.
//
// Times: the card shows the time it goes out. The log gets a start, the first picture to or from the call (a picture
// sent with it in the To box, or one received from it), and an end, when the card goes out (or now, logging without a
// card). Both can be changed in Log QSO.

using RFpix.Settings;

namespace RFpix.Logbook;

public static class Contact
{
    /// <summary>A value changed (by the Send tab, Log QSO, a picture arriving or Clear): the argument is who changed it,
    /// so it doesn't answer its own change.</summary>
    public static event Action<object?>? Changed;

    private static AppSettings S => Testing ?? AppSettings.Current;

    /// <summary>For tests: settings of their own, never saved to the settings file.</summary>
    internal static AppSettings? Testing { get; set; }

    private static void Save(AppSettings s) { if (Testing is null) s.Save(); }

    public static string Call => S.TemplateTo;
    public static string Name => S.TemplateToName;
    public static string RstSent => S.TemplateRst;
    public static string RstReceived => S.ContactRstReceived;
    public static string Grid => S.ContactGrid;
    public static string Comment => S.ContactComment;
    public static DateTime? StartUtc => S.ContactStartUtc;

    /// <summary>Sets the values that are given (null: left as they are), saves them, and tells the others. A new call starts
    /// the contact again: its start is the last picture received from that call, if it came in the last hour, or not yet.</summary>
    public static void Set(object? by, string? call = null, string? name = null, string? rstSent = null, string? rstReceived = null,
                           string? grid = null, string? comment = null, LastPicture? last = null)
    {
        var s = S;
        bool changed = false;
        if (call is not null)
        {
            call = call.Trim().ToUpperInvariant();
            if (call != s.TemplateTo)
            {
                s.TemplateTo = call;
                s.ContactStartUtc = last is not null && last.Call.Trim().ToUpperInvariant() == call && call.Length > 0 &&
                                    DateTime.UtcNow - last.ReceivedUtc < TimeSpan.FromHours(1) ? last.ReceivedUtc : null;
                changed = true;
            }
        }
        changed |= Put(name, v => s.TemplateToName = v, s.TemplateToName);
        changed |= Put(rstSent, v => s.TemplateRst = v, s.TemplateRst);
        changed |= Put(rstReceived, v => s.ContactRstReceived = v, s.ContactRstReceived);
        changed |= Put(grid, v => s.ContactGrid = v, s.ContactGrid);
        changed |= Put(comment, v => s.ContactComment = v, s.ContactComment);
        if (!changed) return;
        Save(s);
        Changed?.Invoke(by);
    }

    private static bool Put(string? value, Action<string> set, string now)
    {
        if (value is null) return false;
        value = value.Trim();
        if (value == now) return false;
        set(value);
        return true;
    }

    /// <summary>A picture went out to the contact's call, or came in from it: the contact's start, if it hasn't one yet.</summary>
    public static void Picture(string? call, DateTime utc)
    {
        call = (call ?? "").Trim().ToUpperInvariant();
        if (call.Length == 0 || call != S.TemplateTo || S.ContactStartUtc is not null) return;
        S.ContactStartUtc = utc;
        Save(S);
        Changed?.Invoke(null);
    }

    /// <summary>A picture arrived from <paramref name="last"/>'s call: with no contact yet, it becomes the contact.</summary>
    public static void Heard(LastPicture last)
    {
        if (S.TemplateTo.Length == 0 && last.Call.Trim().Length > 0) Set(null, call: last.Call, last: last);
        else Picture(last.Call, last.ReceivedUtc);
    }

    /// <summary>After Log: ready for the next station (call, name, reports, grid, comment and start cleared).</summary>
    public static void Clear(object? by)
    {
        var s = S;
        s.TemplateTo = s.TemplateToName = s.TemplateRst = s.ContactRstReceived = s.ContactGrid = s.ContactComment = "";
        s.ContactStartUtc = null;
        Save(s);
        Changed?.Invoke(by);
    }

    /// <summary>The Log QSO window's boxes to start with: the contact, the frequency (MHz, if known), the mode as logged
    /// (SSTV) and, if the comment is empty, how their last picture came (its mode). <paramref name="endUtc"/>: when the card
    /// went out (or now).</summary>
    public static Qso Draft(LastPicture? last, DateTime endUtc, double? frequencyHz, string? myCall, string? myGrid)
    {
        var s = S;
        string call = s.TemplateTo.Length > 0 ? s.TemplateTo : (last?.Call ?? "").Trim().ToUpperInvariant();
        bool theirs = last is not null && last.Call.Trim().ToUpperInvariant() == call && call.Length > 0;
        string comment = s.ContactComment.Length > 0 ? s.ContactComment : theirs ? (last!.Digital ? "HamDRM" : last.Detail) : "";
        var start = s.ContactStartUtc ?? (theirs ? last!.ReceivedUtc : endUtc);
        if (start > endUtc) start = endUtc;
        return new Qso(call, s.TemplateToName, start, frequencyHz is double hz && hz > 0 ? hz / 1e6 : null, "SSTV",
                       s.TemplateRst, s.ContactRstReceived, s.ContactGrid, comment,
                       (myCall ?? "").Trim().ToUpperInvariant(), (myGrid ?? "").Trim(), endUtc);
    }
}
