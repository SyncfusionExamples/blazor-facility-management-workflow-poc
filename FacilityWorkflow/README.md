# Facility workflow designer (Blazor Diagram POC)

Draw a maintenance workflow in swimlanes, save it as versioned JSON, and play sample work orders through it.
All assets and work orders are synthetic. The workflow is a proposed use case, not a confirmed customer requirement.

## Run it

You need the .NET 8 SDK, access to nuget.org and a Syncfusion license or trial key.

```
dotnet user-secrets set SyncfusionLicenseKey "<your key>" --project src/FacilityWorkflow.Web
dotnet run --project src/FacilityWorkflow.Web
```

Open http://localhost:5080. You can set the environment variable `SyncfusionLicenseKey` instead of the user secret.
Without a key the app still runs, but Syncfusion shows a license message.

Run the core tests, which need no license and no packages:

```
dotnet run --project tests/FacilityWorkflow.Tests
```

To use .NET 10, change `TargetFramework` in `Directory.Build.props` to `net10.0`,
and replace `UseStaticFiles()` with `MapStaticAssets()` in `Program.cs`.

## Status of this build

| Checked | How |
| --- | --- |
| Build against Syncfusion.Blazor.Diagram 36.1.32 | On .NET 8. **The .NET 10 build has not been run.** |
| Model, validator, simulator, JSON storage, overlap rule | Test runner |
| Every criterion in [ACCEPTANCE.md](ACCEPTANCE.md) except the optional grid | Scripted run in Microsoft Edge on .NET 8 |

## Demo script

1. **Design:** select "Urgent?" and its links to show the branch. Change an SLA, then undo.
2. Delete the "No" link and choose Validate. Select the message to jump to the step. Undo, then save.
3. **Monitor:** run Normal (skips escalation), Urgent (escalates), then "Urgent, SLA missed". Choose Next change until the repair turns red.
4. Switch to Italiano.

Users link steps by dragging from the dots on a step's edge, and delete with the Delete key.

## How it fits together

| Part | Contents |
| --- | --- |
| `src/FacilityWorkflow.Core` | Model, validator, simulator, storage, sample data. No Syncfusion types. |
| `src/FacilityWorkflow.Web` | Design and Monitor pages, the shared `WorkflowCanvas`, English and Italian texts |
| `tests/FacilityWorkflow.Tests` | Console test runner |

- **Files:** `src/FacilityWorkflow.Web/App_Data/workflows/{id}.v{version}.json`. Each save adds a file. Delete the folder to start again.
- **Definition and layout** are separate in the file. Run status is never saved.
- **Integration:** implement `IFacilityDataSource` for real assets and work orders, and change one line in `Program.cs`.

## Limits

- The Monitor view uses invented durations. It is not a workflow engine, and nothing is sent to anyone.
- No live Infocad.FM connection, sign-in, permissions or multi-user editing.
- No BIM/CAD editing, no DWG, RVT or IFC files, and no PDF export.
- The optional DataGrid of work orders is not included.
- A step's role comes from its lane, so it is changed by moving the step.
- Steps cannot overlap. A move, resize, drop or paste that would cause it is undone with a message. Syncfusion pastes a copy
  next to its original, so copy and paste of a step is refused; use the palette instead.
- Changing the language reloads the page. The browser warns if there are unsaved changes.
- Renaming the workflow is not part of undo, and its title on the diagram updates when the workflow is next opened.
- A native speaker should review the Italian texts. Syncfusion's own built-in texts are not translated.
