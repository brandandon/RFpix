// HelpTextSize.cs - the sizes the Help page can show the manual at (Dan, Dec 24, 2026: the type was too small for
// people with poor eyesight, and couldn't be changed).

namespace RFpix.Help;

public static class HelpTextSize
{
    /// <summary>The sizes A− and A+ step through, in percent. 100 is the usual size.</summary>
    public static readonly IReadOnlyList<int> Steps = [80, 90, 100, 115, 130, 150, 175, 200, 250, 300];

    /// <summary>A saved size, kept within what the page offers.</summary>
    public static int Valid(int percent) => Math.Clamp(percent, Steps[0], Steps[^1]);

    /// <summary>The next size up, or down; the same one at the end.</summary>
    public static int Next(int percent, bool larger) =>
        larger ? Steps.FirstOrDefault(s => s > percent, Steps[^1]) : Steps.LastOrDefault(s => s < percent, Steps[0]);
}
