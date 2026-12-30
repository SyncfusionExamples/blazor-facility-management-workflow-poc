# Facility workflow designer (Blazor Diagram POC)

Draw a maintenance workflow in swimlanes, save it as versioned JSON, and play sample work orders through it.
All assets and work orders are synthetic. The workflow is a proposed use case, not a confirmed customer requirement.

## Run it

You need the .NET 10 SDK, access to nuget.org and a Syncfusion license or trial key.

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

To use .NET 8, change `TargetFramework` in `Directory.Build.props`, add `<LangVersion>latest</LangVersion>` next to it,
and replace `MapStaticAssets()` with `UseStaticFiles()` in `Program.cs`.

## Status of this build: read before a demo

The Syncfusion package could not be downloaded where this code was written.

| Checked | How |
| --- | --- |
| Model, validator, simulator, JSON storage | Test runner on .NET 10 |
| Page logic: properties, undo of property edits, save, reload, languages, Monitor, drafts | Browser run on .NET 8 with a stand-in for the Syncfusion components |
| Syncfusion API names | Compared with Syncfusion's documentation and public samples |

**Not checked:** a build against Syncfusion.Blazor.Diagram 36.1.32, and anything the real diagram draws or does.
Do this first:

1. **Build.** Fix any API name that differs in 36.1.32. Syncfusion code is only in `DiagramShapes.cs`, `WorkflowCanvas` and `Design.razor`.
2. **Look at the sample.** Four lanes, eight steps, nine links, with no link crossing a step.
3. **Reload.** Move a step, save, and refresh the page. If a yellow notice says the drawing was redrawn, swimlanes did not
   survive `SaveDiagram`/`LoadDiagramAsync` and the fallback is in use. The workflow data is still complete.
4. **Drop.** Drag each step type and a lane from the palette. Check that a step gets the right type and the role of its lane.
5. **Undo.** Change an SLA, move the step, then undo twice and redo twice.
6. **Export.** Check that SVG and PNG show the whole workflow on one page.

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
- Changing the language reloads the page. The browser warns if there are unsaved changes.
- Renaming the workflow is not part of undo, and its title on the diagram updates when the workflow is next opened.
- A native speaker should review the Italian texts. Syncfusion's own built-in texts are not translated.
