// TemplateArrangement.cs - your templates in your own order (RFpix 0.9.0; designed with Dan, Dec 8, 2026).
//
//   - The Template window shows them in your order (drag a tile, or its arrows), RFpix's built-in ones
//     included. Templates you haven't placed follow in RFpix's order (built-in ones, then yours A to Z), so a
//     new template turns up at the end.
//   - The first five that aren't hidden are your favourites: buttons on the Send tab, each with a short label
//     (up to 8 characters; your own templates keep it in their file, RFpix's in the settings).
//   - Text items marked "Change on the Send tab" get a box there; what's typed is remembered by template and
//     item number, and the template itself is never changed from the Send tab.
//   - The order, hidden templates, built-in labels and typed texts are kept in AppSettings.

using RFpix.Settings;

namespace RFpix.Templates;

public static class TemplateArrangement
{
    /// <summary>How many favourites the Send tab shows.</summary>
    public const int Favourites = 5;

    /// <summary>The longest short label (Dan, Dec 8, 2026: try 8 and see how it looks).</summary>
    public const int LabelLength = 8;

    /// <summary>The templates in your order (hidden ones included).</summary>
    public static List<OverlayTemplate> Ordered(AppSettings settings, string? folder = null) =>
        Arrange(TemplateStore.All(folder), settings.TemplateOrder);

    /// <summary>Puts the templates in the order named; any not named keep their place after those that are.</summary>
    public static List<OverlayTemplate> Arrange(List<OverlayTemplate> all, IReadOnlyList<string> order)
    {
        var placed = order.Select(n => all.FirstOrDefault(t => t.Name == n)).Where(t => t is not null).Select(t => t!).Distinct().ToList();
        return placed.Concat(all.Where(t => !placed.Contains(t))).ToList();
    }

    /// <summary>Your favourites: the first five that aren't hidden.</summary>
    public static List<OverlayTemplate> FavouritesOf(IEnumerable<OverlayTemplate> ordered, AppSettings settings) =>
        ordered.Where(t => !IsHidden(settings, t.Name)).Take(Favourites).ToList();

    public static bool IsHidden(AppSettings settings, string name) => settings.HiddenTemplates.Contains(name);

    public static void SetHidden(AppSettings settings, string name, bool hidden)
    {
        settings.HiddenTemplates.Remove(name);
        if (hidden) settings.HiddenTemplates.Add(name);
    }

    /// <summary>Moves a template to a new place in the order shown (0 = first); the whole order is kept.</summary>
    public static void Move(AppSettings settings, IReadOnlyList<OverlayTemplate> ordered, string name, int to)
    {
        var names = ordered.Select(t => t.Name).ToList();
        int from = names.IndexOf(name);
        if (from < 0) return;
        names.RemoveAt(from);
        names.Insert(Math.Clamp(to, 0, names.Count), name);
        settings.TemplateOrder = names;
    }

    /// <summary>The label on its favourite button: yours, else RFpix's, else the start of its name.</summary>
    public static string Label(AppSettings settings, OverlayTemplate t)
    {
        string? label = t.BuiltIn && settings.TemplateLabels.TryGetValue(t.Name, out var mine) ? mine : t.ShortLabel;
        label = string.IsNullOrWhiteSpace(label) ? t.Name : label.Trim();
        return label.Length <= LabelLength ? label : label[..LabelLength];
    }

    /// <summary>Sets its short label: in the settings for one of RFpix's, in the template's file for yours.</summary>
    public static void SetLabel(AppSettings settings, OverlayTemplate t, string label)
    {
        label = label.Trim();
        if (label.Length > LabelLength) label = label[..LabelLength];
        if (t.BuiltIn)
        {
            if (label.Length == 0) settings.TemplateLabels.Remove(t.Name);
            else settings.TemplateLabels[t.Name] = label;
            return;
        }
        t.ShortLabel = label.Length == 0 ? null : label;
        TemplateStore.Save(t, t.Path is null ? null : System.IO.Path.GetDirectoryName(t.Path));
    }

    /// <summary>A template was renamed: its place, hiding and typed texts follow it.</summary>
    public static void Renamed(AppSettings settings, string from, string to)
    {
        if (from == to) return;
        if (settings.TemplateName == from) settings.TemplateName = to;
        settings.TemplateOrder = settings.TemplateOrder.Select(n => n == from ? to : n).ToList();
        if (settings.HiddenTemplates.Remove(from)) settings.HiddenTemplates.Add(to);
        foreach (var key in settings.TemplateTexts.Keys.Where(k => k.StartsWith(from + "\u001f", StringComparison.Ordinal)).ToList())
        {
            settings.TemplateTexts[to + key[from.Length..]] = settings.TemplateTexts[key];
            settings.TemplateTexts.Remove(key);
        }
    }

    // ---- text changed on the Send tab ----

    private static string Key(OverlayTemplate t, int item) => $"{t.Name}\u001f{item}";

    /// <summary>The text items shown as boxes on the Send tab: (item number, the item).</summary>
    public static List<(int Index, OverlayItem Item)> SendTabItems(OverlayTemplate t) =>
        t.Items.Select((item, i) => (i, item)).Where(x => x.item.Kind == OverlayKind.Text && x.item.OnSendTab).ToList();

    /// <summary>What's in an item's box on the Send tab: what was typed last, or the template's own text.</summary>
    public static string Text(AppSettings settings, OverlayTemplate t, int item) =>
        settings.TemplateTexts.TryGetValue(Key(t, item), out var typed) ? typed : t.Items[item].Text;

    /// <summary>Remembers what's typed in an item's box (the template's own text: nothing to remember).</summary>
    public static void SetText(AppSettings settings, OverlayTemplate t, int item, string text)
    {
        if (text == t.Items[item].Text) settings.TemplateTexts.Remove(Key(t, item));
        else settings.TemplateTexts[Key(t, item)] = text;
    }

    /// <summary>The template as it goes out: a copy with the Send tab's texts in place of its own.</summary>
    public static OverlayTemplate WithTexts(AppSettings settings, OverlayTemplate t)
    {
        if (!t.Items.Any(i => i.OnSendTab)) return t;
        var copy = t.Copy();
        foreach (var (i, _) in SendTabItems(t)) copy.Items[i].Text = Text(settings, t, i);
        return copy;
    }
}
