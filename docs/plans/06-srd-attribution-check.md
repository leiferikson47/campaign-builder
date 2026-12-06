# Task 06: SRD attribution check — plan

1. Design doc section: 1.4 Repository and licensing; Decisions "SRD attribution" (2026-11-27) and "SRD attribution check" (2026-12-04, questions 151–158); 1.5 enforcement map row "SRD attribution present". Source page: SRD 5.1 p.1.
2. Boundaries touched: private data (the statement is public SRD 5.1 text, CC-BY-4.0); guard files (.github/guard-paths.txt and .github/CODEOWNERS, one line each). No IRuleset, IAiConnector, PlayerView, single writer or campaign history code.
3. Unverified: none. `Convert.ToHexStringLower` was confirmed by the build in commit 3 (the projects target net10.0).
4. Check: the three new tests in CampaignBuilder.Core.Tests (four test runs), LeakCheck (hooks, `scan staged`, `scan range`, `check-codeowners`), a by-hand pattern read of each staged diff, three failure demonstrations, and a one-time read-only reviewer.

## Context

The "SRD attribution" decision says SRD 5.1's attribution statement must appear word for word wherever SRD content is published, and that the publisher is credited in no other way (SRD 5.1 p.1). Handoff 05 (pull request #4) put the statement in NOTICE, but nothing checks it. If someone "fixes" a curly quote, adds a newline or credits the publisher a second time, nobody would notice. The "SRD attribution check" decision (2026-12-04) settles how this gets checked. The statement is committed once as a plain file, its single source. A test pins that file's size and SHA-256 fingerprint (a hash: a short code that changes if even one byte changes). It also checks that NOTICE holds the file's exact bytes once, on a line of its own, and that NOTICE and README name the publisher nowhere else. The source file then becomes a guard file, so it can't be edited without review.

## What planning found

- origin/main is at ad45577 (the merge of pull request #4), and the working tree is clean. The local `main` branch is behind (c32f88a), so the new branch starts from `origin/main`.
- The input file is 352 bytes with SHA-256 fe6f4d81a21fc59660294af4729cfc6a505f3b01f474e5074553492ba3cfc3fe, matching the handoff. It has no line break, no carriage return and no byte-order mark (BOM: invisible bytes some editors put at the start of a file). Its only non-ASCII characters are the two curly double quotes.
- NOTICE on origin/main holds the input's bytes exactly once, on a line of its own.
- The session's guard allowance names exactly /.github/guard-paths.txt and /.github/CODEOWNERS.
- .gitattributes sets `* text=auto eol=lf`, so Git checks out text files with LF line endings on every operating system. The statement has no line break, so a Windows checkout can't change its bytes.
- CampaignBuilder.Core.Tests already references xUnit 2.9.3, has `ImplicitUsings` and `Nullable` on, and holds no tests. global.json sits at the repo root, which is where the test's repo-root search stops.
- guard-paths.txt has no `/src/` line. CODEOWNERS covers `/src/CampaignBuilder.Core/` as a folder, which check-codeowners doesn't count for a guard path.

## Scope

One pull request on branch handoff-06-srd-attribution-check, base main. Exactly five files change. The handoff's review check says "six" but lists these five; see owner decision 1.

| File | Change |
|---|---|
| docs/plans/06-srd-attribution-check.md | new: this plan |
| src/CampaignBuilder.Core/Licensing/srd-5.1-attribution.txt | new: the input, copied with `cp` |
| tests/CampaignBuilder.Core.Tests/SrdAttributionTests.cs | new: the test file as given in the handoff, with SourcePath changed to the new source name (owner decision 4) |
| .github/guard-paths.txt | one line added |
| .github/CODEOWNERS | one line added |

No other file changes. No app code, no Core .cs file, no .csproj change, no NuGet package, and no change to NOTICE, README or any other guard file. If anything seems to need one of those, stop and ask.

## Order of work

1. Create the branch from origin/main.
2. Commit 1, "docs: add plan for Handoff 06": this plan.
3. Commit 2, "Core: add the SRD 5.1 attribution statement as its single source": `mkdir -p` the Licensing folder, then `cp` the input. The statement is never retyped. After the commit, `git show HEAD:<path> | shasum -a 256` and a byte count must give 352 bytes and the same SHA-256. Nothing reads the file at runtime yet; the About screen will (1.7).
4. Commit 3, "tests: check NOTICE and README against the SRD attribution source": create the test file with the given content. Run `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes`, and paste the output: 0 warnings, 0 errors, and 4 new passing tests. If the compiler, an xUnit analyzer or the formatter complains, make the smallest fix that keeps each check's meaning, and report it. Then prove each test can fail, using working-tree changes only and restoring each with `git checkout --`:
   a. NOTICE's left curly quote becomes a straight quote, and the NOTICE test fails.
   b. A newline is appended to the source file, and the source test fails.
   c. A line crediting the publisher by name is appended to README.md, and the README case fails.
   Show each failure message, then a clean `git status` and green tests.
5. Commit 4, "guards: make the SRD attribution source a guard file": insert `/src/CampaignBuilder.Core/Licensing/srd-5.1-attribution.txt` into guard-paths.txt, and the same path followed by the repo owner's handle into CODEOWNERS. These are single-line insertions, never a whole-file rewrite. Run `dotnet run --project tools/LeakCheck/LeakCheck.csproj -- --repo . check-codeowners` and show 0 problems.
6. A one-time read-only reviewer subagent checks the four commits against the handoff's eight checks. Its tools are Read, Grep, Glob, and Bash only for git, diff, shasum, wc, cmp and dotnet test. It fixes nothing and adds no file under .claude/. Its report goes to the owner.
7. Only after the owner's OK: `scan range origin/main HEAD`, then push (no force, never main). Write the pull request body to $TMPDIR/handoff-06-pr.md from the owner's template and run `scan message` on it. After a second OK, open the pull request. Watch the three CI build jobs and report. No merge.

No commit carries an authorship trailer, session link or generated-with line.

## Before each commit

- Run LeakCheck `scan staged` and show its output. Any finding: stop and report the path, line and hash prefix.
- Read `git diff --cached -U0` by hand with the owner's set of patterns from Handoff 05, and report every hit with its file and line. The expected hits are none. The publisher's name inside the statement isn't matched by any pattern.

## Risks

- **The statement drifts from the source.** It's copied with `cp`, never retyped. Its size and SHA-256 are checked after commit 2, by the test, and by the reviewer.
- **The test code doesn't compile or fails the formatter as given.** Make the smallest fix, keep each check's meaning, and report it. The reviewer compares the file with the given content.
- **A failure demonstration leaks into a commit.** Each one is a working-tree change only, restored with `git checkout --` and followed by a clean `git status`, before commit 4 is staged.
- **Windows CI changes bytes.** .gitattributes forces LF, and the statement holds no line break, so checkout can't alter it. CI on all three systems confirms this.
- **check-codeowners fails after commit 4.** The CODEOWNERS line is the exact guard path, as the check requires. It's run before committing.
- **A hook blocks.** Stop and ask; never work around it.
- **Scope creep.** Core.Tests now has tests, so a line in CLAUDE.md's Commands section goes stale. CLAUDE.md is a guard file outside this session's allowance, so it's listed below as a follow-up, not changed here.

## Proof

- LeakCheck output for each commit and for the branch range.
- By-hand pattern hits listed per commit.
- Byte count and `shasum -a 256` of the committed source.
- `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` output.
- The three failure messages, then clean status and green tests.
- `check-codeowners` output showing 0 problems.
- `git diff origin/main --stat` listing exactly the five files.
- The reviewer's report.
- CI results: build (ubuntu-latest), build (windows-latest) and build (macos-latest).

## Decisions with the owner (defaults adopted at plan approval)

1. File count. The handoff's review check 1 says "exactly six files" but names five. Default: five is correct, and the reviewer is told to expect five. If a sixth file was meant, the owner names it.
2. Base. The local `main` is behind origin/main. Default: branch from `origin/main` (ad45577) and leave the local `main` as it is.
3. By-hand patterns. They aren't in the repo, and this chat doesn't have them. Default: the owner pastes the Handoff 05 pattern set, and no commit is staged until it arrives.
4. .gitignore's never-commit rule srd51-* matched the planned name, so the public source is named srd-5.1-attribution.txt; .gitignore is unchanged (owner, 2026-12-05).

## Design document updates (to list in the pull request)

- 1.5 enforcement map, "SRD attribution present": now checked by SrdAttributionTests in CampaignBuilder.Core.Tests. The About screen half stays a gap until that screen exists (1.7).
- Decisions, "SRD attribution check": done once Handoff 06 merges. Record the source path as src/CampaignBuilder.Core/Licensing/srd-5.1-attribution.txt: the recorded name, srd51-attribution.txt, matched .gitignore's never-commit rule srd51-*, so the public file was renamed and .gitignore is unchanged (owner decision 4). The guard-file status is as recorded.
- Build order: mark Handoff 06 done when merged.
- Follow-up (not in this pull request): CLAUDE.md's Commands section says Core.Tests has no tests. It needs a one-line update in a session whose guard allowance includes CLAUDE.md.
