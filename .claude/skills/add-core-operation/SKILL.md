---
name: add-core-operation
description: "Add a ChefBot use case end to end: manager method, request/response records, JSON context, endpoint, API docs, TestCore tests. USE FOR: new endpoint, new API call, new manager method, new query or report. DO NOT USE FOR: new tables (add-stored-entity), handlers between managers, web UI (add-web-screen)."
---

# Add a core operation

1. **Where**: pick the subsystem and manager from AGENTS.md's table. The endpoint will call only that manager.
2. **Contracts** in `src/ChefBot.Contracts/Messages/`: one `public sealed record` per file,
   positional, with an XML `<summary>` and `<param>` for each field. Public enums get
   `[JsonConverter(typeof(JsonStringEnumConverter<T>))]`.
3. **JSON**: add the top-level request and response to `src/ChefBot.Contracts/ContractJsonContext.cs` under a
   `// <area>` comment. Nested records are picked up automatically.
4. **Interface**: add the method to that manager's `src/ChefBot.Contracts/Services/I*Manager.cs` with a summary.
5. **Work** in `src/ChefBot.<Subsystem>/`: pure logic in an engine (`Engines/`, a singleton in
   `<Subsystem>Registration.cs`). The manager loads through accessors, calls the engine, saves, and calls
   `messages.CommitAsync` once. Use `clock.Today()` for dates.
6. **Constructor change**: `TestCore` builds managers by dependency injection, so only a new accessor or engine
   type needs a line in `TestCore.Register` (`tests/ChefBot.Core.Tests/Support/`).
7. **Endpoint** in `src/ChefBot.Api/Endpoints/<Area>Endpoints.cs`: a static method with
   `[WolverineGet("/api/...")]`, query values as nullable parameters, the manager as `[FromServices]`. Add
   `[Authorize(Policy = Sessions.AdminPolicy)]` only for admin-only operations.
8. **Docs**: add a row to `docs/reference/api.md`, and update the user page in `docs/` the change affects (`docs/AGENTS.md` maps features to pages). Release builds need regenerated Wolverine code
   (CONTRIBUTING.md, "Code made at build time"); Debug needs nothing.
9. **Tests** in `tests/ChefBot.Core.Tests/<Subsystem>/`: engines directly, managers through
   `new TestCore().<Area>Manager()`. Assertions are awaited.
   Compare ordered lists as `string.Join(", ", ...)`; TUnit's `IsEquivalentTo` won't take `int?`
   collections.

## Example

`GET /api/history`: `HistoryRequest`/`HistoryResponse` records, `ChefBot.Recipes/Engines/HistoryEngine.Tell`,
`IJournalManager.GetHistoryAsync`, `Endpoints/HistoryEndpoints.cs`, `Recipes/HistoryTests.cs`.

## Troubleshooting

- `JsonShapeTests` fails: a record from step 2 is missing in step 3.
- `ArchitectureTests` fails: something calls sideways. Move the logic down a layer.
- A type from another subsystem isn't visible: move data down to `ChefBot.ResourceAccess` or `ChefBot.Utilities`;
  for a business rule, have the owning subsystem publish its result in a message.
