# Acceptance criteria

Derived from the eight areas in the customer request (ticket of December 29, 2026).
Results are from December 30, 2026: Microsoft Edge, .NET 8, Syncfusion 36.1.32, no license key. The .NET 10 build was not run.
A criterion passes only if it was carried out in the running application and the result was checked.

| ID | Criterion | Result |
| --- | --- | --- |
| **1** | **Workflow designer with draggable steps** | |
| 1.1 | The palette shows all six step types and a lane, each with a readable name | Pass |
| 1.2 | Each of the six step types can be dragged into a lane and gets the right type and the role of that lane | Pass |
| 1.3 | A lane can be dragged into the workflow | Pass |
| 1.4 | A step can be moved, and its links follow | Pass |
| 1.5 | A step can be deleted with the Delete key | Pass |
| 1.6 | The sample opens with no overlapping steps | Pass |
| 1.7 | Moving a step onto another is undone, with a message | Pass |
| 1.8 | Dropping a step from the palette onto another is undone, with a message | Pass |
| 1.9 | Resizing a step over another is undone, with a message | Pass |
| 1.10 | Pasting never leaves a step on top of another. Copy and paste is refused with a message; cut and paste works | Pass |
| 1.11 | After New, New again, or opening another workflow from the list, steps can still be dropped from the palette | Pass |
| **2** | **Links and swimlanes** | |
| 2.1 | Four lanes show the roles: requester, facility manager, coordinator, technician or supplier | Pass |
| 2.2 | A link can be drawn from one step to another, and it connects both | Pass |
| 2.3 | A link can be deleted, and Validate then reports the problem | Pass |
| 2.4 | Moving a step to another lane changes its role | Pass |
| **3** | **Properties** | |
| 3.1 | Selecting a step shows its ID, name, role, SLA, priority and asset | Pass |
| 3.2 | ID, name, SLA, priority and asset can be edited | Pass |
| 3.3 | An ID that is already used is refused, with a message | Pass |
| 3.4 | The condition of a link can be edited | Pass |
| 3.5 | A newly dropped step shows its properties at once | Pass |
| 3.6 | Undo and redo cover property edits and moves | Pass |
| **4** | **Save and reload (JSON)** | |
| 4.1 | Position, links and every edited property are the same after save and reload | Pass |
| 4.2 | Each save adds a version and keeps the earlier file | Pass |
| 4.3 | Leaving with unsaved changes asks for confirmation | Pass |
| 4.4 | A new, empty workflow can be created, saved and reopened | Pass |
| **5** | **Export** | |
| 5.1 | SVG export contains every step and lane | Pass |
| 5.2 | PNG export is a valid image of the whole workflow | Pass |
| **6** | **Run status** | |
| 6.1 | The active step is highlighted | Pass |
| 6.2 | Completed steps are highlighted | Pass |
| 6.3 | An overdue step is highlighted in the "SLA missed" scenario | Pass |
| 6.4 | The Normal scenario skips the escalation step | Pass |
| 6.5 | Play, Pause and Reset work | Pass |
| 6.6 | Play runs to the end without an error in all three scenarios, and Reset and Play work afterwards | Pass |
| **7** | **Italian** | |
| 7.1 | Labels, palette, steps, lanes and conditions are in Italian | Pass |
| 7.2 | Work order values and dates are in Italian | Pass |
| 7.3 | Changing language does not change the saved workflow | Pass |
| **8** | **Optional grid of work orders** | |
| 8.1 | A grid lists mock work orders | **Not included** |
