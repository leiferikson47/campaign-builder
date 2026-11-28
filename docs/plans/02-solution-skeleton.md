# Task 02: solution skeleton, architecture test and CI

## Context

The public repo holds only guard files (task 01). Task 02 adds the empty .NET solution: four projects, one architecture test, and a CI workflow (an automatic build on GitHub) that builds and tests on Linux, Windows and macOS. Recorded in the Living Design Document, 1.4: "Decision: SDK pin, CI and the main branch (2026-11-27)" and "Decision: Handoff 02 details (2026-11-28)". I read both; this plan matches them. No data files and nothing from the private data folder enter the repo.

Pre-flight:
1. Design doc section: 1.4 Repository and CI, Handoff 02 details; 1.7 task "Add a GitHub Actions workflow…".
2. Boundaries touched: dependencies point inward (the architecture test is that invariant's first check); private data (no data files added).
3. Unverified: see "Unverified" below.
4. Check: the architecture test, plus the three CI jobs.

## Already checked (read-only)

- Repo: branch `main`, clean, one commit `3a9bacf`. Files: `.gitignore`, `CLAUDE.md`, `LICENSE`, `NOTICE`, `README.md`, `docs/plans/01-first-commit.md`, plus `CLAUDE.local.md`, which is untracked and ignored (`.gitignore:486`). That one is expected (CLAUDE.md rule 13), so I did not stop.
- House-rules skill loaded: version v1.3, which matches CLAUDE.md's line.
- `dotnet --version` → `10.0.402`. `dotnet --list-sdks` → `10.0.402 [/usr/local/share/dotnet/sdk]` (the only SDK). `dotnet format --version` → `10.0.402-servicing.26505.111+a8dd…`.
- `gh auth status` → logged in as `leiferikson47`, scopes include `repo` and `workflow`. `git config user.email` ends in `@users.noreply.github.com`.
- `dotnet new sln --dry-run` → would create `Probe.slnx`. **The solution file will be `.slnx`** (the newer XML solution format). The design doc asks that an .slnx be checked to open in VS Code's C# Dev Kit. That's a manual check for the owner, listed under Unverified.
- The `.gitignore` private patterns match none of the planned files.

## Package list (approved by the owner, 2026-11-28)

| Package | Version | License | Apache-2.0 compatible | Source |
|---|---|---|---|---|
| Avalonia.Templates (template pack, installed per user, not in the repo) | 12.2.0 (latest stable) | MIT (from the GitHub repo; the NuGet page text fetched had no license line) | Yes | nuget.org/packages/Avalonia.Templates, github.com/AvaloniaUI/Avalonia.Templates |
| Avalonia | 12.2.0 | MIT | Yes | nuget.org/packages/Avalonia/12.2.0 |
| Avalonia.Desktop | 12.2.0 | MIT | Yes | nuget.org/packages/Avalonia.Desktop/12.2.0 |
| Avalonia.Themes.Fluent2 | 12.2.0 | MIT | Yes | nuget.org/packages/Avalonia.Themes.Fluent2/12.2.0 |
| Avalonia.Fonts.Inter | 12.2.0 | MIT | Yes | nuget.org/packages/Avalonia.Fonts.Inter/12.2.0 |
| ~~AvaloniaUI.DiagnosticsSupport~~ | 2.2.3 | **None declared** (nuspec has no license) | Unknown → **removed** (owner's choice) | api.nuget.org nuspec |
| xunit | 2.9.3 | Apache-2.0 | Yes | nuget.org/packages/xunit/2.9.3 |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 | Yes | nuget.org/packages/xunit.runner.visualstudio/3.1.4 |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | Yes | nuget.org/packages/Microsoft.NET.Test.Sdk/17.14.1 |
| coverlet.collector | 6.0.4 | MIT | Yes | nuget.org/packages/coverlet.collector/6.0.4 |

- The xunit versions come from the template inside the installed SDK (`microsoft.dotnet.common.projecttemplates.10.0.10.0.402.nupkg`, `content/XUnit-CSharp/Company.TestProject1.csproj`). xunit's dependencies are xunit.core 2.9.3, xunit.assert ≥2.9.3 and xunit.analyzers ≥1.18.0, all from the same project (Apache-2.0).
- Note: NuGet marks xunit 2.9.3 as **legacy** ("no longer maintained", security fixes only; xunit.v3 is the suggested successor). The task says to use the SDK's xunit template, so I keep it. Moving to v3 is a suggested later task.
- Template short name: `avalonia.app` (the plain app; the MVVM one is a different template). CLI options: `--framework`, `--avalonia-version` (from `.template.config/dotnetcli.host.json`). The template defaults to `net11.0`, so I pass `--framework net10.0`.
- The NuGet package 12.2.0 has no matching git tag in the template repo (the newest tag is 12.1.2), so I read the template's contents from `main`. After installing, I check the generated csproj against this table before going further.
- Transitive packages (the ones Avalonia itself pulls in, such as SkiaSharp and HarfBuzzSharp) are not checked yet. After restore, I list them with `dotnet list package --include-transitive` and report any license that isn't MIT, Apache-2.0 or BSD before committing.
- GitHub Actions: `actions/checkout` latest is v7.0.1 (2026-07-20), and the moving tag `v7` exists. `actions/setup-dotnet` latest is v6.1.0 (2026-11-03), and tag `v6` exists. Both confirmed with `gh api`. The `global-json-file` input is confirmed in setup-dotnet's `action.yml`.

## Files

New: `global.json`, `Directory.Build.props`, `CampaignBuilder.slnx`, `src/CampaignBuilder.Core/CampaignBuilder.Core.csproj`, `src/CampaignBuilder.GmApp/*` (csproj, App.axaml(.cs), MainWindow.axaml(.cs), Program.cs, app.manifest), `tests/CampaignBuilder.Core.Tests/CampaignBuilder.Core.Tests.csproj`, `tests/CampaignBuilder.Architecture.Tests/{CampaignBuilder.Architecture.Tests.csproj, CoreDependencyTests.cs}`, `.github/workflows/ci.yml`, `docs/plans/02-solution-skeleton.md`.
Changed: `CLAUDE.md` (two edits only).

### global.json
```json
{
  "sdk": {
    "version": "10.0.402",
    "rollForward": "latestPatch"
  }
}
```

### Directory.Build.props
```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

### .github/workflows/ci.yml
```yaml
name: CI

on:
  push:
  pull_request:

permissions:
  contents: read

jobs:
  build:
    strategy:
      fail-fast: false
      matrix:
        os: [ubuntu-latest, windows-latest, macos-latest]
    runs-on: ${{ matrix.os }}
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - name: Build
        run: dotnet build
      - name: Test
        run: dotnet test
      - name: Check formatting
        if: runner.os == 'Linux'
        run: dotnet format --verify-no-changes
```
**Check names GitHub will show** (what you mark as required): `build (ubuntu-latest)`, `build (windows-latest)`, `build (macos-latest)`. In the pull request list they appear as "CI / build (ubuntu-latest) (push)" and "(pull_request)". The required-check name is the part without the prefix and suffix. A push to a branch that has an open pull request runs the workflow twice (once for the push, once for the pull request). That's expected with "every push and every pull request".

### Architecture test (tests/CampaignBuilder.Architecture.Tests/CoreDependencyTests.cs)
```csharp
using System.Xml.Linq;

namespace CampaignBuilder.Architecture.Tests;

public class CoreDependencyTests
{
    // Projects Core may reference, by project name. Empty: Core depends on nothing (dependencies point inward).
    private static readonly string[] AllowedCoreProjectReferences = [];

    [Fact]
    public void Core_references_only_allowed_projects()
    {
        string coreProjectPath = Path.Combine(
            FindRepoRoot(), "src", "CampaignBuilder.Core", "CampaignBuilder.Core.csproj");
        Assert.True(File.Exists(coreProjectPath),
            $"Core project file not found at '{coreProjectPath}', so nothing could be checked.");

        List<string> notAllowed = XDocument.Load(coreProjectPath)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => (string?)element.Attribute("Include") ?? "(ProjectReference with no Include)")
            .Where(include => !AllowedCoreProjectReferences.Contains(
                Path.GetFileNameWithoutExtension(include.Replace('\\', '/'))))
            .ToList();

        Assert.True(notAllowed.Count == 0,
            "Core references projects that are not on its allowed list: " + string.Join(", ", notAllowed));
    }

    // Walks up from the test's output folder to the folder holding global.json (the repo root).
    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException(
            $"No global.json found above '{AppContext.BaseDirectory}'; cannot locate the repo root.");
    }
}
```
In plain words: the test finds the repo folder, opens Core's project file as XML (a structured text format), lists every `<ProjectReference>` (a "this project uses that project" line), and fails with a message naming each one not on the allowed list. The backslash replacement makes a Windows-style path like `..\X\X.csproj` read the same on Linux.

## Order of work (each edit asked first)

1. `git switch -c handoff-02-solution-skeleton`.
2. Write this plan to `docs/plans/02-solution-skeleton.md`.
3. Write `global.json` and `Directory.Build.props`.
4. `dotnet new sln -n CampaignBuilder` → `CampaignBuilder.slnx`.
5. `dotnet new classlib -o src/CampaignBuilder.Core`, then delete `Class1.cs` and the csproj's `<TargetFramework>` line.
6. `dotnet new install Avalonia.Templates::12.2.0` (this installs for my user account, outside the repo; it is the package approval point). Then `dotnet new avalonia.app -n CampaignBuilder.GmApp -o src/CampaignBuilder.GmApp --framework net10.0`. Check the generated csproj against the package table. Then edit:
   - csproj: remove `<TargetFramework>` and the `AvaloniaUI.DiagnosticsSupport` PackageReference block.
   - Program.cs: remove the `//-:cnd:noEmit`, `#if DEBUG`, `.WithDeveloperTools()`, `#endif` and `//+:cnd:noEmit` lines, if they survive generation.
   - MainWindow.axaml: `Title="Game Master Campaign Builder"` and remove the "Welcome to Avalonia!" text (an empty window).
   - `dotnet reference add src/CampaignBuilder.Core/CampaignBuilder.Core.csproj --project src/CampaignBuilder.GmApp` (or the older `dotnet add … reference` form if the new one is refused).
7. `dotnet new xunit -o tests/CampaignBuilder.Core.Tests`: delete `UnitTest1.cs` and the `<TargetFramework>` lines, add a reference to Core.
8. `dotnet new xunit -o tests/CampaignBuilder.Architecture.Tests`: delete `UnitTest1.cs` and the `<TargetFramework>` lines, add `CoreDependencyTests.cs`. No project references.
9. `dotnet sln CampaignBuilder.slnx add` the four projects.
10. Write `.github/workflows/ci.yml`.
11. `dotnet format` once on the generated code.
12. `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`. These must show 0 warnings and 0 errors; on a template warning, stop and show you. Then check the transitive package licenses.
13. Prove the architecture test. Temporarily add `<ProjectReference Include="..\CampaignBuilder.GmApp\CampaignBuilder.GmApp.csproj" />` to Core.csproj, run `dotnet test tests/CampaignBuilder.Architecture.Tests`, and show that it fails naming that reference. Then remove the line and show that it passes. Only the test project is built, because the temporary reference makes a cycle (GmApp→Core→GmApp) that would break a full build.
14. CLAUDE.md: add the version-check line under the "House rules:" line, and replace the Commands placeholder with the three commands and the healthy output actually seen in step 12.
15. Reviewer subagent with a fresh context; then staging check, stat, commit, push, pull request and `gh pr checks --watch`, as in the task's steps 10–15, waiting for your OK where the task says.

## Risks

- **Empty test project.** `dotnet test` on Core.Tests (no tests) may print "No test is available" and might exit non-zero. If it fails, I stop and give you options; no placeholder test.
- **Warnings as errors.** Template code, or NuGet audit warnings (NU19xx, known-vulnerable packages), would fail the build. On any warning I stop and show it.
- `dotnet build` / `dotnet test` / `dotnet format` with no argument must find the single `.slnx` at the root. I expect they do with SDK 10.0.402; step 12 proves it locally.
- `dotnet format --verify-no-changes` on Linux could flag line endings if any template file has CRLF line endings (Windows-style). Step 11 left them unchanged (dotnet format doesn't rewrite line endings without an .editorconfig), and step 12 passed on the Mac. Linux is confirmed only by CI.
- Removing DiagnosticsSupport means a Debug build has no in-app developer tools (F12 inspector) until that package's license is known.

## Options not taken

- Keeping AvaloniaUI.DiagnosticsSupport (no license declared).
- The Avalonia MVVM template (out of scope), and `net11.0` (the template default; the design pins .NET 10).
- xunit.v3 (the SDK template still uses v2).
- A placeholder test in Core.Tests, and a deny-list architecture test (both rejected in the design doc).
- Running `dotnet format` on Windows and macOS too (Linux only, per the task).
- Commit SHA pinning of actions (the task and the design doc say major version tags).

## Unverified until run

- Whether Core.Tests with no tests passes `dotnet test`.
- That the installed 12.2.0 template matches what `main` shows (no git tag for 12.2.0).
- That `Assert.True`/collection expressions compile as written (the compiler decides).
- The empty window on macOS: it builds, but I won't launch it unless you ask; Windows and Linux are built only by CI.
- That `CampaignBuilder.slnx` opens in VS Code's C# Dev Kit (manual check for you).
- Transitive package licenses (checked in step 12).

## Verification

`dotnet build` (0 warnings, 0 errors), `dotnet test` (the architecture test passes), `dotnet format --verify-no-changes` (exit 0), the fail-then-pass proof in step 13, `git status --short` limited to the allowed list, and the three green CI checks on the pull request.

## Design document updates (to list in the pull request)

- 1.4 Handoff 02 details: solution format is `.slnx`; Avalonia 12.2.0 with Fluent2 theme; AvaloniaUI.DiagnosticsSupport removed (no declared license), with an open item to find its license; check names `build (ubuntu-latest|windows-latest|macos-latest)`; checkout@v7, setup-dotnet@v6.
- Suggested tasks: migrate to xunit.v3; developer tools once the license is known.
