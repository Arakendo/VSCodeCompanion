using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using VSCodeCompanion.App.Controls;
using Xunit;

namespace VSCodeCompanion.Tests;

public class MarkdownScratchpadTests
{
    [AvaloniaFact]
    public void MarkdigRendersStructuredMarkdownWithoutExecutingHtmlOrLoadingImages()
    {
        const string markdown = "# Heading\n\n**bold** and *italic* and ~~old~~\n\n- [x] Done\n- [ ] Later\n\n> Quote\n\n```cs\nvar x = 1;\n```\n\n| Name | State |\n| --- | --- |\n| Sample | Ready |\n\n<script>alert(1)</script>\n\n![diagram](https://example.invalid/tracking.png)\n\n[link](javascript:alert(1))";
        var window = new Window { Content = MarkdownPreview.Render(markdown) };
        window.Show(); window.UpdateLayout();
        try
        {
            var text = window.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Assert.Contains(text, t => t.FontSize == 26);
            Assert.Contains(text, t => t.Text?.Contains("var x = 1;") == true && t.FlowDirection == FlowDirection.LeftToRight);
            var spans = text.SelectMany(t => t.Inlines?.OfType<Span>() ?? []).ToArray();
            Assert.Contains(spans, s => s.FontWeight == FontWeight.Bold);
            Assert.Contains(spans, s => s.FontStyle == FontStyle.Italic);
            Assert.Contains(window.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 2 && g.RowDefinitions.Count == 2);
            Assert.Empty(window.GetVisualDescendants().OfType<Image>());
            Assert.Empty(window.GetVisualDescendants().OfType<Button>());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void EditPreviewRoundTripDoesNotRewriteMarkdownAndEditorStillUpdatesSource()
    {
        const string markdown = "# العربية\r\n\r\n- [ ] Keep **exact** source\r\n";
        var scratchpad = new MarkdownScratchpad { Text = markdown };
        var window = new Window { Content = scratchpad };
        window.Show(); window.UpdateLayout();
        try
        {
            var changes = 0;
            scratchpad.PropertyChanged += (_, args) => { if (args.Property == MarkdownScratchpad.TextProperty) changes++; };
            scratchpad.SetPreview(true);
            Assert.True(scratchpad.FindControl<ScrollViewer>("PreviewScroller")!.IsVisible);
            scratchpad.SetPreview(false);
            Assert.Equal(markdown, scratchpad.Text);
            Assert.Equal(0, changes);
            scratchpad.FindControl<TextBox>("SourceEditor")!.Text = "## Updated";
            Assert.Equal("## Updated", scratchpad.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void OversizedPreviewLeavesFullSourceAvailable()
    {
        var source = new string('x', MarkdownPreview.MaximumLength + 1);
        var scratchpad = new MarkdownScratchpad { Text = source };
        scratchpad.SetPreview(true);
        Assert.Equal(source, scratchpad.Text);
        Assert.IsType<TextBlock>(scratchpad.FindControl<ScrollViewer>("PreviewScroller")!.Content);
        scratchpad.SetPreview(false);
        Assert.Equal(source, scratchpad.FindControl<TextBox>("SourceEditor")!.Text);
    }
}
