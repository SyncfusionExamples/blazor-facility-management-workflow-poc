using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace FacilityWorkflow.Core;

/// <summary>Stores each version as its own file: {id}.v{version}.json.</summary>
public sealed partial class JsonWorkflowRepository(string folder) : IWorkflowRepository
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        // Keeps accented letters readable. The files are never placed in a web page as markup.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<IReadOnlyList<WorkflowSummary>> ListAsync()
    {
        var result = new List<WorkflowSummary>();
        foreach (var id in Files().Select(f => f.Id).Distinct().Order(StringComparer.Ordinal))
            if (await LoadAsync(id) is { } doc)
                result.Add(new(doc.Id, doc.Name, doc.Version, doc.IsDraft));
        return result;
    }

    public async Task<WorkflowDocument?> LoadAsync(string id)
    {
        CheckId(id);
        var newest = Files().Where(f => f.Id == id).OrderByDescending(f => f.Version).FirstOrDefault();
        if (newest.Path is null) return null;

        await using var stream = File.OpenRead(newest.Path);
        var document = await JsonSerializer.DeserializeAsync<WorkflowDocument>(stream, JsonOptions)
                       ?? throw new InvalidDataException($"{Path.GetFileName(newest.Path)} is empty.");
        if (document.SchemaVersion != WorkflowDocument.CurrentSchema)
            throw new InvalidDataException($"{Path.GetFileName(newest.Path)} uses schema {document.SchemaVersion}; this app reads schema {WorkflowDocument.CurrentSchema}.");
        return document;
    }

    public async Task<int> SaveAsync(WorkflowDocument document)
    {
        CheckId(document.Id);
        Directory.CreateDirectory(folder);
        document.Version = Files().Where(f => f.Id == document.Id).Select(f => f.Version).DefaultIfEmpty(0).Max() + 1;

        // Write to a temporary file first, so a crash cannot leave half a workflow behind.
        // The move fails if another save took the same version number, so nothing is overwritten.
        var target = Path.Combine(folder, $"{document.Id}.v{document.Version}.json");
        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(document, JsonOptions));
            File.Move(temporary, target);
        }
        finally
        {
            File.Delete(temporary);
        }
        return document.Version;
    }

    private IEnumerable<(string Id, int Version, string Path)> Files() =>
        !Directory.Exists(folder)
            ? []
            : Directory.EnumerateFiles(folder, "*.json")
                .Select(path => (Match: FileName().Match(Path.GetFileName(path)), Path: path))
                .Where(f => f.Match.Success)
                .Select(f => (f.Match.Groups[1].Value, int.Parse(f.Match.Groups[2].Value), f.Path));

    private static void CheckId(string id)
    {
        if (!StepIds.IsValid(id)) throw new ArgumentException($"'{id}' is not a valid workflow ID.", nameof(id));
    }

    [GeneratedRegex(@"^([A-Za-z][A-Za-z0-9]*)\.v(\d{1,9})\.json$")]
    private static partial Regex FileName();
}

/// <summary>IDs start with a letter and hold only letters and digits, which Syncfusion swimlane IDs require.</summary>
public static partial class StepIds
{
    public static bool IsValid(string? id) => id is not null && Pattern().IsMatch(id);

    public static string Unique(string stem, ICollection<string> taken)
    {
        if (!taken.Contains(stem)) return stem;
        var n = 2;
        while (taken.Contains(stem + n)) n++;
        return stem + n;
    }

    public static string Stem(StepType type) => char.ToLowerInvariant(type.ToString()[0]) + type.ToString()[1..];

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9]{0,59}\z")]
    private static partial Regex Pattern();
}
