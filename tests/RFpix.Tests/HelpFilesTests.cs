using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using RFpix.Settings;
using RFpix.Views;
using Xunit;

namespace RFpix.Tests;

// (It changes the pictures folder, which other tests read.)
[CollectionDefinition("Pictures folder changed, on its own", DisableParallelization = true)]
public class PicturesFolderChangedCollection { }

/// <summary>Help > Logs and updates > Your files, after the Gallery page's Change folder… (Dec 29, 2026: the old folder
/// stayed listed until RFpix was restarted).</summary>
[Collection("Pictures folder changed, on its own")]
public class HelpFilesTests
{
    [AvaloniaFact]
    public void Your_files_follows_a_new_pictures_folder()
    {
        var settings = AppSettings.Current;
        string? was = settings.PicturesFolder;
        var page = new HelpPage();
        var window = new Window { Content = page };
        window.Show();
        try
        {
            var grid = page.FindControl<Grid>("FilesGrid")!;
            IEnumerable<string?> Listed() => grid.Children.OfType<TextBlock>().Select(t => t.Text);
            int rows = grid.RowDefinitions.Count, children = grid.Children.Count;
            string moved = Path.Combine(Path.GetTempPath(), "rfpix-moved-pictures");

            page.IsVisible = false;              // another page is picked
            settings.PicturesFolder = moved;     // Gallery > Change folder…
            page.IsVisible = true;

            Assert.Contains(moved, Listed());
            Assert.Equal(rows, grid.RowDefinitions.Count);     // listed afresh, not twice
            Assert.Equal(children, grid.Children.Count);
        }
        finally
        {
            settings.PicturesFolder = was;
            window.Close();
        }
    }
}
