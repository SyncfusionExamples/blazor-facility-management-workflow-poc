namespace FacilityWorkflow.Core;

public sealed record WorkflowSummary(string Id, LocalizedText Name, int Version, bool IsDraft);

public interface IWorkflowRepository
{
    Task<IReadOnlyList<WorkflowSummary>> ListAsync();
    /// <summary>Loads the newest version, or null when the workflow does not exist.</summary>
    Task<WorkflowDocument?> LoadAsync(string id);
    /// <summary>Writes a new version. Older versions are kept. Returns the new version number.</summary>
    Task<int> SaveAsync(WorkflowDocument document);
}

public sealed record Asset(string Id, LocalizedText Name, LocalizedText Location);

public sealed record WorkOrder(
    string Id, string AssetId, LocalizedText Summary, Priority Priority, LocalizedText AssignedTo, DateTime CreatedAt);

/// <summary>The integration boundary. The POC uses mock data; a customer API adapter can replace it later.</summary>
public interface IFacilityDataSource
{
    Task<IReadOnlyList<Asset>> GetAssetsAsync();
    Task<WorkOrder> GetWorkOrderAsync(Scenario scenario);
}
