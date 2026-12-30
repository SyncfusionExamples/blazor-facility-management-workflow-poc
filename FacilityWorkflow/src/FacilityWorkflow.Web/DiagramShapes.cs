using FacilityWorkflow.Core;
using Syncfusion.Blazor.Diagram;
using SfLane = Syncfusion.Blazor.Diagram.Lane;

/// <summary>Builds Syncfusion nodes, connectors and lanes. All drawing choices live here.</summary>
public static class DiagramShapes
{
    public const double SwimlaneHeader = 36, LaneHeader = 40;
    private const string Ink = "#242424", Line = "#616161";

    public static (double Width, double Height) Size(StepType type) => type == StepType.Decision ? (130, 80) : (120, 52);

    public static Node Step(string nodeId, StepType type, string text, bool showPorts)
    {
        var (width, height) = Size(type);
        var (fill, stroke) = Colors(type);
        return new Node
        {
            ID = nodeId,
            Width = width,
            Height = height,
            Shape = new FlowShape
            {
                Type = NodeShapes.Flow,
                Shape = type switch
                {
                    StepType.ServiceRequest or StepType.Close => NodeFlowShapes.Terminator,
                    StepType.Decision => NodeFlowShapes.Decision,
                    StepType.WorkOrder => NodeFlowShapes.Document,
                    StepType.Inspection => NodeFlowShapes.PreDefinedProcess,
                    _ => NodeFlowShapes.Process
                }
            },
            Style = new ShapeStyle { Fill = fill, StrokeColor = stroke, StrokeWidth = 1 },
            Annotations = new DiagramObjectCollection<ShapeAnnotation>
            {
                new() { ID = "label", Content = text, Style = new TextStyle { Color = Ink, FontSize = 12, TextWrapping = TextWrap.WrapWithOverflow } }
            },
            Ports = new DiagramObjectCollection<PointPort>
            {
                Port("top", 0.5, 0, showPorts), Port("right", 1, 0.5, showPorts),
                Port("bottom", 0.5, 1, showPorts), Port("left", 0, 0.5, showPorts)
            }
        };
    }

    private static PointPort Port(string id, double x, double y, bool show) => new()
    {
        ID = id,
        Offset = new DiagramPoint { X = x, Y = y },
        Width = 8,
        Height = 8,
        Shape = PortShapes.Circle,
        Style = new ShapeStyle { Fill = "#ffffff", StrokeColor = Line, StrokeWidth = 1 },
        Visibility = show ? PortVisibility.Visible : PortVisibility.Hidden,
        Constraints = PortConstraints.Default | PortConstraints.Draw
    };

    /// <summary>Applied to every connector, including those a user draws from a port.</summary>
    public static void StyleConnector(Connector connector)
    {
        connector.Type = ConnectorSegmentType.Orthogonal;
        connector.CornerRadius = 5;
        connector.Style = new ShapeStyle { StrokeColor = Line, StrokeWidth = 1 };
        connector.TargetDecorator = new DecoratorSettings
        {
            Shape = DecoratorShape.Arrow,
            Style = new ShapeStyle { Fill = Line, StrokeColor = Line }
        };
    }

    public static PathAnnotation ConditionLabel(string text) => new()
    {
        Content = text,
        Style = new TextStyle { Color = Ink, Fill = "#ffffff", FontSize = 11 }
    };

    public static SfLane Lane(string id, string role, double height) => new()
    {
        ID = id,
        Height = height,
        Orientation = Orientation.Horizontal,
        Header = new SwimlaneHeader
        {
            Width = LaneHeader,
            Annotation = new ShapeAnnotation { Content = role, Style = new TextStyle { Color = Ink, FontSize = 12 } },
            Style = new TextStyle { Fill = "#ebf3fc", StrokeColor = "#b4d6fa" }
        }
    };

    /// <summary>A swimlane without phases gets a default one with a "Phase Title" row. This one takes no space.</summary>
    public static Phase HiddenPhase(double width) => new()
    {
        Width = width,
        Header = new SwimlaneHeader { Height = 0, Annotation = new ShapeAnnotation { Content = "" } }
    };

    public static (string Fill, string Stroke, string Icon) Look(StepStatus status) => status switch
    {
        StepStatus.Active => ("#cfe4fa", "#0f6cbd", "◷"),
        StepStatus.Completed => ("#d5f0d5", "#107c10", "✓"),
        StepStatus.Overdue => ("#fbd5d8", "#b10e1c", "!"),
        _ => ("#ffffff", "#8a8a8a", "")
    };

    private static (string Fill, string Stroke) Colors(StepType type) => type switch
    {
        StepType.Decision => ("#fff4ce", "#8a6100"),
        StepType.WorkOrder => ("#e6f4ff", "#0f6cbd"),
        StepType.Inspection => ("#f0ebfa", "#5c2e91"),
        StepType.ServiceRequest or StepType.Close => ("#ebebeb", "#616161"),
        _ => ("#ffffff", "#616161")
    };
}
