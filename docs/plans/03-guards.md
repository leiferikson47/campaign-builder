# Task 03: the guards — plan

1. Design doc section: 1.4 Repository and licensing (leak check, Claude Code hooks, Git hooks folder and review gate decisions), 1.5 enforcement map, 1.7 Tasks, Developer Review row "Handoff 03 guards".
2. Boundaries touched: private data (the leak check guards it). No IRuleset, IAiConnector, PlayerView, single writer or campaign history code.
3. Unverified: see "Unverified" below (mainly the Monitor and NotebookEdit input field names, and Windows `dotnet format` line endings).
4. Check: the new LeakCheck.Tests project, plus CI steps (canary, scan tree, scan range, format, check-codeowners).

## Context

The repo is public and its Git history is permanent. Today only `.gitignore` stands between a non-SRD name or a private file and a commit. This task adds the guards the design doc decided on 2026-11-27 (1.4): one C# tool, `tools/LeakCheck`, used by a Git pre-commit hook, by CI and by two Claude Code hooks; CODEOWNERS for the guard paths; and CI steps. When it's done, a non-SRD name, an ignored file or a copy from the private data folder is blocked before it can reach GitHub, and CI catches anything that gets past a local hook.

## Decisions made with the owner during planning

1. **Canary spelling.** The matcher skips punctuation, so the two canary words joined by a plus sign would themselves be a hit. Docs write "Quillith and Varnmoor", with a word in between. Code builds each word from fragments (`"Quill" + "ith"`, `"Varn" + "moor"`) and joins them at run time.
2. **Line endings.** The 7 CRLF files in `src/CampaignBuilder.GmApp/` are renormalized to LF in this PR (step 11).
3. **Hook timeout.** No `timeout` field; the 600 s default applies.
4. **Allow-list (after review, 2026-11-28).** Three lines were removed: Feywild, Plane of Faerie and Shadowfell. Every other name comes from the design doc's record of non-SRD names that SRD 5.1 itself prints. The hash file was rebuilt afterwards (step 9 again).
5. **Unreadable files fail closed (after review).** A file that git lists but can't read back (`cat-file` answers "missing") is now a tool error (exit 2), named only by its number in the list, instead of being skipped silently. Consequence: a submodule whose commit isn't in this repo also stops `scan staged`, `scan tree` and `scan range`, so CI's tree scan would fail on every run. The repo has no submodules; adding one would need this revisited.

## What the plan-phase checks found

| Check | Result |
|---|---|
| Repo | On `main`, clean, HEAD `3d8d6e3`. The tracked files are exactly those in the task prompt's Context list. Untracked: `CLAUDE.local.md` (ignored, expected) and `bin/`/`obj/` build output (ignored). No `.claude/` folder yet. |
| Tools | dotnet 10.0.402; gh logged in as leiferikson47 (scopes gist, read:org, repo, workflow); git email `344910419+leiferikson47@users.noreply.github.com`; Claude Code 2.1.332 (≥ 2.1.295). |
| Tracked files matching `.gitignore` | `git ls-files --cached --ignored --exclude-standard` prints nothing today (run, exit 0). These are the flags the never-commit check uses. |
| New paths | None of the new files' paths is matched by `.gitignore` (`git check-ignore --no-index`, exit 1). |
| `.gitignore` | Already ignores `.claude/settings.local.json` (line 487). **Scope item 9: no change.** |
| Line endings | 7 files under `src/CampaignBuilder.GmApp/` are stored with CRLF (Windows) line endings: App.axaml, App.axaml.cs, MainWindow.axaml, MainWindow.axaml.cs, Program.cs, app.manifest, and the .csproj (mixed). **Step 11's `git add --renormalize .` will convert them to LF**, a line-endings-only change. Every other file is already LF. |
| History | Commits 3a9bacf and 8e346b2 carry `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`, so the README sentence about early commits is accurate. |
| User settings | `~/.claude/settings.json` sets `attribution.commit` to `""` (no co-author line) and `attribution.pr` to the disclosure line. It doesn't set `sessionUrl`. |
| Master instructions doc | Its always-on core (C1–C7) matches CLAUDE.md. The house-rules skill is v1.3, the version CLAUDE.md names. |

Sample commit message, exactly as it will be written (one line, no body, no trailers):

```
Add leak check, guard hooks, CODEOWNERS and CI guards (task 03)
```

## Documentation looked up (opened in this chat)

- Hooks reference, https://code.claude.com/docs/en/hooks:
  - PreToolUse input: `session_id`, `cwd`, `hook_event_name`, `tool_name`, `tool_input`, `tool_use_id` and others.
  - `tool_input` fields: Bash has `command`, `description`, `timeout`, `run_in_background`. Write has `file_path` (absolute) and `content`. Edit has `file_path`, `old_string`, `new_string`, `replace_all`.
  - Monitor: no table. The doc says a WebSocket watch "takes a `ws` input in place of `command`", which implies a shell watch uses `command` (implied, not stated).
  - NotebookEdit: no field table.
  - Command hook fields: `command`; `args`, an argument list that is spawned directly with no shell, with `command` resolved on PATH; `onFailure` (`"continue"` or `"block"`, Claude Code 2.1.295 or later); `timeout` (default 600 s).
  - `${CLAUDE_PROJECT_DIR}` works in `command` and `args`. Handlers run in Claude's current directory.
  - Exit codes: 0 allows; 2 blocks, with stderr as the reason; any other code is a non-blocking error and the action goes ahead.
  - A matcher made only of letters and `|` is a list of exact tool names.
  - Hooks merge across user, project and local settings.
- Tools reference, https://code.claude.com/docs/en/tools-reference.md: three tools edit files: **Edit, Write, NotebookEdit**. MultiEdit is not listed. PowerShell is a separate shell tool.
- Settings reference, https://code.claude.com/docs/en/settings-reference.md:
  - `attribution.commit`: an empty string hides commit attribution.
  - `attribution.pr`: the line added to PR descriptions.
  - `attribution.sessionUrl` (Boolean, default true): `false` omits the session link. The doc ties it to cloud and Remote Control sessions.
  - These detail entries came from a summary of the page, not verbatim text. The key names also appear verbatim in the page index.
- xUnit packages reused from Core.Tests: coverlet.collector 6.0.4, Microsoft.NET.Test.Sdk 17.14.1, xunit 2.9.3, xunit.runner.visualstudio 3.1.4. These were already approved in task 02. LeakCheck itself uses no packages: JSON (System.Text.Json), SHA-256 and Unicode normalization are all in .NET.

## Files

New:
- `tools/LeakCheck/LeakCheck.csproj`: Exe, RootNamespace `CampaignBuilder.LeakCheck`, no PackageReference.
- `tools/LeakCheck/*.cs`, one job per class:
  - `Program`: a thin `Main`.
  - `Cli`: parses commands and maps errors to exit code 2.
  - `NameNormalizer`: splits words and normalizes names.
  - `HashFile`: loads, validates and writes the hash file.
  - `AllowList`.
  - `Matcher`: finds hits in text.
  - `Git`: runs git with an argument list, never a shell.
  - `RepoScanner`: scan staged, tree and range, plus the never-commit check.
  - `ShellHook` and `EditHook`.
  - `GuardPaths`.
  - `CodeOwnersCheck`.
  - `HashBuilder`.
  - `Report`: the only class that writes findings.
  - Added while building (small helpers): `LeakCheckException` (the one tool-error type), `ListFile` (reads the plain-text list files), `GuardEdits` (the `CB_GUARD_EDITS` setting, split from `GuardPaths`), `HookDecision` (allow, or block with a reason) and `GitObject` (one file's content as read for a scan, or "missing").
- `tools/LeakCheck/allow-list.txt`: the owner's 73 names, one per line.
- `tools/LeakCheck/nonsrd-names.sha256`: the owner builds it in step 9.
- `tests/CampaignBuilder.LeakCheck.Tests/`: the csproj (same template and packages as Core.Tests, referencing `tools/LeakCheck`) and the test classes.
- `.githooks/pre-commit`, `.claude/settings.json`, `.github/guard-paths.txt`, `.github/CODEOWNERS`, `.gitattributes`, `docs/plans/03-guards.md`.

Changed: `CampaignBuilder.slnx` (adds a `/tools/` folder with LeakCheck, and the test project under `/tests/`), `.github/workflows/ci.yml`, `CLAUDE.md`, `README.md`, and the 7 GmApp files (line endings only, from step 11).

## LeakCheck design

All commands take `--repo <dir>` (default: `git rev-parse --show-toplevel` from the current folder). The hash file, allow-list and guard paths are read from fixed places under that folder. Exit codes: 0 clean, 1 findings, 2 tool error.

- **Words**: a run of Unicode letters, combining marks, digits, `'` U+2018 U+2019 and `-` U+2010 U+2011. Each word keeps its position in the original text (line, and column counted in UTF-16 characters, both starting at 1).
- **Normalizing a word**: NFC; curly apostrophes become `'`; U+2010 and U+2011 become `-`; leading and trailing `'` and `-` are trimmed (a word left empty is dropped); lowercase with the invariant culture.
- **A name's text**: its normalized words joined with one space.
- **Hash**: SHA-256 of that text's UTF-8 bytes, as lowercase hex.
- **Matching**: for each word, take the runs of 1 to max-words consecutive words. Line breaks and punctuation between words don't break a run (so "Ossivane, Thrum" matches "Ossivane Thrum"). A one-word run counts only if the word's first letter is uppercase in the original text. A hit is a hash in the file whose text isn't on the allow-list (the allow-list's hashes are subtracted when the hash file loads).
- **Output** per hit: `path:line:column length=N hash=xxxxxxxx`, then `N finding(s)`. When the hit is in a file path or a commit message, the location is written as `path of <list> file #k` (the list is `staged`, `HEAD`, `working-tree` or `commit <short sha>`) or `commit <short sha> message`, so the path itself is never printed. Any path printed for another reason is checked first: a skipped file whose path holds a hit is shown as `<list> file #k`, and a never-commit finding as `ignored file #k`. No exception message includes text taken from the scanned input.
- **Skipped files**: a file with a zero byte in its first 8 KB is skipped as binary, and a file over 5 MB is skipped as too large. Each skip is reported (`skipped (binary): path`) and doesn't change the exit code.
- **Hash file errors** (each exits 2): the file is missing or unreadable, a header line is missing or wrong (format version 1, normalization version 1, max-words of 1 or more, count), the count doesn't match the hash lines, a line isn't 64 lowercase hex characters, or there are zero hashes.
- **Commands**:
  - `scan staged`: the paths and index contents of files staged as added, copied, modified, renamed or type-changed (`git diff --cached --name-only -z --no-renames --diff-filter=ACMRT`, contents through `git cat-file --batch`), plus the never-commit check.
  - `scan tree`: the paths and contents of every file at HEAD (`git ls-tree -r -z HEAD`), plus the never-commit check.
  - `scan range <base> <head>`: for each commit in `git rev-list <base>..<head>`, its message plus the paths and contents of the files it adds or changes. Merge commits are compared with their first parent.
  - `canary`: builds the canary name at run time from pieces, so its two words never sit next to each other in the source. It exits 0 if the committed hash file matches it and 1 if not.
  - `build-hashes --names --allow --out`: prints counts only (names read, blank or `#` lines dropped, allow-listed dropped, duplicates dropped, hashes written, max-words).
  - `check-codeowners`: each line of `guard-paths.txt` must equal the pattern of a CODEOWNERS line that has at least one owner, and must match at least one file from `git ls-files`.
  - `hook shell` and `hook edit`: below. They read their JSON from stdin, allow with exit 0, and block with exit 2 and a reason on stderr. Any error also exits 2.
- **Never-commit check**: `git ls-files --cached --ignored --exclude-standard -z`. Each path is a finding.
- **Files git can't read** (added after review, decision 5): in `scan staged`, `scan tree` and `scan range`, a listed file whose content `git cat-file` answers as "missing" is a tool error (exit 2), named as `<list> file #k`, never by path.

**hook shell** (Bash and Monitor). It reads `tool_input.command`. A Monitor call with `ws`/`url` and no `command` is allowed; any other missing command blocks. The command is split into segments at `&&`, `||`, `;`, `|` and newlines, and each segment is checked against the rules below. When in doubt, a segment is treated as matching a rule, because a false match only costs one scan.
- `git … commit`: runs the staged scan. If the same command also runs `git add` or uses `commit -a`/`--all`, the working-tree files that would be staged (modified and untracked, not ignored) are scanned too, because a PreToolUse hook runs before `git add` has staged anything. It also blocks on any hit in the command text, which holds the message.
- `git … push`: scans the range from the upstream (`@{u}`), or from `origin/main` if there is no upstream, to HEAD.
- `gh pr …` / `gh issue …`: block on any hit in the command text.
- A data-folder copy: the command names the private data folder (`~/Projects/campaign-builder-data`, `$HOME/…`, `${HOME}/…`, or the absolute path built from HOME at run time, so no user name is in the code) together with the word `cp`, `mv`, `rsync`, `ln`, `ditto`, `install` or `tee`, or a `>`.
- Every other command is allowed without running git.

**hook edit** (Edit, Write and NotebookEdit). It reads the path from `file_path`, or `notebook_path` for NotebookEdit, and blocks if neither is there.
- **Leak rule**: it scans every string field in `tool_input` except the path and `old_string`, so a NotebookEdit field name it doesn't know about is still covered.
- **Guard rule**: it applies only to paths inside the repo. Paths are compared case-insensitively after full-path normalization.
  - An Edit, a NotebookEdit, or a Write to an existing file under a guard path needs `CB_GUARD_EDITS`.
  - A Write that creates a new file under `/tests/` is always allowed.
  - A Write that creates any other file under a guard path needs `CB_GUARD_EDITS`.
  - `CB_GUARD_EDITS` is read from the environment once in `Main` and passed in as a parameter, so the code holds no global state.

Every block message names the rule and the next step, for example: `LeakCheck blocked this edit (rule: guard files). CLAUDE.md is listed in .github/guard-paths.txt. Stop and ask the owner; editing it needs a session started with CB_GUARD_EDITS.`

## Exact `.claude/settings.json`

```json
{
  "attribution": {
    "commit": "",
    "pr": "Code written with Claude Code (an AI coding tool) under my direction; I reviewed and approved this change.",
    "sessionUrl": false
  },
  "hooks": {
    "PreToolUse": [
      {
        "matcher": "Bash|Monitor",
        "hooks": [
          {
            "type": "command",
            "command": "dotnet",
            "args": ["run", "--project", "${CLAUDE_PROJECT_DIR}/tools/LeakCheck/LeakCheck.csproj", "--", "--repo", "${CLAUDE_PROJECT_DIR}", "hook", "shell"],
            "onFailure": "block"
          }
        ]
      },
      {
        "matcher": "Edit|Write|NotebookEdit",
        "hooks": [
          {
            "type": "command",
            "command": "dotnet",
            "args": ["run", "--project", "${CLAUDE_PROJECT_DIR}/tools/LeakCheck/LeakCheck.csproj", "--", "--repo", "${CLAUDE_PROJECT_DIR}", "hook", "edit"],
            "onFailure": "block"
          }
        ]
      }
    ]
  }
}
```

## Exact `.github/workflows/ci.yml`

```yaml
name: CI

on:
  push:
  pull_request:

permissions:
  contents: read

env:
  DOTNET_CLI_TELEMETRY_OPTOUT: "1"
  AVALONIA_TELEMETRY_OPTOUT: "1"

jobs:
  build:
    strategy:
      fail-fast: false
      matrix:
        os: [ubuntu-latest, windows-latest, macos-latest]
    runs-on: ${{ matrix.os }}
    steps:
      - uses: actions/checkout@v7
        with:
          fetch-depth: 0
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - name: Build
        run: dotnet build
      - name: Test
        run: dotnet test
      - name: Leak check canary
        run: dotnet run --project tools/LeakCheck -- canary
      - name: Leak check (tracked files)
        run: dotnet run --project tools/LeakCheck -- scan tree
      - name: Leak check (new commits)
        shell: bash
        env:
          EVENT_NAME: ${{ github.event_name }}
          PR_BASE: ${{ github.event.pull_request.base.sha }}
          PR_HEAD: ${{ github.event.pull_request.head.sha }}
          PUSH_BEFORE: ${{ github.event.before }}
          PUSH_AFTER: ${{ github.sha }}
        run: |
          if [ "$EVENT_NAME" = "pull_request" ]; then
            base="$PR_BASE"; head="$PR_HEAD"
          else
            head="$PUSH_AFTER"
            if [ -z "$PUSH_BEFORE" ] || [ "$PUSH_BEFORE" = "0000000000000000000000000000000000000000" ] \
               || ! git cat-file -e "$PUSH_BEFORE^{commit}" 2>/dev/null; then
              base="origin/main"
            else
              base="$PUSH_BEFORE"
            fi
          fi
          dotnet run --project tools/LeakCheck -- scan range "$base" "$head"
      - name: Check formatting
        run: dotnet format --verify-no-changes
      - name: Check CODEOWNERS covers the guard paths
        if: runner.os == 'Linux'
        run: dotnet run --project tools/LeakCheck -- check-codeowners
```

Event values go through `env:` and not straight into the script, so a branch name can't inject shell code. The `cat-file` test also falls back to `origin/main` after a force-push to a branch, when `before` no longer exists.

## Other files

- `.githooks/pre-commit` (LF line endings, executable in Git):
  ```sh
  #!/bin/sh
  # Leak check before each commit (see README, Setup).
  if ! command -v dotnet >/dev/null 2>&1; then
    echo "pre-commit: dotnet not found on PATH, so the leak check can't run. Install the .NET SDK named in global.json, then commit again." >&2
    exit 1
  fi
  root=$(git rev-parse --show-toplevel) || exit 1
  exec dotnet run --project "$root/tools/LeakCheck/LeakCheck.csproj" -- --repo "$root" scan staged
  ```
- `.github/guard-paths.txt`: the 10 paths from the task prompt, in that order.
- `.github/CODEOWNERS`: a comment that the developer relative's GitHub handle is added when the review gate becomes required (design doc 1.4), then the 10 guard paths plus `/src/CampaignBuilder.Core/`, each followed by `@leiferikson47`.
- `.gitattributes`: `* text=auto eol=lf`, then `binary` for `*.png *.jpg *.jpeg *.gif *.bmp *.ico *.icns *.webp *.pdf`.
- CLAUDE.md: a `## Guards` section with the five lines from the task prompt, verbatim, added at the end of the file. Nothing else changes.
- README.md: a `## Setup` section (one step: `git config core.hooksPath .githooks`, which turns on the leak check before each commit), and `## How this project is built` with the four points from the task prompt, both placed before `## License`. Nothing else changes.

## Tests (made-up names only: Brannoch, Ossivane Thrum; hash files built inside each test)

The tests call the tool in-process through `Cli.Run(args, stdin, stdout, stderr, guardEdits)`. Tests that need Git make a temporary repo (`git init`, with a test identity set by `git config` in that repo) and delete it afterwards.

| Test | What breaks it (mutation shown failing) |
|---|---|
| Whole words only (`Brannochs`, `xBrannoch` don't match) | Matching substrings instead of words |
| One-word names only when capitalized | Removing the uppercase check |
| Multi-word names in any case, and across a line break (with the right line and column) | Lowercase-only text / splitting runs at line breaks |
| Curly apostrophe and U+2011 hyphen normalize like `'` and `-` | Removing those mappings |
| Allow-list: a hashed name on the allow-list doesn't hit; build-hashes drops blank, `#` and allow-listed lines and prints only counts | Skipping the allow-list subtraction / the drop |
| Binary file and file over 5 MB skipped and reported | Removing each size or zero-byte check |
| Missing hash file, unreadable hash file (a folder at that path, which works on every OS), zero-hash file, bad header: each exits 2 | Treating each as empty |
| No output ever holds the name: stdout and stderr checked for every case variant, for file, path and commit-message hits | Printing the matched text |
| hook shell blocks: commit with a planted name staged; `git add -A && git commit` with an unstaged planted file; push range with a planted commit; `cp` from the data folder; allows `git status`; malformed JSON exits 2 | Removing each rule |
| hook edit: blocks a Write with a planted name; blocks an Edit of a guard file; allows it with `CB_GUARD_EDITS` set to `*` or `/CLAUDE.md`; allows a new file under `/tests/`; blocks a new file under `/tools/LeakCheck/` | Removing each rule |
| Never-commit: `git add -f` of an ignored file in a temp repo is reported with its path | Removing the check |
| check-codeowners: passes; fails on a missing line, an owner-less line, and a guard path that matches no file | Removing each condition |
| canary with a test-built hash file: exit 0 when the canary is hashed, 1 when not | Inverting the result |
| scan range finds a name in a commit message | Skipping messages |
| Added after review: a staged file git can't read is a tool error (exit 2) that names it by number, not path | Skipping missing files silently (shown failing before the fix) |
| Added after review: a skipped file, a never-commit file and a scan-range file whose path holds a name are each shown by number | Printing the path |

The "failing when removed" demonstrations: for each row, one temporary edit to the tool (shown to the owner and approved first), then `dotnet test --filter`, which fails, then the edit is reverted and the test passes. None of these edits is committed.

## Order of work (the task prompt's steps 6–23, with these notes)

- **8**: write the tool, the allow-list and the tests; `dotnet build`, `dotnet test`; the mutation demonstrations.
- **9**: the owner runs, in a separate Terminal, `dotnet run --project tools/LeakCheck -- build-hashes --names <names file> --allow tools/LeakCheck/allow-list.txt --out tools/LeakCheck/nonsrd-names.sha256`. **The names file must include the canary name** (the two canary words as one name), or `canary` exits 1. Claude Code then reads only the header lines and the count, and runs `canary`.
- **10**: run scan tree. It covers only the files at HEAD (main's files), because the new files aren't committed yet. The new files are scanned when step 19's `git add -A` stages them: `scan staged` runs right then, before the stat is shown, and again through the pre-commit hook and hook shell in step 21. If any scan finds anything, work stops and the positions go to the owner.
- **11**: `.gitattributes`, `git add --renormalize .`, show the owner the 7 GmApp files.
- **12**: check-codeowners can only pass once the new files are known to Git. Before step 19 it will report `/tools/LeakCheck/`, `/.githooks/`, `/.gitattributes` and `/.claude/` as matching no tracked file. That output is shown to the owner, and the check reruns after step 19's `git add -A`, before committing.
- **15**: time one hook call: `echo '{"tool_name":"Bash","tool_input":{"command":"git status"}}' | dotnet run --project tools/LeakCheck -- --repo . hook shell`. If it takes over 2 s, work stops with a proposal for a faster way (most likely running the already-built `LeakCheck.dll` directly, with the hook building it first only when needed).
- **17–23**: as written in the task prompt.

**After the restart in step 16, guard files can't be edited.** If the reviewer in step 18 or CI in step 22 needs a fix under `/tools/LeakCheck/`, `/tests/`, `/.github/` and so on, the owner restarts the session with `CB_GUARD_EDITS` set to that path.

## Risks

- **Every Bash, Edit and Write call now starts `dotnet run`.** If the LeakCheck code fails to build, `onFailure: "block"` blocks every tool call (verified 2026-11-28: it happened twice while building the review fixes, and the owner fixed the build from a separate Terminal). The hooks fail closed, but a half-done edit to LeakCheck locks Claude out. So every LeakCheck edit must leave the code building on its own; see Follow-ups.
- Hook latency: step 15 measures it.
- The shell parsing is a best-effort text check, not a shell parser. It can't follow relative paths (`cd ..; cp campaign-builder-data/x .`), variables, aliases or scripts. CI's scan tree and scan range are the backstop for leaks; for copies, `.gitignore` and the never-commit check are.
- `gh pr create --body-file f` scans only the command text, not the file. PR bodies aren't scanned in CI.
- An apostrophe is part of a word, so a possessive such as "Name's" is a different word from "Name" and doesn't match. The pre-commit hook and CI share this gap.
- Matching spans punctuation, so "Ossivane, Thrum" counts as a hit. That's intended (safer), but it may give rare false positives. The allow-list or rewording fixes them.
- The hashes of short names can be reversed by hashing a list of known names. That reveals only which public book names are on the list, never book text.
- **Windows formatting**: without an `.editorconfig`, `dotnet format` on Windows may expect CRLF and fail on LF files (unverified). Step 13's fallback applies.

## Options not taken

- Bash and jq hooks: they don't run on Windows (design doc decision).
- Husky.Net or the pre-commit framework: they need extra tools (decision).
- NuGet packages for globbing or JSON: everything needed is in .NET.
- A real shell parser: too complex for its value; CI is the backstop.
- Separate CI jobs for the guards: that would add new check names, which the ruleset doesn't require.
- A `timeout` on the hooks: not set, so the 600 s default applies (decision 3).

## Unverified

- ~~Whether `onFailure: "block"` blocks on a `dotnet run` build error.~~ Verified 2026-11-28: it does (see Risks).
- The Monitor `tool_input.command` field name (implied by the doc, not stated), and NotebookEdit's field names. The design copes with both: a missing command blocks, and every string field is scanned.
- `attribution.sessionUrl`: the key is confirmed, but the doc says it covers cloud and Remote Control sessions, so for local CLI commits it may have no effect. Commit trailers are already off through `commit: ""`.
- `disableAllHooks` as a recovery setting.
- Windows `dotnet format` and line endings.
- PowerShell: not matched (out of scope). On Windows, Claude's shell tool may be PowerShell, which these hooks wouldn't see. This is a suggestion for later.

## Follow-ups (suggested tasks, not in this PR)

From the review of 2026-11-28, plus one found while fixing it:

1. **Hyphen-joined and one-word names aren't matched.** Hyphens are word characters, so `Name-Name` and `NameName` don't match the hash of "name name". File names, slugs and C# identifiers often look like that. Changing the word rules changes the hash format, so it needs its own decision.
2. **The edit hook doesn't block a name in the target path**, only in the new text. The pre-commit hook catches it later.
3. **Parallel hook calls may collide** while each one builds LeakCheck in the same `obj/` folder.
4. **No local check of commit messages or pushes made from a terminal.** Only Claude's shell hook and CI check them, so text could be public before CI fails. A `commit-msg` and `pre-push` hook would close this.
5. **The shell hook's working-tree scan can still skip a file without a note**: a path `git ls-files --others` lists that isn't a regular file (an embedded repo), or one deleted between listing and reading. The pre-commit hook still scans the real staged contents.
6. **A broken LeakCheck build locks Claude out** (see Risks). Together with 3, this argues for having the hooks run the last good build of `LeakCheck.dll` instead of `dotnet run`.

## Design doc updates (to make after merge)

- Developer Review, row "Handoff 03 guards": change "not yet specced" to the PR link and `docs/plans/03-guards.md`.
- 1.5 enforcement map: the two Claude Code hook rows and the never-commit row are now implemented. The guard-file hook covers the guard paths in `.github/guard-paths.txt`, a wider set than the 2026-11-27 decision's list, and that decision's "unless the task says so" is implemented as `CB_GUARD_EDITS`.
- 1.7 Tasks: tick the leak-check and Claude Code hooks tasks.
- Record the canary convention and the step-11 renormalization of the GmApp files.
- 1.5 enforcement map: the Claude Code hooks fail closed when LeakCheck doesn't build (verified 2026-11-28). Add Follow-ups 1 and 4 as open gaps.
- Record the allow-list change (decision 4) and the fail-closed rule for unreadable files (decision 5).

## Verification

`dotnet build` (0 warnings, 0 errors), `dotnet test`, `dotnet format --verify-no-changes`, the mutation demonstrations, `canary` exit 0, `scan tree` clean, `check-codeowners` passing after `git add -A`, the hook timing, the four live hook blocks in step 17, the reviewer subagent, the pre-commit hook and hook shell passing on the real commit, and the three CI checks on the pull request.
