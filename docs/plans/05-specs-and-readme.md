# Task 05: approved specs v1 and README support levels — plan

1. Design doc section: 1.4 Repository and licensing; Decisions "Handoff 05 scope" (2026-12-03), "support levels" (2026-11-27) and "SRD attribution" (2026-11-27).
2. Boundaries touched: private data (the specs and NOTICE become public text). No IRuleset, IAiConnector, PlayerView, single writer or campaign history code.
3. Unverified: none. The LeakCheck command forms below were read from tools/LeakCheck/Cli.cs (its usage text) and the three Git hooks.
4. Check: LeakCheck (pre-commit, commit-msg and pre-push hooks, and CI's scan steps), a by-hand pattern read of each staged diff, `git diff --no-index` against each export, and a one-time read-only reviewer. No test project changes: this task holds no code.

## Context

The library schema spec and the SRD parser spec were approved by the owner on 2026-12-04 and exported as Markdown. They become the public reference for the library and parser work, so they go under docs/specs/. The design document's "Handoff 05 scope" decision puts the README fix in the same pull request: the README's opening line still calls the app a Windows, macOS and Linux app, which contradicts the "support levels" decision (macOS supported; Windows and Linux experimental). The "SRD attribution" decision says NOTICE repeats SRD 5.1's attribution statement; NOTICE doesn't hold it yet, and the specs are the first SRD material the repository publishes.

## What planning found

- Both export hashes match the values in the handoff. srd51-attribution.txt is present (one line, UTF-8, LF, no final newline).
- README's current opening description (line 3): "A free, open-source desktop app for Windows, macOS and Linux that helps game masters plan, run and record tabletop campaigns: adventures and encounters, maps, session notes and a record of how the world changes. Compatible with fifth edition."
- No other README line presents Windows or Linux as supported. The heading (line 1) uses the name "Game Master Campaign Builder (working title)", the same name as the new text, so the name stays as it is.
- NOTICE holds only the project name and the copyright line, so commit 4 is kept.
- Export line 3 and line 5 read exactly as the handoff quotes them. Neither export links to a design-chat page. Mermaid blocks: 2 in the library schema spec, 1 in the parser spec; every code fence is paired. Both use LF line endings.
- LeakCheck command forms (from Cli.cs usage and .githooks/):
  - `dotnet run --project tools/LeakCheck/LeakCheck.csproj -- --repo . scan staged`
  - `dotnet run --project tools/LeakCheck/LeakCheck.csproj -- --repo . scan range origin/main HEAD`
  - `dotnet run --project tools/LeakCheck/LeakCheck.csproj -- --repo . scan message "$TMPDIR/handoff-05-pr.md"`

## Scope

One pull request on branch handoff-05-specs-and-readme, base main. Five files change; nothing else:

| File | Change |
|---|---|
| docs/plans/05-specs-and-readme.md | new: this plan |
| docs/specs/library-schema-v1.md | new: the export, with two line edits |
| docs/specs/srd-parser-v1.md | new: the export, with two line edits |
| README.md | line 3 only: the new opening description, word for word |
| NOTICE | appended: one blank line, the lead-in line, then the attribution file's text |

Nothing under .github/, .githooks/, .claude/, tools/LeakCheck/ or tests/, and no change to CLAUDE.md, .gitignore, .gitattributes, Directory.Build.props or global.json. No code, data or PDF. If anything seems to need one of those, stop and ask.

## Order of work

1. Create the branch from main.
2. Commit 1 "docs: add plan for Handoff 05": this plan.
3. Commit 2 "docs: add approved library schema and SRD parser specs (v1)": copy both exports unchanged with `cp`. Then make exactly four single-line edits: on line 3 of each, the date becomes ISO form and the "@" before the owner's name goes. On line 5 of each, only the "This tab is..." sentence becomes "This file is the public spec, committed as docs/specs/<name>." The approval note and the sentences after it stay as exported. Mermaid blocks are not touched. Proof: `git diff --no-index` of each export against its committed file shows only lines 3 and 5.
4. Commit 3 "README: match the support levels": replace line 3 with the owner's text, word for word.
5. Commit 4 "NOTICE: add the SRD 5.1 attribution statement": append one blank line, the lead-in line, then the attribution file's bytes, written with `cat`, not retyped. The statement is never written by hand.
6. A one-time reviewer subagent, read-only (it fixes nothing, and no file is added under .claude/), checks the whole branch. Its report goes to the owner.
7. Only after the owner's OK: scan range, push, write the pull request body to $TMPDIR, scan message on it, and open the pull request after a second OK. Then watch the three CI build jobs and report. No merge.

No commit carries an authorship trailer, session link or generated-with line.

## Before each commit

- LeakCheck scan staged, output shown. Any finding: stop and report the path, line and hash prefix.
- A by-hand read of the staged diff with the owner's set of patterns, every hit reported with its file and line. They look for these kinds of private reference: numbered private working-file references, counts and rule IDs from private working files, book names and their short codes, private-folder and doc-link wording, and names not confirmed as printed in SRD 5.1. The owner listed the expected harmless hits (all in the specs). Anything else: stop and ask.

## Risks

- **A spec quotes something private.** The exports were written to cite SRD 5.1 pages only. LeakCheck, the by-hand read and the reviewer each check that independently. A finding stops the work; nothing is reworded on the spot.
- **An edit touches more than lines 3 and 5.** The `git diff --no-index` proof catches it before commit 2.
- **The NOTICE statement drifts from the source.** It's copied with `cat`, and the reviewer compares NOTICE's added bytes with the supplied file.
- **Scope beyond the recorded decision.** The design document's "Handoff 05 scope" decision names the specs and the README, not NOTICE. The NOTICE line follows the "SRD attribution" decision, so this plan includes it and lists the record update below.
- **A hook blocks.** Stop and ask; never work around it.

## Proof

- Pasted LeakCheck output for each commit and for the branch range.
- By-hand pattern hits listed per commit.
- `git diff --no-index` output for each spec (lines 3 and 5 only), and `shasum -a 256` showing the exports are unchanged.
- `git diff main --stat` listing exactly the five files.
- The reviewer's report.
- CI: build (ubuntu-latest), build (windows-latest) and build (macos-latest) results. No code changes, so `dotnet build` and `dotnet test` are expected to pass unchanged. CI runs them; they aren't rerun locally for a docs-only change unless the owner asks.

## Decisions with the owner (defaults adopted at plan approval)

1. NOTICE's final newline. The attribution file has no final newline. Default: copy its bytes exactly, then add one LF so NOTICE ends like every other text file. The statement itself is unchanged. The alternative is to leave NOTICE without a final newline.
2. NOTICE in this pull request although the "Handoff 05 scope" record doesn't name it. Default: keep it (commit 4), and list the record update below.

## Design document updates (to list in the pull request)

- Handoff 05 scope: add the NOTICE attribution commit; mark Handoff 05 done once merged.
- SRD attribution: NOTICE now repeats the statement. The Core constant, the About screen, the snapshot test and the enforcement map row are still to do.
- Support levels: the README now matches. The Overview and 1.1 already describe it this way.
- Library schema spec and SRD parser spec: record their public paths, docs/specs/library-schema-v1.md and docs/specs/srd-parser-v1.md.

## After the pull request opened

GitHub couldn't draw the library schema spec's data-flow sequence diagram: Mermaid reads a semicolon as the end of a statement. The owner approved a one-line fix in the source doc (2026-12-05): "errors stop the run; nothing is written" became "errors stop the run, and nothing is written". The spec was re-exported (59714 bytes, SHA-256 cc6950f650d03a0e7a1eb97836a932c0f87e5bb087e002bce50a54786db31a45), copied in again with the same two line edits, and committed as a fifth commit.
