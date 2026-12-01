# Phase 0b: the mapper package (pack, CI, coverage, release)

Goal: `../<Name>` (name in STATUS) is a finished open-source package. It packs correctly, CI proves it, coverage
is published, and merging to main releases it to nuget.org the same way ChefBot releases. Work in `../<Name>`, and
never commit or push: the owner does that.

## Steps

1. **Packing** (`src/<Name>/<Name>.csproj`):
   - `IncludeBuildOutput=false`; the dll goes in `analyzers/dotnet/cs`.
   - `DevelopmentDependency=true`, so the package isn't a run-time or transitive dependency.
   - `PackageId`, `Description`, `Authors`, `PackageTags` (source-generator, mapper, mapping, roslyn),
     `PackageLicenseExpression` MIT, `PackageReadmeFile` README.md, `PackageIcon` (a simple PNG made here),
     `PackageProjectUrl`/`RepositoryUrl`.
   - SourceLink, `ContinuousIntegrationBuild` in CI, deterministic, and a `.snupkg` with symbols.
   - Add a test that packs into a temp folder, restores the **sample** against that folder, and builds it. That
     proves the package works as a package, not just as a project reference.
2. **CI** (`.github/workflows/ci.yml`): build, test and coverage on every PR and push. Use the same action versions
   as ChefBot's `.github/workflows/ci.yml`.
   - Upload the cobertura report to Codecov, and fail if line coverage is under 90%.
   - Build the sample against the packed package.
3. **Release** (`.github/workflows/release.yml`): copy ChefBot's approach. On each merge to main, `next-version.sh`
   (copied from `chef-bot/.github/scripts/`) picks the version from Conventional Commits. Then the workflow packs,
   pushes `.nupkg` + `.snupkg` to nuget.org, tags, and makes a GitHub release with notes. Publish with **NuGet
   Trusted Publishing** (OIDC via the `NuGet/login` action, so no long-lived key is stored). An API-key secret is the
   fallback. Use a `0.x` version until the owner calls it stable.
4. **Repo hygiene:**
   - `.github/FUNDING.yml` with `buy_me_a_coffee: strifer.btw`, the same as ChefBot.
   - `dependabot.yml`, `pr-title.yml` (Conventional Commits) and ISSUE_TEMPLATE, copied from ChefBot and trimmed.
   - CHANGELOG.md, generated from the release notes or kept by hand.
5. **README badges and links:** NuGet version and downloads, CI status, Codecov coverage, license, and Buy Me a
   Coffee. Add a "Used by" line (ChefBot, and Invy once it adopts the package).
6. **Owner checklist.** Write it in STATUS and in the new repo's CONTRIBUTING.md "Releases" section. These are
   outward-facing steps the agent does not take:
   - create the GitHub repo (e.g. `FreeReins/<Name>`) and push;
   - sign in to Codecov for the repo;
   - on nuget.org, reserve the id and add a Trusted Publishing policy for the repo's release workflow;
   - merge the first `feat:` commit to release `0.1.0`.

Done when: CI and the pack test pass locally (`act` isn't required; run the same commands), the owner checklist is
in STATUS, and once the owner has done it, `<Name>` 0.1.x is on nuget.org. Phase 0c waits for that.
