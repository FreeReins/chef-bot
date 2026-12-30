# Testing

## The checks to run

```sh
scripts/check.sh                                  # build (no warnings allowed) and all .NET tests: one line when clean
scripts/check.sh Planning                         # only one subsystem's tests (a folder)
scripts/check.sh ShoppingTests                    # only one test class
scripts/dev.sh web                                      # build the web page
scripts/dev.sh web-test                                 # accessibility and keyboard tests, ~70 s
```

## .NET tests

[TUnit](https://tunit.dev) tests in one project, `src/ChefBot.Core.Tests`, with a folder per subsystem (`Planning/`,
`Recipes/`, `Accounts/`, `Operations/`), `Shared/` for the checks below and other cross-cutting tests, and `Fakes/` and
`Support/` for what they share. `scripts/check.sh` wraps `dotnet build src/ChefBot.slnx` and
`dotnet run --project src/ChefBot.Core.Tests`, printing only what needs attention. Assertions are awaited:
`await Assert.That(actual).IsEqualTo(expected);`.

- **Engines** are tested directly, with the small catalog and recipe library in `Support/TestData.cs`.
- **Managers** are tested through `TestCore` (`new TestCore().PlanManager()`), wired to in-memory `Fake*` accessors
  that hand out copies the way the real ones do. `FakeMessages` records what was published.
- **Rules about the code itself:**

| Test | Checks |
|---|---|
| `ArchitectureTests` | Project references and calls only go down; only contracts and registrations are public |
| `FileSizeTests` | No `.cs`, `.svelte` or `.js` source file over 400 lines |
| `NoPartialsTests` | No hand-written `partial` class: only source generators may need one |
| `SchemaTests` | Every table is backed up or listed as left out; enums are stored by name |
| `JsonShapeTests` | Every contract is in its JSON context and reads JSON as reflection would |

Without the script, run one class with `dotnet run --project src/ChefBot.Core.Tests --treenode-filter "/*/*/ShoppingTests/*"`.

## Web tests

`scripts/dev.sh web-test` checks every screen with [axe](https://github.com/dequelabs/axe-core) (WCAG 2.2 A and AA) in
light, dark and phone layouts, plus keyboard behaviour, in Playwright's container. No ChefBot runs: `tests/fixtures.js`
answers every `/api` call from `tests/data.js`. A new screen gets a row in `VIEWS` in `tests/a11y.spec.js`.

`scripts/dev.sh web-shot /plan` takes screenshots of one address into `src/ChefBot.Web/shots/`.

## Docs

`scripts/build-docs.sh` fails on a broken link or anchor between pages, or when the build would have to download something.
`scripts/check-docs-nav.py` fails on a page missing from the menu, and the link check workflow covers outside links. See
[Building and releasing](building-and-releasing.md#the-documentation).
