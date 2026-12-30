namespace FacilityWorkflow.Core;

public enum IssueCode
{
    NoStart, SeveralStarts, NoClose, DuplicateId, LinkNotConnected, CloseHasNext, NoNextStep,
    NotReachable, CannotReachClose, TooFewBranches, BranchWithoutCondition, RepeatedCondition,
    SeveralNextSteps, NoLane, SlaMissing
}

/// <summary>ElementId is a step ID, or a link ID when IsLink is true.</summary>
public sealed record ValidationIssue(IssueCode Code, string? ElementId = null, bool IsLink = false);

public static class WorkflowValidator
{
    public static bool IsBranching(StepType type) => type is StepType.Decision or StepType.Inspection;

    public static IReadOnlyList<ValidationIssue> Validate(WorkflowDefinition workflow)
    {
        var issues = new List<ValidationIssue>();
        var starts = workflow.Steps.Where(s => s.Type == StepType.ServiceRequest).ToList();

        if (starts.Count == 0) issues.Add(new(IssueCode.NoStart));
        foreach (var extra in starts.Skip(1)) issues.Add(new(IssueCode.SeveralStarts, extra.Id));
        if (workflow.Steps.All(s => s.Type != StepType.Close)) issues.Add(new(IssueCode.NoClose));

        foreach (var group in workflow.Steps.GroupBy(s => s.Id).Where(g => g.Count() > 1))
            issues.Add(new(IssueCode.DuplicateId, group.Key));

        var ids = workflow.Steps.Select(s => s.Id).ToHashSet();
        bool IsConnected(Link l) => l.From is not null && l.To is not null && ids.Contains(l.From) && ids.Contains(l.To);
        foreach (var link in workflow.Links.Where(l => !IsConnected(l)))
            issues.Add(new(IssueCode.LinkNotConnected, link.Id, IsLink: true));

        var links = workflow.Links.Where(IsConnected).ToList();
        var next = links.ToLookup(l => l.From!);
        var previous = links.ToLookup(l => l.To!);

        var reachable = Walk(starts.Select(s => s.Id), id => next[id].Select(l => l.To!));
        var canClose = Walk(workflow.Steps.Where(s => s.Type == StepType.Close).Select(s => s.Id),
                            id => previous[id].Select(l => l.From!));

        foreach (var step in workflow.Steps)
        {
            var outgoing = next[step.Id].ToList();

            if (step.LaneId is null || workflow.Lanes.All(l => l.Id != step.LaneId))
                issues.Add(new(IssueCode.NoLane, step.Id));
            if (step.Type == StepType.WorkOrder && step.SlaHours is not > 0)
                issues.Add(new(IssueCode.SlaMissing, step.Id));

            if (step.Type == StepType.Close)
            {
                if (outgoing.Count > 0) issues.Add(new(IssueCode.CloseHasNext, step.Id));
            }
            else if (IsBranching(step.Type))
            {
                if (outgoing.Count < 2) issues.Add(new(IssueCode.TooFewBranches, step.Id));
                foreach (var link in outgoing.Where(l => string.IsNullOrWhiteSpace(l.Condition)))
                    issues.Add(new(IssueCode.BranchWithoutCondition, link.Id, IsLink: true));
                if (outgoing.Where(l => !string.IsNullOrWhiteSpace(l.Condition))
                            .GroupBy(l => l.Condition!.Trim(), StringComparer.OrdinalIgnoreCase)
                            .Any(g => g.Count() > 1))
                    issues.Add(new(IssueCode.RepeatedCondition, step.Id));
            }
            else if (outgoing.Count == 0) issues.Add(new(IssueCode.NoNextStep, step.Id));
            else if (outgoing.Count > 1) issues.Add(new(IssueCode.SeveralNextSteps, step.Id));

            if (starts.Count > 0 && !reachable.Contains(step.Id))
                issues.Add(new(IssueCode.NotReachable, step.Id));
            // A step with no way out is already reported above.
            if (canClose.Count > 0 && outgoing.Count > 0 && !canClose.Contains(step.Id))
                issues.Add(new(IssueCode.CannotReachClose, step.Id));
        }
        return issues;
    }

    private static HashSet<string> Walk(IEnumerable<string> from, Func<string, IEnumerable<string>> neighbours)
    {
        var seen = new HashSet<string>(from);
        var queue = new Queue<string>(seen);
        while (queue.TryDequeue(out var id))
            foreach (var other in neighbours(id))
                if (seen.Add(other)) queue.Enqueue(other);
        return seen;
    }
}
