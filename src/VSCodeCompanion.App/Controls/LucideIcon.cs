using System.Globalization;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;

namespace VSCodeCompanion.App.Controls;

// Only the path/circle elements present in our pinned, bundled Lucide subset.
// No arbitrary SVG input or network loading.
public sealed class LucideIcon : Control
{
    private static readonly Dictionary<string, Geometry[]> Cache = new(StringComparer.Ordinal);
    public static readonly StyledProperty<string> KindProperty =
        AvaloniaProperty.Register<LucideIcon, string>(nameof(Kind), "folder");
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<LucideIcon, IBrush?>(nameof(Stroke), Brushes.Gray);

    static LucideIcon() => AffectsRender<LucideIcon>(KindProperty, StrokeProperty);
    public string Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (!Cache.TryGetValue(Kind, out var geometries))
        {
            using var stream = AssetLoader.Open(new Uri($"avares://VSCodeCompanion.App/Assets/lucide/{Kind}.svg"));
            var svg = XDocument.Load(stream);
            geometries = svg.Root!.Elements().Select(element => element.Name.LocalName switch
            {
                "path" => Geometry.Parse(element.Attribute("d")!.Value),
                "circle" => (Geometry)new EllipseGeometry(new Rect(
                    Number(element, "cx") - Number(element, "r"),
                    Number(element, "cy") - Number(element, "r"),
                    Number(element, "r") * 2, Number(element, "r") * 2)),
                _ => throw new InvalidDataException($"Unsupported bundled Lucide element: {element.Name}")
            }).ToArray();
            Cache.Add(Kind, geometries);
        }
        var pen = new Pen(Stroke, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
            foreach (var geometry in geometries) context.DrawGeometry(null, pen, geometry);
    }

    private static double Number(XElement element, string name) =>
        double.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
}

