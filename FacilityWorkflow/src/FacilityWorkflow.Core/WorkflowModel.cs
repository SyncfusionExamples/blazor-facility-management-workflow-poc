namespace FacilityWorkflow.Core;

public enum StepType { ServiceRequest, Decision, Approval, WorkOrder, Inspection, Close }

public enum Priority { Normal, Urgent }

/// <summary>Text by two-letter language code, for example "en" and "it".</summary>
public sealed class LocalizedText : Dictionary<string, string>
{
    public LocalizedText() : base(StringComparer.OrdinalIgnoreCase) { }

    public LocalizedText(string en, string it) : this()
    {
        this["en"] = en;
        this["it"] = it;
    }

    /// <summary>Returns the text for a language, or any text there is if that language has none.</summary>
    public string For(string language) =>
        TryGetValue(language, out var text) && !string.IsNullOrWhiteSpace(text)
            ? text
            : Values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
}

/// <summary>One saved version of a workflow: what it means, and how it is drawn. Never holds run status.</summary>
public sealed class WorkflowDocument
{
    public const int CurrentSchema = 1;

    public int SchemaVersion { get; set; } = CurrentSchema;
    public string Id { get; set; } = "";
    public LocalizedText Name { get; set; } = new();
    public int Version { get; set; }
    /// <summary>True when the workflow had validation problems at the time it was saved.</summary>
    public bool IsDraft { get; set; }
    public WorkflowDefinition Definition { get; set; } = new();
    public WorkflowLayout Layout { get; set; } = new();
}

public sealed class WorkflowDefinition
{
    public List<Lane> Lanes { get; set; } = [];
    public List<Step> Steps { get; set; } = [];
    public List<Link> Links { get; set; } = [];

    public Step? FindStep(string? id) => id is null ? null : Steps.Find(s => s.Id == id);
}

/// <summary>A swimlane. The lane a step sits in decides the step's role.</summary>
public sealed class Lane
{
    public string Id { get; set; } = "";
    public LocalizedText Role { get; set; } = new();
}

public sealed class Step
{
    /// <summary>Business ID. Editable and unique. Links and run status refer to it.</summary>
    public string Id { get; set; } = "";
    public StepType Type { get; set; }
    public LocalizedText Name { get; set; } = new();
    public string? LaneId { get; set; }
    /// <summary>Hours from the creation of the request by which this step must be finished.</summary>
    public double? SlaHours { get; set; }
    public Priority Priority { get; set; }
    public string? AssetId { get; set; }
}

public sealed class Link
{
    public string Id { get; set; } = "";
    public string? From { get; set; }
    public string? To { get; set; }
    /// <summary>yes, no, pass and fail are translated on screen. Any other text is shown as typed.</summary>
    public string? Condition { get; set; }
}

public sealed class WorkflowLayout
{
    /// <summary>The string returned by Syncfusion's SaveDiagram().</summary>
    public string? Diagram { get; set; }
    /// <summary>Used to redraw the workflow when there is no diagram string or it does not load cleanly.</summary>
    public Dictionary<string, StepPosition> Steps { get; set; } = [];
    /// <summary>Which side of each step a link leaves from and arrives at.</summary>
    public Dictionary<string, LinkPorts> Links { get; set; } = [];
    public Dictionary<string, double> LaneHeights { get; set; } = [];
    public double LaneWidth { get; set; } = 900;
}

/// <summary>
/// Top-left corner relative to the lane, plus size. NodeId is the diagram's own key for the step;
/// it stays the same when a user edits the step ID. When it is null, the step ID is the key.
/// </summary>
public sealed record StepPosition(double X, double Y, double Width, double Height, string? NodeId = null);

/// <summary>The rectangle a step covers on the drawing.</summary>
public sealed record StepBounds(string Id, double Left, double Top, double Width, double Height)
{
    /// <summary>True if the two steps share any area. Steps that only touch do not overlap.</summary>
    public bool Overlaps(StepBounds other) =>
        Left < other.Left + other.Width && other.Left < Left + Width && Top < other.Top + other.Height && other.Top < Top + Height;

    /// <summary>Every pair of steps that overlap, with the lower ID first.</summary>
    public static HashSet<(string, string)> OverlappingPairs(IEnumerable<StepBounds> steps)
    {
        var sorted = steps.OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
        return sorted.SelectMany((a, i) => sorted.Skip(i + 1).Where(a.Overlaps).Select(b => (a.Id, b.Id))).ToHashSet();
    }
}

/// <summary>Each value is top, right, bottom or left. Null lets the diagram choose.</summary>
public sealed record LinkPorts(string? From, string? To);

public static class Conditions
{
    public const string Yes = "yes", No = "no", Pass = "pass", Fail = "fail";
    public static readonly string[] Known = [Yes, No, Pass, Fail];
}
