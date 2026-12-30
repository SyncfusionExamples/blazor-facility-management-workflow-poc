namespace FacilityWorkflow.Core;

public enum StepStatus { NotStarted, Active, Completed, Overdue }

public enum Scenario { Normal, Urgent, Overdue }

/// <summary>A step on the path a scenario takes, in minutes from the creation of the request.</summary>
public sealed record TimelineEntry(string StepId, double Start, double End);

public sealed record RunState(
    IReadOnlyDictionary<string, StepStatus> Steps, string? CurrentStepId, bool IsFinished, double? MinutesToSla);

/// <summary>
/// Plays a scenario through a workflow with made-up durations. It reads the workflow and never changes it.
/// This is a demo aid, not a workflow engine.
/// </summary>
public static class StatusSimulator
{
    private const int MaxSteps = 200;

    public static IReadOnlyList<TimelineEntry> BuildTimeline(WorkflowDefinition workflow, Scenario scenario)
    {
        var timeline = new List<TimelineEntry>();
        var step = workflow.Steps.Find(s => s.Type == StepType.ServiceRequest);
        double clock = 0;
        var overdueUsed = false;

        while (step is not null && timeline.Count < MaxSteps)
        {
            var minutes = Duration(step.Type);
            // The first work order that ends in an inspection is the repair itself: make that one late.
            if (scenario == Scenario.Overdue && !overdueUsed && step.Type == StepType.WorkOrder
                && NextStep(workflow, step, scenario)?.Type != StepType.WorkOrder)
            {
                minutes = Math.Max(minutes, (step.SlaHours ?? 4) * 60 - clock + 80);
                overdueUsed = true;
            }
            timeline.Add(new(step.Id, clock, clock + minutes));
            clock += minutes;
            step = NextStep(workflow, step, scenario);
        }
        return timeline;
    }

    public static RunState GetState(
        WorkflowDefinition workflow, IReadOnlyList<TimelineEntry> timeline, double elapsedMinutes)
    {
        var states = workflow.Steps.ToDictionary(s => s.Id, _ => StepStatus.NotStarted);
        string? current = null;
        double? toSla = null;

        foreach (var entry in timeline.Where(e => e.Start <= elapsedMinutes))
        {
            if (elapsedMinutes >= entry.End)
            {
                states[entry.StepId] = StepStatus.Completed;
                continue;
            }
            current = entry.StepId;
            toSla = workflow.FindStep(entry.StepId)?.SlaHours * 60 - elapsedMinutes;
            states[entry.StepId] = toSla <= 0 ? StepStatus.Overdue : StepStatus.Active;
        }
        return new(states, current, timeline.Count > 0 && elapsedMinutes >= timeline[^1].End, toSla);
    }

    /// <summary>The next moment at which something changes: a step ends, or an SLA runs out.</summary>
    public static double NextChange(
        WorkflowDefinition workflow, IReadOnlyList<TimelineEntry> timeline, double elapsedMinutes) =>
        timeline.SelectMany(e => new[] { e.End, workflow.FindStep(e.StepId)?.SlaHours * 60 is { } sla && sla > e.Start && sla < e.End ? sla : e.End })
                .Where(t => t > elapsedMinutes)
                .DefaultIfEmpty(elapsedMinutes)
                .Min();

    private static Step? NextStep(WorkflowDefinition workflow, Step step, Scenario scenario)
    {
        if (step.Type == StepType.Close) return null;
        var links = workflow.Links.Where(l => l.From == step.Id).ToList();
        var wanted = step.Type switch
        {
            StepType.Decision => scenario == Scenario.Normal ? Conditions.No : Conditions.Yes,
            StepType.Inspection => Conditions.Pass,
            _ => null
        };
        var link = links.Find(l => wanted is not null && string.Equals(l.Condition?.Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                   ?? links.FirstOrDefault();
        return workflow.FindStep(link?.To);
    }

    private static double Duration(StepType type) => type switch
    {
        StepType.ServiceRequest => 5,
        StepType.Decision => 5,
        StepType.Approval => 15,
        StepType.WorkOrder => 60,
        StepType.Inspection => 20,
        _ => 5
    };
}
