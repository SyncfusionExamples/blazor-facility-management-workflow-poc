namespace FacilityWorkflow.Core;

/// <summary>Synthetic data only. Nothing here comes from a real facility.</summary>
public sealed class MockFacilityDataSource : IFacilityDataSource
{
    public Task<IReadOnlyList<Asset>> GetAssetsAsync() => Task.FromResult<IReadOnlyList<Asset>>(
    [
        new("HVAC-003", new("Rooftop air handler", "Unità trattamento aria sul tetto"), new("Building 1, roof", "Edificio 1, tetto")),
        new("ELEV-001", new("Passenger lift", "Ascensore passeggeri"), new("Building 1, ground floor", "Edificio 1, piano terra")),
        new("PUMP-012", new("Heating pump", "Pompa di riscaldamento"), new("Building 2, basement", "Edificio 2, seminterrato")),
        new("LIGHT-047", new("Emergency lighting", "Illuminazione di emergenza"), new("Building 2, floor 3", "Edificio 2, piano 3"))
    ]);

    public Task<WorkOrder> GetWorkOrderAsync(Scenario scenario) => Task.FromResult(scenario switch
    {
        Scenario.Normal => new WorkOrder("WO-1001", "HVAC-003",
            new("Replace air filters", "Sostituzione filtri aria"), Priority.Normal, new("Maintenance team", "Squadra manutenzione"), Created),
        Scenario.Urgent => new WorkOrder("WO-1002", "HVAC-003",
            new("No cooling on floor 3", "Raffreddamento assente al piano 3"), Priority.Urgent, new("Maintenance team", "Squadra manutenzione"), Created),
        _ => new WorkOrder("WO-1003", "HVAC-003",
            new("Compressor fault, part on order", "Guasto compressore, ricambio in ordine"), Priority.Urgent, new("Maintenance team", "Squadra manutenzione"), Created)
    });

    private static readonly DateTime Created = new(2027, 1, 11, 8, 30, 0);
}

public static class SampleWorkflows
{
    /// <summary>The maintenance process from the POC brief, plus "Perform work" and the failed-inspection path.</summary>
    public static WorkflowDocument HvacRepair()
    {
        const string requester = "requester", manager = "facilityManager", coordinator = "coordinator", technician = "technician";
        Step S(string id, StepType type, string en, string it, string lane, double? sla = null, Priority priority = Priority.Normal) =>
            new() { Id = id, Type = type, Name = new(en, it), LaneId = lane, SlaHours = sla, Priority = priority, AssetId = "HVAC-003" };
        Link L(string id, string from, string to, string? condition = null) =>
            new() { Id = id, From = from, To = to, Condition = condition };

        return new WorkflowDocument
        {
            Id = "hvacRepair",
            Name = new("HVAC repair", "Riparazione HVAC"),
            Definition = new()
            {
                Lanes =
                [
                    new() { Id = requester, Role = new("Requester", "Richiedente") },
                    new() { Id = manager, Role = new("Facility manager", "Facility manager") },
                    new() { Id = coordinator, Role = new("Coordinator", "Coordinatore") },
                    new() { Id = technician, Role = new("Technician or supplier", "Tecnico o fornitore") }
                ],
                Steps =
                [
                    S("serviceRequest", StepType.ServiceRequest, "Create request", "Crea richiesta", requester),
                    S("assessRequest", StepType.Approval, "Assess request", "Valuta richiesta", manager),
                    S("urgentCheck", StepType.Decision, "Urgent?", "Urgente?", manager),
                    S("slaEscalation", StepType.Approval, "Escalate against SLA", "Escalation SLA", manager, 4, Priority.Urgent),
                    S("assignWorkOrder", StepType.WorkOrder, "Assign work order", "Assegna ordine di lavoro", coordinator, 4),
                    S("performWork", StepType.WorkOrder, "Perform work", "Esegui intervento", technician, 4),
                    S("inspectWork", StepType.Inspection, "Inspect and verify", "Ispeziona e verifica", manager, 4),
                    S("closeRequest", StepType.Close, "Close request", "Chiudi richiesta", manager)
                ],
                Links =
                [
                    L("link1", "serviceRequest", "assessRequest"),
                    L("link2", "assessRequest", "urgentCheck"),
                    L("link3", "urgentCheck", "slaEscalation", Conditions.Yes),
                    L("link4", "urgentCheck", "assignWorkOrder", Conditions.No),
                    L("link5", "slaEscalation", "assignWorkOrder"),
                    L("link6", "assignWorkOrder", "performWork"),
                    L("link7", "performWork", "inspectWork"),
                    L("link8", "inspectWork", "closeRequest", Conditions.Pass),
                    L("link9", "inspectWork", "performWork", Conditions.Fail)
                ]
            },
            Layout = new()
            {
                LaneWidth = 940,
                Links = new()
                {
                    ["link1"] = new("bottom", "top"), ["link2"] = new("right", "left"), ["link3"] = new("right", "left"),
                    ["link4"] = new("bottom", "left"), ["link5"] = new("bottom", "top"), ["link6"] = new("bottom", "top"),
                    ["link7"] = new("right", "left"), ["link8"] = new("right", "left"), ["link9"] = new("bottom", "bottom")
                },
                LaneHeights = new() { [requester] = 100, [manager] = 130, [coordinator] = 110, [technician] = 130 },
                Steps = new()
                {
                    ["serviceRequest"] = new(40, 24, 120, 52),
                    ["assessRequest"] = new(40, 39, 120, 52),
                    ["urgentCheck"] = new(210, 25, 130, 80),
                    ["slaEscalation"] = new(400, 39, 120, 52),
                    ["assignWorkOrder"] = new(400, 29, 120, 52),
                    ["performWork"] = new(400, 39, 120, 52),
                    ["inspectWork"] = new(590, 39, 120, 52),
                    ["closeRequest"] = new(770, 39, 120, 52)
                }
            }
        };
    }

    public static WorkflowDocument Empty(string id) => new()
    {
        Id = id,
        Name = new("New workflow", "Nuovo workflow"),
        Definition = new()
        {
            Lanes =
            [
                new() { Id = "facilityManager", Role = new("Facility manager", "Facility manager") },
                new() { Id = "technician", Role = new("Technician", "Tecnico") }
            ]
        },
        Layout = new() { LaneWidth = 940, LaneHeights = new() { ["facilityManager"] = 150, ["technician"] = 150 } }
    };
}
