using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using VSCodeCompanion.Core;
namespace VSCodeCompanion.App.Controls;

public sealed class GitGraphCell : Control
{
    public static readonly StyledProperty<GraphRow?> RowProperty = AvaloniaProperty.Register<GitGraphCell, GraphRow?>(nameof(Row));
    public GraphRow? Row { get => GetValue(RowProperty); set => SetValue(RowProperty, value); }
    static GitGraphCell() { AffectsRender<GitGraphCell>(RowProperty); AffectsMeasure<GitGraphCell>(RowProperty); }
    private static readonly IBrush[] Colors = [Brush.Parse("#8495E8"), Brush.Parse("#31A988"), Brush.Parse("#D79538"), Brush.Parse("#C575CE"), Brush.Parse("#41A4CA")];
    protected override Size MeasureOverride(Size availableSize) => new(Math.Max(1, Row?.Width ?? 1) * 20 + 24, 56);
    public override void Render(DrawingContext context)
    {
        if (Row is not { } row) return;
        double X(int lane) => 12 + lane * 20;
        foreach (var line in row.Segments)
            context.DrawLine(new Pen(Colors[Math.Abs(line.ColorLane) % Colors.Length], 2),
                new Point(X(line.FromLane), line.Upper ? 0 : Bounds.Height / 2), new Point(X(line.ToLane), line.Upper ? Bounds.Height / 2 : Bounds.Height));
        context.DrawEllipse(Colors[row.Lane % Colors.Length], new Pen(Brushes.White, 1), new Point(X(row.Lane), Bounds.Height / 2), 4, 4);
    }
}
