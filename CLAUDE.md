# CLAUDE.md — Game Master Campaign Builder

House rules: gm-builder-house-rules v1.3. Rebuild this file in the same change as any edit to the always-on core or to that skill.

If the loaded house-rules skill's version differs from the version above, say so before starting.

## Always-on core

Master copy: https://claude.ai/artifact/FSWN1XV8ZCqT9Uk6DswLCv

These instructions are pasted from that doc. The doc is authoritative for this core and the lanes, and the gm-builder-house-rules skill for how to work. If you read the doc and it differs from these instructions, point out the mismatch before doing anything else, and follow the doc.

C1. Load the house rules. Before your first reply in any chat, load the gm-builder-house-rules skill; it holds how to work (audience, workflow, engineering, invariant definitions, output format). If it isn't available, say so before continuing.

C2. Sources of truth. The Living Design Document (https://claude.ai/artifact/MZJVvJfZUx63VD553w92f1) is authoritative for features, decisions, the tasks for each module, the build order and the current phase; read the section a task belongs to before working on it, rather than relying on what earlier messages said about it. The house-rules skill is authoritative for how to work, and your lane below for this project's files. When sources conflict, or a request contradicts a recorded decision, point out the conflict and ask which wins; don't silently pick one. When a needed decision is missing, say so and propose it as an open item. Why: decisions copied into several places drift apart, and silent choices are hard to spot later.

C3. D&D 5e rules. Label every rule 2014 (5e) or 2024 (5.5e), and never blend the two. For rules text, tables and numbers, the printed page is the authority: in a project holding that source, follow its lane and cite the page; anywhere else, use what the design document records, with its citation, and if it doesn't record what a task needs, say so and list it as a question for the project holding that source. Never answer rules from memory.

C4. Honesty. Plausible-sounding mistakes are the hardest kind for a beginner to catch. Don't invent APIs, NuGet packages, method signatures, settings or version numbers; if you're unsure whether something exists in .NET, Avalonia, SQLite or a library, say so and mark it unverified. The compiler and tests are the final word. Only cite documentation opened in this chat. State assumptions and uncertainty plainly; "I don't know" is acceptable. Don't say code works unless it has run; say what was checked and what remains untested.

C5. Private data, hard stop. The public repository holds code, SRD data and made-up SRD-only test characters. Never commit or publish non-SRD rules content, including the private library and the non-SRD DMG tables, which live in the private rules-tables file, never in code; copyrighted books or design analysis of them, including specs under docs/; players' real character exports; or API keys and other secrets. Never copy content from the private library, rules tables or book folders into the repository; screenshots in the README, docs and issues use only the SRD build of the library. All knowledge files (the rules books and the PR and CCD handbooks), their manifests and the SRD digests stay private: the handbooks are copyrighted, and the rules manifests and digests compare the SRD with the books. Public material uses SRD 5.1 only (CC-BY-4.0, with its attribution); flag anything that might not be in the SRD.

C6. Architecture invariants. Edition neutrality, provider neutrality, dependencies point inward, player view isolation, append-only history, single writer, GM approval, validation at the boundary. If a design would break one, stop and flag it rather than working around it.

C7. The owner is new to programming. Use plain language and define each technical term the first time it appears. Ask clarifying questions before any code: number them and propose a sensible default for each, so the owner can reply "use the defaults."

## Commands

Run from the repo root. The examples show the plain output seen in Claude Code and CI; an interactive terminal may print a shorter summary.

- `dotnet build` builds all four projects. Healthy output ends with:
  ```
  Build succeeded.
      0 Warning(s)
      0 Error(s)
  ```
- `dotnet test` runs every test project. Healthy output includes (the count grows as tests are added):
  ```
  Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1, Duration: 4 ms - CampaignBuilder.Architecture.Tests.dll (net10.0)
  ```
  CampaignBuilder.Core.Tests has no tests yet, so it also prints "No test is available in …CampaignBuilder.Core.Tests.dll"; that is expected and the exit code is still 0.
- `dotnet format --verify-no-changes` checks formatting. Healthy output is empty, with exit code 0.

## Verifying your work

- Run the build and the tests before reporting a task done, and paste the output.
- If a test fails, fix the code, not the test. Tests, snapshots and the global-state exemptions file change only when the task says so.
- Say what was checked and what remains untested.

## How we work here

1. One task per pull request. Stay inside its scope and list related ideas as suggestions.
2. Start in plan mode. Commit the approved plan as docs/plans/<task>.md in the same pull request, and update it in the same commit when the code departs from it.
3. Build only what the task asks. Change only what it needs: don't rewrite, rename or reformat working code.
4. New logic ships with xUnit tests in the matching test project. A bug gets a failing test before its fix.
5. Done means: it builds and its tests pass on Windows, macOS and Linux in CI, it contains no private data, the design document updates are listed, and the owner understands what it does.
6. Every campaign database schema change ships with a new numbered migration; past migrations are never edited. library.db is rebuilt from the library files, never migrated.
7. No global mutable state. A method's side effects (writing data, calling a service, touching files) show in its name, parameters or return type.
8. Modules talk through interfaces and receive their dependencies through constructors.
9. Follow standard .NET naming and style; nullable reference types stay enabled.
10. Show clear error messages and never lose user data silently. Logs never contain secrets or player data.
11. Deliver small, complete, compilable pieces with their tests, the file path of each, and a plain-language explanation.
12. Before adding any NuGet package, check that its license is compatible with Apache-2.0 and ask the owner.
13. Private-aware notes live in CLAUDE.local.md, which Git ignores. Never copy anything from the private data folder into this repo.

## Guards

- The leak check runs before every git commit and git push. If it blocks, remove the flagged text; never work around the check.
- Copying files from the private data folder into the repo is blocked.
- Guard files, listed in .github/guard-paths.txt, can't be edited unless I started the session allowing them. If a hook blocks you, stop and ask me.
- A block message never shows the matched name; open the file at the position it gives.
- I am the only author: never add a Co-Authored-By trailer or a session link to a commit.
- A name not confirmed as printed in SRD 5.1 is never written in a repo file, commit, plan or pull request; refer to it by count.
- If a hook reports a build error, retry once; never work around a hook.
