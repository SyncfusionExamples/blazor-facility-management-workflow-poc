// Small test runner with no packages, so it works offline and without a Syncfusion license.
// Run: dotnet run --project tests/FacilityWorkflow.Tests
using System.Text.Json;
using FacilityWorkflow.Core;

var failed = 0;
var count = 0;
async Task Test(string name, Func<Task> body)
{
    count++;
    try { await body(); Console.WriteLine($"pass  {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"FAIL  {name}\n      {e.Message}"); }
}
Task Sync(string name, Action body) => Test(name, () => { body(); return Task.CompletedTask; });
static void Equal<T>(T expected, T actual, string what = "value")
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{what}: expected {expected}, got {actual}");
}
static WorkflowDefinition Sample() => SampleWorkflows.HvacRepair().Definition;
static string Json(object o) => JsonSerializer.Serialize(o, JsonWorkflowRepository.JsonOptions);

// Each case breaks one thing in the valid sample and expects that problem to be reported.
Task Broken(IssueCode code, string? element, Action<WorkflowDefinition> change) => Sync($"validator reports {code}", () =>
{
    var workflow = Sample();
    change(workflow);
    var issues = WorkflowValidator.Validate(workflow);
    if (!issues.Any(i => i.Code == code && i.ElementId == element))
        throw new Exception($"got: {string.Join(", ", issues)}");
});

await Sync("steps overlap only when they share area", () =>
{
    StepBounds At(string id, double x, double y) => new(id, x, y, 120, 52);
    Equal(true, At("a", 0, 0).Overlaps(At("b", 119, 51)), "corner");
    Equal(false, At("a", 0, 0).Overlaps(At("b", 120, 0)), "touching sides");
    Equal(false, At("a", 0, 0).Overlaps(At("b", 0, 52)), "touching top and bottom");
    Equal("(a, b)", string.Join(", ", StepBounds.OverlappingPairs([At("b", 10, 10), At("c", 500, 0), At("a", 0, 0)])), "pairs");
});
await Sync("sample layout has no overlapping steps", () =>
{
    var sample = SampleWorkflows.HvacRepair();
    foreach (var lane in sample.Definition.Lanes)
        Equal(0, StepBounds.OverlappingPairs(sample.Definition.Steps.Where(s => s.LaneId == lane.Id).Select(s =>
        {
            var p = sample.Layout.Steps[s.Id];
            return new StepBounds(s.Id, p.X, p.Y, p.Width, p.Height);
        })).Count, lane.Id);
});
await Sync("sample workflow is valid", () => Equal("", string.Join(", ", WorkflowValidator.Validate(Sample()))));
await Broken(IssueCode.NoStart, null, w => w.Steps.RemoveAll(s => s.Type == StepType.ServiceRequest));
await Broken(IssueCode.SeveralStarts, "second", w => w.Steps.Add(new() { Id = "second", Type = StepType.ServiceRequest, LaneId = "requester" }));
await Broken(IssueCode.NoClose, null, w => w.Steps.RemoveAll(s => s.Type == StepType.Close));
await Broken(IssueCode.DuplicateId, "performWork", w => w.FindStep("assignWorkOrder")!.Id = "performWork");
await Broken(IssueCode.LinkNotConnected, "link6", w => w.Links.Single(l => l.Id == "link6").To = null);
await Broken(IssueCode.CloseHasNext, "closeRequest", w => w.Links.Add(new() { Id = "x", From = "closeRequest", To = "assessRequest" }));
await Broken(IssueCode.NoNextStep, "assignWorkOrder", w => w.Links.RemoveAll(l => l.Id == "link6"));
await Broken(IssueCode.NotReachable, "island", w => w.Steps.Add(new() { Id = "island", Type = StepType.Approval, LaneId = "requester" }));
await Broken(IssueCode.CannotReachClose, "performWork", w => w.Links.RemoveAll(l => l.Id == "link8"));
await Broken(IssueCode.TooFewBranches, "urgentCheck", w => w.Links.RemoveAll(l => l.Id == "link4"));
await Broken(IssueCode.BranchWithoutCondition, "link3", w => w.Links.Single(l => l.Id == "link3").Condition = " ");
await Broken(IssueCode.RepeatedCondition, "urgentCheck", w => w.Links.Single(l => l.Id == "link4").Condition = "YES");
await Broken(IssueCode.SeveralNextSteps, "assessRequest", w => w.Links.Add(new() { Id = "x", From = "assessRequest", To = "performWork" }));
await Broken(IssueCode.NoLane, "performWork", w => w.FindStep("performWork")!.LaneId = null);
await Broken(IssueCode.SlaMissing, "performWork", w => w.FindStep("performWork")!.SlaHours = 0);
await Sync("validator accepts an empty workflow without crashing", () => Equal(2, WorkflowValidator.Validate(new()).Count));

await Sync("normal scenario skips the escalation", () =>
    Equal("serviceRequest,assessRequest,urgentCheck,assignWorkOrder,performWork,inspectWork,closeRequest",
          string.Join(",", StatusSimulator.BuildTimeline(Sample(), Scenario.Normal).Select(e => e.StepId))));
await Sync("urgent scenario goes through the escalation", () =>
    Equal("serviceRequest,assessRequest,urgentCheck,slaEscalation,assignWorkOrder,performWork,inspectWork,closeRequest",
          string.Join(",", StatusSimulator.BuildTimeline(Sample(), Scenario.Urgent).Select(e => e.StepId))));
foreach (var scenario in new[] { Scenario.Normal, Scenario.Urgent })
    await Sync($"{scenario} scenario never becomes overdue", () =>
    {
        var w = Sample();
        var line = StatusSimulator.BuildTimeline(w, scenario);
        for (double t = 0; t <= line[^1].End; t++)
            if (StatusSimulator.GetState(w, line, t).Steps.Values.Contains(StepStatus.Overdue)) throw new Exception($"overdue at {t}");
    });
await Sync("repair turns overdue at exactly 4 hours", () =>
{
    var w = Sample();
    var line = StatusSimulator.BuildTimeline(w, Scenario.Overdue);
    Equal(StepStatus.Active, StatusSimulator.GetState(w, line, 239).Steps["performWork"], "at 3:59");
    Equal(StepStatus.Overdue, StatusSimulator.GetState(w, line, 240).Steps["performWork"], "at 4:00");
});
foreach (var scenario in Enum.GetValues<Scenario>())
    await Sync($"stepping through {scenario} ends with everything on the path completed", () =>
    {
        var w = Sample();
        var line = StatusSimulator.BuildTimeline(w, scenario);
        double t = 0;
        for (var i = 0; i < 50 && !StatusSimulator.GetState(w, line, t).IsFinished; i++) t = StatusSimulator.NextChange(w, line, t);
        var state = StatusSimulator.GetState(w, line, t);
        Equal(true, state.IsFinished, "finished");
        Equal(line.Count, state.Steps.Values.Count(s => s == StepStatus.Completed), "completed steps");
    });
await Sync("overdue is visible when stepping", () =>
{
    var w = Sample();
    var line = StatusSimulator.BuildTimeline(w, Scenario.Overdue);
    double t = 0;
    for (var i = 0; i < 50; i++)
    {
        t = StatusSimulator.NextChange(w, line, t);
        if (StatusSimulator.GetState(w, line, t).Steps.Values.Contains(StepStatus.Overdue)) return;
    }
    throw new Exception("never overdue");
});
await Sync("a workflow that loops forever still ends the simulation", () =>
{
    var w = Sample();
    w.Links.Single(l => l.Id == "link8").To = "performWork";
    Equal(200, StatusSimulator.BuildTimeline(w, Scenario.Normal).Count, "steps");
});
await Sync("running scenarios does not change the workflow", () =>
{
    var doc = SampleWorkflows.HvacRepair();
    var before = Json(doc);
    foreach (var scenario in Enum.GetValues<Scenario>())
    {
        var line = StatusSimulator.BuildTimeline(doc.Definition, scenario);
        for (double t = 0; t < 500; t += 10) StatusSimulator.GetState(doc.Definition, line, t);
    }
    Equal(before, Json(doc), "document");
});

var folder = Path.Combine(Path.GetTempPath(), "fw-" + Guid.NewGuid().ToString("N"));
try
{
    var repository = new JsonWorkflowRepository(folder);
    await Test("save and reload returns the same document", async () =>
    {
        var doc = SampleWorkflows.HvacRepair();
        doc.Layout.Diagram = "{\"text\":\"è \\\"quoted\\\"\"}";
        Equal(1, await repository.SaveAsync(doc), "version");
        Equal(Json(doc), Json((await repository.LoadAsync(doc.Id))!), "document");
    });
    await Test("each save adds a version and keeps the old one", async () =>
    {
        var doc = (await repository.LoadAsync("hvacRepair"))!;
        Equal(2, await repository.SaveAsync(doc), "version");
        Equal(2, Directory.GetFiles(folder).Length, "files");
        Equal(2, (await repository.ListAsync()).Single().Version, "listed version");
    });
    await Test("unknown workflow loads as null", async () => Equal(null, await repository.LoadAsync("nothing")));
    await Test("IDs cannot point outside the folder", async () =>
    {
        foreach (var bad in new[] { "../secret", "a/b", "", "1abc", "a_b", "a\n" })
            try { await repository.LoadAsync(bad); throw new Exception($"accepted '{bad}'"); }
            catch (ArgumentException) { }
    });
}
finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

await Sync("new IDs do not repeat", () => Equal("workOrder3", StepIds.Unique("workOrder", new[] { "workOrder", "workOrder2" })));

Console.WriteLine($"\n{count - failed} of {count} tests passed");
return failed == 0 ? 0 : 1;
