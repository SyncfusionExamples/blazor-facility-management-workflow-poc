using System.Collections.ObjectModel;
using System.Text.Json;
using FacilityWorkflow.Core;
using Microsoft.AspNetCore.Components;
using Syncfusion.Blazor.Diagram;
using Lane = FacilityWorkflow.Core.Lane;
using SfLane = Syncfusion.Blazor.Diagram.Lane;

namespace FacilityWorkflow.Web.Components;

public partial class WorkflowCanvas
{
    private const string HistoryKey = "workflowData";

    private SfDiagramComponent? _diagram;
    private DiagramObjectCollection<Swimlane> _swimlanes = [];
    private DiagramObjectCollection<Node> _nodes = [];
    private DiagramObjectCollection<Connector> _connectors = [];

    /// <summary>Changing this value makes Blazor create a fresh diagram, so nothing leaks from the previous workflow.</summary>
    private object _drawing = new();
    private WorkflowDocument? _document;
    private bool _loadSavedDrawing;
    private bool _busy = true;

    // Workflow data by diagram ID.
    private readonly Dictionary<string, Step> _steps = [];
    private readonly Dictionary<string, string?> _conditions = [];
    private readonly Dictionary<string, LocalizedText> _roles = [];

    private string? _selectedStep, _selectedLink;
    private HashSet<(string, string)> _overlaps = [];
    private bool _undoingOverlap;

    [Parameter] public bool ReadOnly { get; set; }
    /// <summary>Raised when the drawing, the data or the selection changes. The argument is true for an edit.</summary>
    [Parameter] public EventCallback<bool> Changed { get; set; }
    /// <summary>Raised when a workflow is on screen. The argument is true if the saved drawing had to be redrawn.</summary>
    [Parameter] public EventCallback<bool> Loaded { get; set; }

    /// <summary>Raised when an action was undone because it put one step on top of another.</summary>
    [Parameter] public EventCallback OverlapPrevented { get; set; }

    public SfDiagramComponent? Diagram => _diagram;
    public Step? SelectedStep => _selectedStep is null ? null : _steps.GetValueOrDefault(_selectedStep);
    public bool HasSelectedLink => _selectedLink is not null;
    public string? SelectedCondition => _selectedLink is null ? null : ReadCondition(FindConnector(_selectedLink));
    public LocalizedText? SelectedRole => _selectedStep is not null && LaneOf(_selectedStep) is { } lane ? RoleOf(lane) : null;

    // ---------- Opening ----------

    public void Open(WorkflowDocument document)
    {
        _document = document;
        _loadSavedDrawing = !string.IsNullOrEmpty(document.Layout.Diagram);
        Draw();
    }

    private void Draw()
    {
        _busy = true;
        _selectedStep = _selectedLink = null;
        ReadData();
        _swimlanes = [];
        _nodes = [];
        _connectors = [];
        if (!_loadSavedDrawing) BuildFromDefinition();
        _drawing = new();
        StateHasChanged();
    }

    private void ReadData()
    {
        var (definition, layout) = (_document!.Definition, _document.Layout);
        _steps.Clear();
        _conditions.Clear();
        _roles.Clear();
        foreach (var step in definition.Steps) _steps[NodeId(layout, step.Id)] = step;
        foreach (var link in definition.Links) _conditions[link.Id] = link.Condition;
        foreach (var lane in definition.Lanes) _roles[lane.Id] = lane.Role;
    }

    private static string NodeId(WorkflowLayout layout, string stepId) => layout.Steps.GetValueOrDefault(stepId)?.NodeId ?? stepId;

    private async Task OnCreatedAsync()
    {
        if (_document is null || _diagram is null) return;

        if (_loadSavedDrawing)
        {
            _loadSavedDrawing = false;
            if (!await TryLoadSavedDrawingAsync())
            {
                Draw(); // A new diagram is created from the definition and this method runs again.
                _redrawn = true;
                return;
            }
        }

        ShowTexts();
        _diagram.FitToPage(new FitOptions { Mode = FitMode.Both, Region = DiagramRegion.Content });
        _diagram.ClearHistory();
        _overlaps = Overlaps();
        _busy = false;
        await Loaded.InvokeAsync(_redrawn);
        _redrawn = false;
    }
    private bool _redrawn;

    /// <summary>
    /// Syncfusion's documentation does not state that swimlanes survive SaveDiagram and LoadDiagramAsync,
    /// so the result is compared with the workflow data before it is trusted.
    /// </summary>
    private async Task<bool> TryLoadSavedDrawingAsync()
    {
        try
        {
            await _diagram!.LoadDiagramAsync(_document!.Layout.Diagram!);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return false;
        }
        var (definition, layout) = (_document.Definition, _document.Layout);
        return Lanes().Select(l => CleanId(l.ID)).ToHashSet().SetEquals(definition.Lanes.Select(l => l.Id))
            && AllNodes().Select(n => n.ID).ToHashSet().SetEquals(definition.Steps.Select(s => NodeId(layout, s.Id)))
            && _connectors.Select(c => CleanId(c.ID)).ToHashSet().SetEquals(definition.Links.Select(l => l.Id))
            && definition.Steps.All(s => (LaneOf(NodeId(layout, s.Id)) is { } lane ? CleanId(lane.ID) : null) == s.LaneId);
    }

    private void BuildFromDefinition()
    {
        var (definition, layout) = (_document!.Definition, _document.Layout);
        var language = Languages.Current;

        Node Create(Step step)
        {
            var node = DiagramShapes.Step(NodeId(layout, step.Id), step.Type, step.Name.For(language), !ReadOnly);
            if (layout.Steps.TryGetValue(step.Id, out var p)) (node.Width, node.Height) = (p.Width, p.Height);
            return node;
        }

        var lanes = new DiagramObjectCollection<SfLane>();
        double height = DiagramShapes.SwimlaneHeader;
        foreach (var lane in definition.Lanes)
        {
            var shape = DiagramShapes.Lane(lane.Id, lane.Role.For(language), layout.LaneHeights.GetValueOrDefault(lane.Id, 120));
            foreach (var step in definition.Steps.Where(s => s.LaneId == lane.Id))
            {
                var node = Create(step);
                var position = layout.Steps.GetValueOrDefault(step.Id);
                // The layout stores the top left corner inside the lane body. Syncfusion places the centre, and counts X from
                // the outer edge of the lane header. It also keeps steps at least 20 pixels from the edges of the lane body.
                node.LaneOffsetX = DiagramShapes.LaneHeader + (position?.X ?? 40) + Number(node.Width) / 2;
                node.LaneOffsetY = (position?.Y ?? 30) + Number(node.Height) / 2;
                shape.Children.Add(node);
            }
            lanes.Add(shape);
            height += layout.LaneHeights.GetValueOrDefault(lane.Id, 120);
        }
        if (lanes.Count > 0)
            _swimlanes.Add(new Swimlane
            {
                ID = "swimlane",
                Width = layout.LaneWidth,
                Height = height,
                OffsetX = 20 + layout.LaneWidth / 2,
                OffsetY = 20 + height / 2,
                Orientation = Orientation.Horizontal,
                Header = new SwimlaneHeader
                {
                    Height = DiagramShapes.SwimlaneHeader,
                    Annotation = new ShapeAnnotation { Content = _document.Name.For(language), Style = new TextStyle { Color = "#ffffff" } },
                    Style = new TextStyle { Fill = "#0f6cbd", StrokeColor = "#0f6cbd" }
                },
                Phases = new DiagramObjectCollection<Phase> { DiagramShapes.HiddenPhase(layout.LaneWidth) },
                Lanes = lanes
            });

        // Steps that are not in any lane yet: a draft can contain them.
        foreach (var step in definition.Steps.Where(s => s.LaneId is null))
        {
            var node = Create(step);
            var position = layout.Steps.GetValueOrDefault(step.Id);
            (node.OffsetX, node.OffsetY) = (position?.X ?? 100, position?.Y ?? height + 80);
            _nodes.Add(node);
        }

        foreach (var link in definition.Links)
        {
            var ports = layout.Links.GetValueOrDefault(link.Id);
            var connector = new Connector { ID = link.Id };
            if (link.From is not null) (connector.SourceID, connector.SourcePortID) = (NodeId(layout, link.From), ports?.From ?? "");
            if (link.To is not null) (connector.TargetID, connector.TargetPortID) = (NodeId(layout, link.To), ports?.To ?? "");
            DiagramShapes.StyleConnector(connector);
            if (link.Condition is not null)
                connector.Annotations = new DiagramObjectCollection<PathAnnotation> { DiagramShapes.ConditionLabel(T.Condition(link.Condition)) };
            _connectors.Add(connector);
        }
    }

    /// <summary>A saved drawing holds the texts of the language it was saved in. Show the current one.</summary>
    private void ShowTexts()
    {
        var language = Languages.Current;
        foreach (var node in AllNodes())
            if (_steps.TryGetValue(node.ID, out var step)) SetLabel(node, step.Name.For(language));
        foreach (var lane in Lanes())
            if (_roles.TryGetValue(CleanId(lane.ID), out var role) && lane.Header?.Annotation is { } title) title.Content = role.For(language);
        foreach (var connector in _connectors)
            if (_conditions.GetValueOrDefault(CleanId(connector.ID)) is { } condition && connector.Annotations?.FirstOrDefault() is { } label)
                label.Content = T.Condition(condition);
        if (_swimlanes.FirstOrDefault()?.Header?.Annotation is { } name) name.Content = _document!.Name.For(language);
    }

    // ---------- Reading the drawing back ----------

    /// <summary>Copies what is on screen into the document: data to Definition, drawing to Layout.</summary>
    public void WriteTo(WorkflowDocument document)
    {
        var definition = ReadDefinition();
        document.Definition = definition;
        var layout = new WorkflowLayout { Diagram = _diagram!.SaveDiagram() };

        foreach (var swimlane in _swimlanes)
        {
            var left = swimlane.OffsetX - Number(swimlane.Width) / 2;
            var top = swimlane.OffsetY - Number(swimlane.Height) / 2;
            layout.LaneWidth = Number(swimlane.Width, 940);
            foreach (var lane in swimlane.Lanes)
            {
                layout.LaneHeights[CleanId(lane.ID)] = Number(lane.Height, 120);
                foreach (var node in lane.Children)
                    AddPosition(node, node.OffsetX - Number(node.Width) / 2 - left - DiagramShapes.LaneHeader,
                                      node.OffsetY - Number(node.Height) / 2 - top - DiagramShapes.SwimlaneHeader);
                top += Number(lane.Height, 120);
            }
        }
        foreach (var node in AllNodes().Where(n => LaneOf(n.ID) is null)) AddPosition(node, node.OffsetX, node.OffsetY);
        foreach (var connector in _connectors)
            layout.Links[CleanId(connector.ID)] = new(EmptyToNull(connector.SourcePortID), EmptyToNull(connector.TargetPortID));
        document.Layout = layout;

        void AddPosition(Node node, double x, double y) =>
            layout.Steps[EnsureStep(node).Id] = new(Math.Round(x, 1), Math.Round(y, 1), Number(node.Width, 120), Number(node.Height, 52), node.ID);
    }

    public WorkflowDefinition ReadDefinition()
    {
        var definition = new WorkflowDefinition
        {
            Lanes = Lanes().Select(l => new Lane { Id = CleanId(l.ID), Role = RoleOf(l) }).ToList()
        };
        foreach (var node in AllNodes())
        {
            var step = EnsureStep(node);
            definition.Steps.Add(new Step
            {
                Id = step.Id,
                Type = step.Type,
                Name = WithText(step.Name, Label(node)),
                LaneId = LaneOf(node.ID) is { } lane ? CleanId(lane.ID) : null,
                SlaHours = step.SlaHours,
                Priority = step.Priority,
                AssetId = step.AssetId
            });
        }
        string? StepId(string? nodeId) => AllNodes().FirstOrDefault(n => n.ID == nodeId) is { } node ? EnsureStep(node).Id : null;
        definition.Links = _connectors.Select(c => new Link
        {
            Id = CleanId(c.ID), From = StepId(c.SourceID), To = StepId(c.TargetID), Condition = ReadCondition(c)
        }).ToList();
        return definition;
    }

    private IEnumerable<SfLane> Lanes() => _swimlanes.SelectMany(s => s.Lanes);

    /// <summary>
    /// Steps inside lanes, then steps outside them. Each step is returned once.
    /// A pasted step has the ID of its original plus a suffix, so IDs are compared by how they start.
    /// </summary>
    private IEnumerable<Node> AllNodes() =>
        Lanes().SelectMany(l => l.Children)
               .Concat(_nodes.Where(n => n is not Swimlane && (TypeFromId(n.ID) is not null || _steps.Keys.Any(id => n.ID.StartsWith(id, StringComparison.Ordinal)))))
               .DistinctBy(n => n.ID);

    private SfLane? LaneOf(string nodeId) => Lanes().FirstOrDefault(l => l.Children.Any(n => n.ID == nodeId));
    private Node? FindNode(string nodeId) => AllNodes().FirstOrDefault(n => n.ID == nodeId);
    private Connector? FindConnector(string id) => _connectors.FirstOrDefault(c => c.ID == id);

    private LocalizedText RoleOf(SfLane lane) =>
        WithText(_roles.GetValueOrDefault(CleanId(lane.ID)) ?? [], lane.Header?.Annotation?.Content);

    /// <summary>Text typed on the diagram counts as the text of the current language.</summary>
    private static LocalizedText WithText(LocalizedText stored, string? shown)
    {
        var text = new LocalizedText();
        foreach (var (language, value) in stored) text[language] = value;
        if (!string.IsNullOrWhiteSpace(shown) && shown != stored.For(Languages.Current)) text[Languages.Current] = shown.Trim();
        return text;
    }

    private string? ReadCondition(Connector? connector)
    {
        if (connector is null) return null;
        var shown = connector.Annotations?.FirstOrDefault()?.Content;
        return T.ParseCondition(shown);
    }

    /// <summary>Returns the data of a step, creating it for a node that was just dropped or pasted.</summary>
    private Step EnsureStep(Node node)
    {
        if (_steps.TryGetValue(node.ID, out var step)) return step;

        // Syncfusion adds a suffix to the ID of a dropped or pasted node, so the original is the longest matching prefix.
        var source = _steps.Where(s => node.ID.StartsWith(s.Key, StringComparison.Ordinal)).OrderByDescending(s => s.Key.Length).FirstOrDefault().Value;
        var type = TypeFromId(node.ID);
        if (type is { } dropped && (source is null || source.Type != dropped || StepIds.Stem(dropped) == source.Id)) source = null;
        step = new Step
        {
            Type = source?.Type ?? type ?? StepType.Approval,
            Name = new LocalizedText { [Languages.Current] = Label(node) },
            SlaHours = source is null ? null : source.SlaHours,
            Priority = source?.Priority ?? Priority.Normal,
            AssetId = source?.AssetId
        };
        step.Id = StepIds.Unique(StepIds.Stem(step.Type), _steps.Values.Select(s => s.Id).ToHashSet());
        return _steps[node.ID] = step;
    }

    private static StepType? TypeFromId(string id)
    {
        foreach (var type in Enum.GetValues<StepType>())
            if (id.StartsWith(StepIds.Stem(type), StringComparison.Ordinal)) return type;
        return null;
    }

    // ---------- Editing ----------

    public bool IsIdFree(string id) =>
        StepIds.IsValid(id) && AllNodes().All(n => n.ID == _selectedStep || EnsureStep(n).Id != id);

    /// <summary>Changes one property of the selected step and records it, so undo and redo cover the panel too.</summary>
    public async Task EditStepAsync(Action<Step> change)
    {
        if (_selectedStep is null || !_steps.TryGetValue(_selectedStep, out var step)) return;
        var before = Snapshot(_selectedStep, step);
        change(step);
        _diagram!.AddHistoryEntry(new HistoryEntry { UndoObject = before, RedoObject = Snapshot(_selectedStep, step) });
        await Changed.InvokeAsync(true);
    }

    /// <summary>The name is the node's label, so the diagram records this change by itself.</summary>
    public string? SelectedName
    {
        get => _selectedStep is null || FindNode(_selectedStep) is not { } node ? null : Label(node);
        set
        {
            if (_selectedStep is not null && !string.IsNullOrWhiteSpace(value) && FindNode(_selectedStep) is { } node) SetLabel(node, value.Trim());
        }
    }

    public void SetCondition(string? text)
    {
        if (_selectedLink is null || FindConnector(_selectedLink) is not { } connector) return;
        var shown = T.Condition(T.ParseCondition(text));
        if (connector.Annotations?.FirstOrDefault() is { } label) label.Content = shown;
        else if (shown.Length > 0) (connector.Annotations ??= []).Add(DiagramShapes.ConditionLabel(shown));
    }

    private static Node Snapshot(string nodeId, Step step) => new()
    {
        ID = nodeId,
        AdditionalInfo = new Dictionary<string, object> { [HistoryKey] = JsonSerializer.Serialize(step) }
    };

    private async Task RestoreAsync(IDiagramObject? saved)
    {
        if (saved is not Node node || node.AdditionalInfo is not { } info || !info.TryGetValue(HistoryKey, out var json)) return;
        _steps[node.ID] = JsonSerializer.Deserialize<Step>(json.ToString()!)!;
        await Changed.InvokeAsync(true);
    }

    public void Undo() => _diagram?.Undo();
    public void Redo() => _diagram?.Redo();

    public void Select(ValidationIssue issue)
    {
        IDiagramObject? target = issue.IsLink
            ? _connectors.FirstOrDefault(c => CleanId(c.ID) == issue.ElementId)
            : AllNodes().FirstOrDefault(n => EnsureStep(n).Id == issue.ElementId);
        if (target is not null) _diagram?.Select(new ObservableCollection<IDiagramObject> { target });
    }

    public Task ExportAsync(string fileName, DiagramExportFormat format) =>
        _diagram!.ExportAsync(fileName, format, new DiagramExportSettings
        {
            Region = DiagramPrintExportRegion.Content,
            FitToPage = true,
            Margin = new DiagramThickness { Left = 20, Right = 20, Top = 20, Bottom = 20 }
        });

    // ---------- Run status (Monitor view only; this view never calls WriteTo) ----------

    public async Task ShowStatusAsync(IReadOnlyDictionary<string, StepStatus> statuses)
    {
        if (_diagram is null || _busy) return;
        _diagram.BeginUpdate();
        foreach (var node in AllNodes())
        {
            var step = EnsureStep(node);
            var (fill, stroke, icon) = DiagramShapes.Look(statuses.GetValueOrDefault(step.Id));
            node.Style.Fill = fill;
            node.Style.StrokeColor = stroke;
            node.Style.StrokeWidth = stroke == "#8a8a8a" ? 1 : 2;
            SetLabel(node, $"{icon} {step.Name.For(Languages.Current)}".Trim());
        }
        await _diagram.EndUpdateAsync();
    }

    // ---------- Diagram events ----------

    private void OnConnectorCreating(IDiagramObject item)
    {
        if (item is Connector connector) DiagramShapes.StyleConnector(connector);
    }

    private async Task OnSelectionChangedAsync(Syncfusion.Blazor.Diagram.SelectionChangedEventArgs args)
    {
        if (ReadOnly || _busy) return;
        ReadSelection(args.NewValue?.Count == 1 ? args.NewValue[0] : null);
        await Changed.InvokeAsync(false);
    }

    private void ReadSelection(IDiagramObject? item)
    {
        _selectedLink = (item as Connector)?.ID;
        _selectedStep = item is Node node and not Swimlane && FindNode(node.ID) is { } step ? step.ID : null;
        if (_selectedStep is not null) EnsureStep(FindNode(_selectedStep)!);
    }

    private async Task OnHistoryChangedAsync(HistoryChangedEventArgs args)
    {
        if (ReadOnly || _busy || _undoingOverlap) return;

        // Moving, resizing, dropping, pasting and redo all end here, so one check covers them all.
        // Only new overlaps count, so a drawing that was saved with one can still be edited.
        var overlaps = Overlaps();
        if (args.ActionTrigger != HistoryChangedAction.Undo && !overlaps.IsSubsetOf(_overlaps))
        {
            _undoingOverlap = true;
            await Task.Yield(); // Let the diagram finish the current action first.
            _diagram!.Undo();
            await Task.Yield();
            _undoingOverlap = false;
            ReadSelection();
            await OverlapPrevented.InvokeAsync();
            return;
        }
        _overlaps = overlaps;
        ReadSelection(); // A dropped step is selected before it is in its lane, so look again.
        await Changed.InvokeAsync(true);
    }

    private void ReadSelection()
    {
        var items = (_diagram!.SelectionSettings?.Nodes ?? []).Cast<IDiagramObject>().Concat(_diagram.SelectionSettings?.Connectors ?? []).ToList();
        ReadSelection(items.Count == 1 ? items[0] : null);
    }

    private HashSet<(string, string)> Overlaps() => StepBounds.OverlappingPairs(AllNodes().Select(n =>
        new StepBounds(n.ID, n.OffsetX - Number(n.Width) / 2, n.OffsetY - Number(n.Height) / 2, Number(n.Width), Number(n.Height))));

    // ---------- Small helpers ----------

    private static string Label(Node node) => node.Annotations?.FirstOrDefault()?.Content ?? "";

    private static void SetLabel(Node node, string text)
    {
        if (node.Annotations?.FirstOrDefault() is { } label && label.Content != text) label.Content = text;
    }

    private static double Number(double? value, double fallback = 0) => value ?? fallback;
    private static string? EmptyToNull(string? text) => string.IsNullOrEmpty(text) ? null : text;

    /// <summary>Diagram IDs of dropped items may hold other characters; saved IDs hold letters and digits only.</summary>
    private static string CleanId(string? id) => string.Concat((id ?? "").Where(char.IsAsciiLetterOrDigit));
}
