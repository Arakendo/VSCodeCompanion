using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using VSCodeCompanion.App.Localization;

namespace VSCodeCompanion.App.Controls;

// Render the parsed tree, never HTML: no scripts, remote images or link navigation.
public static class MarkdownPreview
{
    public const int MaximumLength = 100_000;
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables().UseTaskLists().UseEmphasisExtras().DisableHtml().Build();

    public static Control Render(string markdown)
    {
        if (markdown.Length > MaximumLength) return Text(Loc.Get("Markdown.TooLarge"));
        if (string.IsNullOrWhiteSpace(markdown)) return Text(Loc.Get("Markdown.Empty"));
        return Blocks(Markdown.Parse(markdown, Pipeline));
    }

    private static StackPanel Blocks(ContainerBlock blocks)
    {
        var panel = new StackPanel { Spacing = 8 };
        foreach (var block in blocks) panel.Children.Add(Block(block));
        return panel;
    }

    private static Control Block(Block block)
    {
        switch (block)
        {
            case HeadingBlock heading:
                var title = InlineText(heading.Inline);
                title.FontSize = heading.Level switch { 1 => 26, 2 => 22, 3 => 18, _ => 15 };
                title.FontWeight = FontWeight.SemiBold;
                title.Margin = new Thickness(0, 5, 0, 2);
                return title;
            case ParagraphBlock paragraph: return InlineText(paragraph.Inline);
            case CodeBlock code:
                var source = Text(code.Lines.ToString());
                source.FontFamily = new FontFamily("Consolas");
                source.FlowDirection = FlowDirection.LeftToRight;
                return new Border { Child = source, Padding = new Thickness(10), CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromArgb(28, 128, 128, 128)) };
            case QuoteBlock quote:
                return new Border { Child = Blocks(quote), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = Brushes.Gray, Padding = new Thickness(10, 2) };
            case ListBlock list:
                var items = new StackPanel { Spacing = 4 };
                var number = int.TryParse(list.OrderedStart, out var start) ? start : 1;
                foreach (var item in list.OfType<ListItemBlock>())
                {
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
                    row.Children.Add(new TextBlock { Text = list.IsOrdered ? $"{number++}." : "•", Margin = new Thickness(0, 0, 8, 0) });
                    var content = Blocks(item); Grid.SetColumn(content, 1); row.Children.Add(content); items.Children.Add(row);
                }
                return items;
            case Table table:
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", Math.Max(1, table.ColumnDefinitions.Count)))) };
                var rowIndex = 0;
                foreach (var row in table.OfType<TableRow>())
                {
                    grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                    var column = 0;
                    foreach (var cell in row.OfType<TableCell>())
                    {
                        var contents = Blocks(cell);
                        var border = new Border { Child = contents, Padding = new Thickness(6), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Brushes.Gray };
                        Grid.SetRow(border, rowIndex); Grid.SetColumn(border, column++); grid.Children.Add(border);
                    }
                    rowIndex++;
                }
                return grid;
            case ThematicBreakBlock: return new Border { Height = 1, Background = Brushes.Gray, Margin = new Thickness(0, 5) };
            case ContainerBlock container: return Blocks(container);
            case LeafBlock leaf: return InlineText(leaf.Inline);
            default: return Text("");
        }
    }

    private static TextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, FlowDirection = Loc.Direction };
    private static TextBlock InlineText(ContainerInline? inline)
    {
        var text = Text("");
        if (inline is not null) AddInlines(inline, text.Inlines!);
        return text;
    }

    private static void AddInlines(ContainerInline container, InlineCollection target)
    {
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal: target.Add(new Run(literal.Content.ToString())); break;
                case CodeInline code: target.Add(new Run(code.Content) { FontFamily = new FontFamily("Consolas") }); break;
                case LineBreakInline: target.Add(new LineBreak()); break;
                case TaskList task: target.Add(new Run(task.Checked ? "☑ " : "☐ ")); break;
                case EmphasisInline emphasis:
                    var span = new Span();
                    if (emphasis.DelimiterChar == '~') span.TextDecorations = TextDecorations.Strikethrough;
                    else if (emphasis.DelimiterCount == 2) span.FontWeight = FontWeight.Bold;
                    else span.FontStyle = FontStyle.Italic;
                    AddInlines(emphasis, span.Inlines); target.Add(span); break;
                case LinkInline link:
                    var label = new Span { TextDecorations = TextDecorations.Underline };
                    AddInlines(link, label.Inlines); target.Add(label);
                    if (!string.IsNullOrEmpty(link.Url)) target.Add(new Run(" (" + link.Url + ")"));
                    break;
                case AutolinkInline link: target.Add(new Run(link.Url)); break;
                case ContainerInline nested: AddInlines(nested, target); break;
            }
        }
    }
}
