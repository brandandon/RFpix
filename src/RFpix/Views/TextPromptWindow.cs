// TextPromptWindow.cs - a small window asking for one line of text (a favourite template's label, 0.9.0).
// Ask returns what was typed, or null if cancelled.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace RFpix.Views;

public sealed class TextPromptWindow : Window
{
    private readonly TextBox _box;

    private TextPromptWindow(string title, string question, string text, int maxLength)
    {
        Title = title;
        Width = 380;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _box = new TextBox { Text = text, MaxLength = maxLength };
        var ok = new Button { Content = "OK", MinWidth = 80, IsDefault = true };
        ok.Click += (_, _) => Close(_box.Text ?? "");
        var cancel = new Button { Content = "Cancel", MinWidth = 80, IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        Content = new StackPanel
        {
            Margin = new Thickness(18), Spacing = 10,
            Children =
            {
                new TextBlock { Text = question, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                _box,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
            },
        };
        Opened += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    public static Task<string?> Ask(Window owner, string title, string question, string text, int maxLength) =>
        new TextPromptWindow(title, question, text, maxLength).ShowDialog<string?>(owner);
}
