# Task 04: guard follow-ups — plan

1. Design doc section: 1.4 Repository and licensing (leak check, Git hooks), 1.5 enforcement map (rows "Private data stays private", "No global mutable state", "The owner is the only author"), 1.7 Tasks (the follow-ups from pull request #2, the three plane names, the reflection test, the NetArchTest check).
2. Boundaries touched: private data (the leak check guards it). No IRuleset, IAiConnector, PlayerView, single writer or campaign history code.
3. Unverified: see "Unverified" below (mainly whether Git's commit-msg file still holds comment and scissors lines, and the Avalonia compiler's generated members).
4. Check: new and changed tests in LeakCheck.Tests and Architecture.Tests; the new commit-msg and pre-push hooks; CI's existing canary, scan tree and scan range steps, which pick up the new rules without any ci.yml change.

## Context

Task 03 (pull request #2) left six follow-ups in docs/plans/03-guards.md. This task closes four of them (1, 4, 5, and the Monitor and NotebookEdit fields), adds the no-global-mutable-state reflection test from the enforcement map, and puts Feywild, Plane of Faerie and Shadowfell back on the allow-list. SRD 5.1 prints all three in spell and monster-rules text (pp.132, 136, 146 and 254), so nothing leaked, and docs/plans/03-guards.md stays as it is.

When it's done:
- Names written as one word (lowercase, capitalized or camelCase) or joined by hyphens are caught.
- Commit messages and pushes made from a terminal are checked locally.
- Co-author trailers, session links and the "generated with" line are blocked in commit messages and in gh pr and gh issue text.
- Core and GmApp are held to "no global mutable state" by a test.

## Decisions made with the owner during planning

1. **Canary in docs** is written "Quillith and Varnmoor". The plus-sign form is a hit (the matcher skips punctuation; task 03 decision 1), so the pre-commit hook would block it.
2. **The existing "xBrannoch" case** moves from `MatchesWholeWordsOnly` into a new camelCase test that expects one hit. The other three cases stay. Detection gets stricter, not looser. This is an intended change from task 03's whole-word rule, under which "xBrannoch" was not a match: a capitalized name inside a camelCase word now counts as a word of its own.
3. **Canary checks three forms**, all joined at run time: the two words with a space; the two capitalized words with none; and the two lowercase words with none. Only a joined hash catches the last one, so canary keeps proving the joined hashes exist after the camelCase split lands.
4. **Monitor and NotebookEdit fields** come from this session's tool schemas (Claude Code 2.1.334), because the docs don't list them. Monitor: `command`, `description`, `timeout_ms`, `ws` {`url`, `protocols`}. NotebookEdit: `notebook_path`, `new_source`, `cell_id`, `cell_type`, `edit_mode`. These are unverified against the docs.
5. **The reflection test covers Core and GmApp only**, as this task says. The enforcement map says "the CampaignBuilder.* assemblies"; LeakCheck's own static readonly arrays and sets would fail that wider rule. The map gets an update (below) instead of a silent widening.
6. **Skip rule for generated code (agreed while building step 14; a departure from "compiler-generated types and members are skipped").** A type or member is skipped only when its own name, or the name of any type it sits in, starts with `<` (the C# compiler) or `!` (Avalonia's XAML compiler). Neither character is legal in a C# identifier, so hand-written code can't use the skip. `[CompilerGenerated]` is no longer a reason to skip, because the attribute can be applied by hand. Listing Avalonia's generated members as exemptions instead would need a new line per window. The four Avalonia members found in GmApp are named in a comment in `GlobalStateTests.cs`. The test also fails if it inspects no type in GmApp; Core may be empty for now. The exemptions file stays empty.

## What the plan-phase checks found

| Check | Result |
|---|---|
| Repo | On `main`, clean, HEAD `18ababf`. Tracked files are exactly task 03's set. Untracked: `CLAUDE.local.md` (ignored, expected) and `bin/`/`obj/` (ignored). |
| Tools | dotnet 10.0.402; gh logged in; git email is a GitHub noreply address; `core.hooksPath` = `.githooks`; Claude Code 2.1.334 for steps 1–20, 2.1.335 from step 21 (both ≥ 2.1.295); `CB_GUARD_EDITS` set to this task's paths. |
| House rules | Skill v1.3, matching CLAUDE.md. |
| Allow-list | 70 names. |
| Hash file header | format-version 1, normalization-version 1, max-words 5, count 40. |
| Hook matchers | `.claude/settings.json` matches `Bash\|Monitor` (hook shell) and `Edit\|Write\|NotebookEdit` (hook edit). NotebookEdit is covered, so no stop. |
| Architecture.Tests | No project references yet: Core and GmApp both get added. |
| History | Commits 3a9bacf and 8e346b2 carry a Co-Authored-By trailer (known since task 03). Pull requests #1 and #2: a preview grep of their descriptions found no authorship text. |
| Memory note (step 4) | `plan-03-decision-4-names-to-remove.md`. It says decision 4 publicly names the three plane names the owner had said not to add anywhere, and asks for decision 4 to be reworded in the next task's pull request. Step 18 replaces it. |

## Documentation looked up (opened in this chat)

- Hooks reference, https://code.claude.com/docs/en/hooks:
  - PreToolUse field tables cover Bash, Write and Edit, but not Monitor or NotebookEdit.
  - A matcher made only of letters and `|` is a list of exact tool names.
- Tools reference, https://code.claude.com/docs/en/tools-reference:
  - Monitor: "A WebSocket watch takes a `ws` input in place of `command`"; `ws` has `url` (required) and `protocols`; `timeout_ms` applies.
  - NotebookEdit targets cells "by their `cell_id`", with modes replace, insert (needs `cell_type`) and delete. No field table.
- githooks, https://git-scm.com/docs/githooks:
  - commit-msg: "a single parameter, the name of the file that holds the proposed commit log message"; a non-zero exit aborts the commit; `--no-verify` bypasses it.
  - pre-push: two parameters, the remote's name and location. Each standard-input line is `<local-ref> SP <local-object-name> SP <remote-ref> SP <remote-object-name> LF`. A deleted ref has local ref `(delete)` and an all-zeroes local object name. A remote ref that doesn't exist yet has an all-zeroes remote object name. A non-zero exit aborts the push.
  - Hooks run from the working-tree root, and hooks without the executable bit are ignored.
- git-commit, https://git-scm.com/docs/git-commit:
  - The `--cleanup` modes, and the scissors line `# ------------------------ >8 ------------------------`.
  - "If multiple `-m` options are given, their values are concatenated as separate paragraphs."
- Git for Windows (for the record): its FAQ (https://gitforwindows.org/faq; the old wiki FAQ is retired) says nothing about how hooks run. No source found.

## Files

Changed:
- `tools/LeakCheck/allow-list.txt`: add the three names (73).
- `tools/LeakCheck/nonsrd-names.sha256`: rebuilt by the owner, format version 2.
- `tools/LeakCheck/HashFile.cs`, `HashBuilder.cs`, `NameNormalizer.cs`, `Matcher.cs`: the version-2 format, joined forms and the second pass.
- `tools/LeakCheck/Cli.cs`: `scan message`, `scan range --all`, the three-form canary, the build-hashes counts.
- `tools/LeakCheck/RepoScanner.cs`: authorship on commit messages, full history, the note for files that aren't regular files.
- `tools/LeakCheck/ShellHook.cs`: authorship on commit and gh text.
- `tools/LeakCheck/GitObject.cs`: an optional skip reason.
- `tests/CampaignBuilder.LeakCheck.Tests/`:
  - `MatcherTests.cs`: the xBrannoch move only.
  - `TestSupport.cs` and `TempRepo.cs`: helpers (Monitor and NotebookEdit input; test hash files now include joined forms).
  - New test classes.
- `tests/CampaignBuilder.Architecture.Tests/CampaignBuilder.Architecture.Tests.csproj`: references to Core and GmApp.
- `CLAUDE.md` (two lines in Guards) and `README.md` (one sentence).

New:
- `tools/LeakCheck/Authorship.cs`: the authorship rule.
- `.githooks/commit-msg` and `.githooks/pre-push`.
- `tests/CampaignBuilder.Architecture.Tests/GlobalStateCheck.cs` (the check), `GlobalStateTests.cs` and `global-state-exemptions.txt` (comments only).
- `docs/plans/04-guard-follow-ups.md`: this plan.

## LeakCheck design

**Hash file, format version 2.** Exact header, with the numbers as an example:
```
# LeakCheck hash file. Each line below the header is the SHA-256 of one normalized non-SRD name, or, marked "joined", of a multi-word name's normalized words joined with no space.
# format-version: 2
# normalization-version: 2
# max-words: 5
# name-count: 41
# hash-count: 70
```
- Each body line is `<64 lowercase hex>` (a name) or `<64 lowercase hex> joined` (a joined form), sorted by hash.
- `name-count` is the number of names hashed, after dropping blank, comment, allow-listed and duplicate lines.
- `hash-count` is the number of body lines.
- A hash that is both a name and a joined form is written once, as `joined`, because a joined form matches in any case, which is the stricter rule.
- Load fails (exit 2) if:
  - a header line is missing or wrong;
  - `hash-count` doesn't equal the body lines;
  - a body line is malformed;
  - there are zero hashes.
- **Step 10**: the reader accepts version 1 (format 1 with normalization 1 and `count`, as today) or version 2 (format 2 with normalization 2, `name-count` and `hash-count`).
- **Step 11**: version 1 becomes the tool error "the hash file is format version 1, which this tool no longer reads; rebuild the hashes with the build-hashes command (docs/plans/04-guard-follow-ups.md)". The existing bad-header test cases still fail as they should.
- `HashFile` keeps its two-argument constructor, so `MatcherTests.MatcherFor` compiles unchanged. A three-argument one adds the joined set.

**build-hashes.** For each kept name of two or more words, it also writes the hash of its normalized words joined with no space. A joined form is dropped if it equals an allow-listed name, either as written or with its own spaces removed. It prints counts only. "hashes written" still counts name hashes, as in version 1, so the existing BuildHashesTests stays unchanged, and a new line, `joined forms written`, counts the joined forms (changed while building step 10). In the same way, `HashFile.Hashes` holds the name hashes and a new `HashFile.JoinedHashes` holds the joined forms.

**Matcher.**
- Pass 1 is unchanged: runs of 1 to max-words words; a one-word run counts only if its first letter is uppercase.
- Pass 2 runs over the same text, with each word split at hyphens and at every lowercase-to-uppercase boundary. Each piece keeps its own line and column. It then uses the same run rules.
- In both passes, a one-word run whose hash is a joined form counts in any case.
- Hits from both passes are merged, without duplicates (same line, column and length; the first found is kept), in text order. (Changed while building step 11: the plan first included the hash, but camelCase "OssivaneThrum" then gave two hits on one span, the joined hash from pass 1 and the name hash from pass 2.)
- Allow-listed names are subtracted in both forms: as written, and with the spaces removed.

**canary.** Builds the three forms from fragments at run time (decision 3). It exits 0 only if each form has a hit, and prints which form numbers were missing, never the text.

**Authorship rule** (`Authorship.FindLines(text)` → line numbers). A line counts if it starts, after spaces and in any case, with `Co-Authored-By:` or `Claude-Session:`, or if it contains the "Generated with Claude Code" text (case-insensitive).
- It applies to commit messages in `scan range` and `scan message`, and to the commit and gh text in `hook shell`.
- It never applies to file contents.
- A finding reads `<location>:<line> rule: authorship`. The fix-it line names the rule in words and never quotes the trailer.

**Hook shell extra.** Command text isn't split into lines the way a message is: `git commit -m "subject" -m "Co-Authored-By: …"` puts the trailer after a quote. So in hook shell only, a line start also counts right after a `"` or `'`.

**scan message `<file>`.**
- Reads the file and cuts it at the scissors line if there is one, so `git commit -v` diffs aren't scanned.
- Runs the name matcher and the authorship rule over the rest.
- Location: the file path as given, or `message file` if the path itself has a hit.
- Exit codes: 0 clean, 1 findings, 2 tool error (for example, a missing file).

**scan range, full history: `scan range --all <head>`.** It scans every commit reachable from `<head>` (`git rev-list --reverse <head>`), so the root commit is included. The existing code already scans a parentless commit's whole tree.

**Non-regular files in the working-tree scan.** `ReadWorkingFile` returns a skip reason instead of a silent null:
- `not a regular file: a directory, such as an embedded Git repository`;
- `not a regular file: a symbolic link that doesn't point to a file`;
- `missing (deleted after it was listed)`.

(Changed while building step 12: Git 2.54 doesn't list a named pipe in `git ls-files --others`, which was checked in a throwaway repo. It lists an embedded repository as `dir/` and a symbolic link as itself. So the planned "other" reason has nothing to catch. It was replaced by the symbolic-link reason, since a link to a directory or to nothing has no file content to read. A link to a file is still read through, as before.)

**Report** gains `AddAuthorshipFindings(location, lines)`, which writes `location:line rule: authorship`, and `HasAuthorshipFindings`. The CLI, hook shell and push block use it to add one line explaining the rule in words, never quoting the trailer.

`ScanFiles` writes `skipped (<reason>): <path>` and shows the path by number if it holds a hit. The note shows in a block message and in `scan` output. On an allowed commit Claude Code shows no hook output, so the note is mainly for tests and blocks.

## Git hooks

Both are short `sh` scripts like pre-commit, with the same "dotnet not found" message, LF line endings (through .gitattributes) and `git update-index --chmod=+x`.

`.githooks/commit-msg`:
```sh
#!/bin/sh
# Leak check and authorship check on each commit message (see README, Setup).
if ! command -v dotnet >/dev/null 2>&1; then
  echo "commit-msg: dotnet not found on PATH, so the leak check can't run. Install the .NET SDK named in global.json, then commit again." >&2
  exit 1
fi
root=$(git rev-parse --show-toplevel) || exit 1
exec dotnet run --project "$root/tools/LeakCheck/LeakCheck.csproj" -- --repo "$root" scan message "$1" </dev/null
```

`.githooks/pre-push`:
```sh
#!/bin/sh
# Leak check on the commits each push sends (see README, Setup).
if ! command -v dotnet >/dev/null 2>&1; then
  echo "pre-push: dotnet not found on PATH, so the leak check can't run. Install the .NET SDK named in global.json, then push again." >&2
  exit 1
fi
root=$(git rev-parse --show-toplevel) || exit 1
zero=$(git hash-object --stdin </dev/null | tr '0-9a-f' '0')
status=0
while read -r local_ref local_oid remote_ref remote_oid; do
  [ "$local_oid" = "$zero" ] && continue  # a deleted ref sends no commits
  if [ "$remote_oid" = "$zero" ] || ! git cat-file -e "$remote_oid^{commit}" 2>/dev/null; then
    base=origin/main  # new remote ref, or a remote commit we don't have
  else
    base=$remote_oid
  fi
  dotnet run --project "$root/tools/LeakCheck/LeakCheck.csproj" -- --repo "$root" scan range "$base" "$local_oid" </dev/null || status=1
done
exit $status
```
- The `zero` line takes the length of the all-zeroes name from the repo's hash, so it also works in SHA-256 repos (the same idiom as Git's sample pre-push hook).
- `</dev/null` keeps `dotnet` from reading Git's ref lines.

## Reflection test (Architecture.Tests)

`GlobalStateCheck.FindProblems(IEnumerable<Type> types, IReadOnlyList<string> exemptionLines)` returns messages, one per offending member or stale exemption.

**What it checks:**
- Every static field (public and non-public, declared on the type) is `const`, or `readonly` of an allowed type. The allowed types are the primitive types, string, decimal, DateTime, DateTimeOffset, TimeSpan, Guid and enums.
- No static property has a setter, of any visibility.

**What it skips:** a type or member whose own name, or the name of any type it sits in, starts with `<` or `!` (decision 6).

**Exemptions:**
- One `Namespace.Type.Member: reason` per line; nested types use `+`, as in reflection names. `#` lines and blank lines are skipped.
- A malformed line, or one that matches no member, is a failure.
- The file starts with comments only.

**Tests:**
- The real test runs over `typeof(Core marker).Assembly` and `typeof(GmApp.App).Assembly`. Core has no types yet, so it's loaded with `Assembly.Load("CampaignBuilder.Core")` through the project reference.
- Planted cases run over nested types in the test file: a mutable static field, a static readonly `List<int>`, a static property with a setter, an exempted member (passes) and a stale exemption.

If Core or GmApp needs an exemption (for example, members Avalonia's XAML compiler adds), work stops at step 14 and the members go to the owner.

## Tests

Made-up names only (Brannoch, Ossivane Thrum), with hash files built inside each test. "What breaks it" is the mutation shown failing, then reverted.

| Test | What breaks it |
|---|---|
| Joined name in lowercase and capitalized (`ossivanethrum`, `Ossivanethrum`) hits | Joined hashes not written / joined forms needing uppercase |
| camelCase (`OssivaneThrum`) and hyphenated (`ossivane-thrum`) hit, with the right column | No second pass / no hyphen or case split |
| Capitalized one-word name split from a longer word (`xBrannoch`, `BrannochHall`, `Brannoch-like`) hits; `xbrannoch` doesn't | No split / uppercase rule dropped in pass 2 |
| No duplicate hits when both passes find the same run | No dedupe |
| Allow-listed name in joined form doesn't hit; build-hashes doesn't write it | Joined form not subtracted / not dropped |
| Version-1 hash file is a tool error that says to rebuild | Accepting version 1 |
| Version-2 header: wrong hash-count, missing name-count, normalization 1 with format 2 → exit 2 | Each check removed |
| canary: exit 0 with all three forms; 1 when the joined hash is missing | Checking only the spaced form |
| scan message: a name; each authorship form (two trailers in mixed case and indented, plus the generated line) → exit 1, positions only; clean → 0; text after the scissors line ignored | Each rule removed / no scissors cut |
| scan range finds a trailer in a commit message; `--all` includes the root commit | No message rule / range excluding root |
| hook shell blocks a commit whose `-m` holds a trailer (heredoc form and second-`-m` form), and gh pr text holding the generated line | Rule not applied in hook shell / no after-quote line start |
| Working-tree note for an untracked embedded repo, with path and reason | Silent skip |
| Monitor (decision 4 fields): a command copying from the data folder blocks; a harmless command passes; a `ws` watch passes | Rule removed |
| NotebookEdit: `new_source` with a name blocks; a clean cell passes; a guard-path notebook blocks without CB_GUARD_EDITS | Rule removed |
| commit-msg and pre-push in a temp Git repo (below) | Script lines removed |
| Reflection: planted static field, readonly mutable type, setter, stale exemption each fail; exempted member passes | Each check removed |

**Script tests** (`[UnixOnlyFact]`, a `FactAttribute` subclass that sets `Skip` on Windows to "These tests run the sh hook scripts, which need a Unix shell; Git for Windows' hook runner is not tested"):
- A temp repo sets `core.hooksPath` to the real `.githooks`, and has its own test hash file.
- A temp `dotnet` shim comes first on PATH. It checks the `--project` path it gets and runs the already-built `LeakCheck.dll` with the real dotnet, so no test builds the project.
- Cases: commit-msg blocks a trailer and a name and passes a clean message; `git commit -v` with a staged file holding the generated line passes (proves the scissors cut). pre-push, against a bare temp origin: blocks a new branch holding a trailer commit, passes a clean one, scans from the remote's commit on an existing branch, and skips a deleted branch. With `dotnet` off PATH, it prints the message and exits non-zero.

While running the step 11 mutations, S8 showed that `AnAllowListedJoinedFormLeavesTheSpacedNameFlagged` didn't test what its name says: its allowed name was one word, which the allow-list already removes as written. On the owner's request it now uses a two-word allowed name (`Ossi Vanethrum`, whose words joined equal the hashed name's joined form). It was shown failing under S8 and passing after the revert.

As built in step 13, the script tests live in `GitHookScriptTests.cs`, with a helper, `HookScripts.cs`. The helper finds the real repo root, the real `dotnet` and the built `LeakCheck.dll`. It writes the `dotnet` stand-in, and it sets the temp repo's `core.hooksPath` only after the repo's setup commits and first push. The two "dotnet not found" cases run the script directly with `sh` and a PATH holding no dotnet, because through `git commit` the pre-commit hook would fail first with its own message. The new hooks are active in this repo as soon as they're written (`core.hooksPath` is `.githooks`). No commit or push happens before step 26.

Helper fix (step 13, approved by the owner): `PrePushSaysWhenDotnetIsMissing` failed once in a full run, with "Broken pipe" from the helper's write to the script's standard input. Without dotnet, pre-push correctly stops before reading its input, and under load it sometimes exited before the helper wrote. The helper now catches that IOException only if the script has exited (it waits up to 10 seconds to see the exit), and rethrows it otherwise. The test's assertions are unchanged. This only affects the scripts run directly with `sh`. In the other pre-push tests, git writes the hook's input, not the helper, and each test checks the push's exit code and output.

No existing test is deleted or loosened. The edits to existing tests are decision 2, and (approved while building step 11) three version-1 headers in `HashFileTests.cs` rewritten as version 2, so each case still tests what it was written for once version 1 is removed: zero hashes (`hash-count: 0`), a missing max-words line, and a count mismatch (`hash-count: 5` with one hash). Their assertions are unchanged.

## Order of work (the task prompt's steps 7–28, with these notes)

- **Every LeakCheck edit must build on its own** (hooks block every call otherwise). Add new members beside old ones, switch callers in one whole-file write, then remove the old member. No parallel LeakCheck edits.
- **9**: allow-list, then `dotnet build` and `dotnet test`.
- **10**: the version-2 writer, the reader for both versions, and tests. Until step 11 the matcher looks up joined hashes like name hashes, so a capitalized joined form is caught. Then the owner runs, in a second Terminal, from the repo root:
  `dotnet run --project tools/LeakCheck -- build-hashes --names <your names file> --allow tools/LeakCheck/allow-list.txt --out tools/LeakCheck/nonsrd-names.sha256`
  After "hashes built", I read only the header lines (`grep '^#'`) and run canary, which must exit 0. (Changed while building: canary keeps its single spaced form in step 10. With three forms it would fail there, because the step-10 matcher can't catch the lowercase joined form, and the existing canary test would fail with it.)
- **11**: pass 2, joined matching in any case, and the three-form canary; then version 1 is removed. The step-10 test "a version-1 hash file still loads" becomes "a version-1 hash file is a tool error whose message says to rebuild the hashes", shown failing before the change and passing after it.
- **12–14**: as listed.
- **16**: scan tree covers main's files only. New files are scanned at step 24's `git add -A` (scan staged) and by the hooks at step 26.
- **17**: `scan range --all HEAD`. Expected: two authorship findings, in commits 3a9bacf and 8e346b2 (known). Any name finding, or any other authorship finding, stops work. Pull request descriptions go to the scratchpad, never the repo.
- **18**: rewrite the memory file and its MEMORY.md line with the owner's text.
- **19**: `echo '{"tool_name":"Bash","tool_input":{"command":"git status"}}' | time dotnet run --project tools/LeakCheck -- --repo . hook shell`.
- **22**: (d) uses the Monitor tool. If it weren't blocked it would really copy the file, so the target is a scratch name, deleted at once and reported. (e) needs a Read of the scratch notebook before NotebookEdit.
- **27**: the pull request body names the authorship rule in words. It never quotes the trailer or the generated line, which hook shell would block.

Sample commit message, exactly as written (one line, no body, no trailers):
```
Add guard follow-ups: joined names, message and push checks, global-state test (task 04)
```

Packages: **none**. NetArchTest.Rules and ArchUnitNET were researched only.

## Risks

- **A broken LeakCheck build locks Claude out** (task 03). Mitigation: the build-on-its-own edit order above.
- **More false positives from pass 2**, for example a capitalized piece of an identifier that equals a one-word name. The allow-list or rewording fixes them, as before.
- **CI changes without a ci.yml edit.** The existing scan range step now also fails on authorship lines in new commits, and canary needs the version-2 file. Both are intended. The full-history trailers in 3a9bacf and 8e346b2 never enter CI's range.
- **The joined marker shows which hashes come from multi-word names.** That reveals only a count, never a name.
- **Hooks are local** and can be bypassed with `--no-verify`. CI's scan range stays the backstop.
- **pre-push runs `dotnet run` once per pushed ref.** That's slower for multi-branch pushes, and fine for one branch.
- **Pass 2 doubles the hashing per scan.** Step 19 times only the no-scan path.
- **A hand-typed scissors line can hide a trailer from commit-msg.** `scan message` cuts at any scissors line, so `git commit -m` with a typed `# ------------------------ >8 ------------------------` line followed by a trailer passes the commit-msg hook. pre-push, CI's scan range and hook shell don't cut, so they still catch it.
- A whole-file rewrite turned NameNormalizer.cs's four Unicode escapes into literal characters. The step 23 review caught it; I restored them with a one-line perl substitution run outside Claude Code, checked by a non-ASCII grep (0) and git diff main. Prefer small edits to guard files.

## Options not taken

- **Two sections in the hash file** instead of a `joined` tag: the same information, and harder to validate line by line.
- **Copying the LeakCheck project into each script test's temp repo:** each test would build it (slow), and it would share nothing with the real hook.
- **A script override variable for the LeakCheck path:** it adds a knob that could point the hooks at a dummy.
- **Notes printed on allowed hook calls:** that changes hook semantics, and Claude Code doesn't show them anyway.
- **NetArchTest.Rules or ArchUnitNET:** plain reflection does this job, and no package means no license question.
- **Widening the reflection test to every CampaignBuilder.* assembly** (decision 5).

## Unverified

- ~~Whether the commit-msg file still holds comment and scissors lines when the hook runs.~~ Answered in step 13: Git 2.54 on this Mac passes the -v diff to commit-msg, shown by H7. With LeakCheck's scissors cut turned off, `CommitMsgIgnoresTheDiffThatVerboseAdds` failed, so the cut is needed.
- **Monitor and NotebookEdit fields** come from tool schemas, not docs (decision 4).
- **What Avalonia's compiled XAML adds to GmApp** (static members?). Step 14 shows the owner.
- ~~Whether referencing GmApp (an Exe with Avalonia) from a test project builds warning-free~~ Verified in step 14: Architecture.Tests builds with 0 warnings under TreatWarningsAsErrors with both references.
- ~~Whether `LeakCheck.dll` in the test output runs with `dotnet exec`~~ Verified in step 13: the test output holds `LeakCheck.dll` with its `LeakCheck.runtimeconfig.json`, and the script tests run it as `dotnet LeakCheck.dll`.
- **How Git for Windows runs hooks:** no source found.
- Steps 1–20 ran on Claude Code 2.1.334; steps 21 onward on 2.1.335.

## NetArchTest.Rules and ArchUnitNET (research only)

| | NetArchTest.Rules | TngTech.ArchUnitNET (+ .xUnit) |
|---|---|---|
| License | MIT (GitHub sidebar; NuGet shows none) | Apache-2.0 |
| Latest release | 1.3.2, 2021-05-23 | 0.13.5, 2026-10-26 |
| Targets | netstandard2.0; net10.0 "computed" | netstandard2.0, net462; net10.0 "computed" |
| Upkeep | Last commit 2023-07-03; 22 open issues; no archive notice | Last commit 2026-11-27; about one release every one to two months; 19 open issues. The .xUnit package depends on xunit.assert ≥ 2.4.1; a separate xUnitV3 package exists |

Sources:
- https://www.nuget.org/packages/NetArchTest.Rules
- https://github.com/BenMorris/NetArchTest (also /releases and /commits)
- https://www.nuget.org/packages/TngTech.ArchUnitNET
- https://www.nuget.org/packages/TngTech.ArchUnitNET.xUnit
- https://github.com/TNG/ArchUnitNET (also /releases and /commits/main)

## Follow-ups (suggested, not in this PR)

From the review in step 23:

1. `ABadVersion2HashFileIsAToolError` checks only for 'the hash file', so its cases could pass on an unrelated error. Checking each case's own message would close that. It's a guard-path test file, so the change needs a session with CB_GUARD_EDITS.
2. pre-push scans a new branch, or a remote commit we don't have, from `origin/main`. If that ref is missing (a different remote name, or never fetched), `scan range` fails with a git error and the push is blocked (fail-safe), but the message doesn't say why.
3. The hash file's `name-count` is required but never compared with anything. The plan only asks for it to be present, so this guards nothing yet.

## Design doc updates (to make after merge)

- **1.5 enforcement map, "No global mutable state"**: active for Core and GmApp (pull request #3). The other CampaignBuilder.* assemblies are not covered yet (decision 5).
- **"Private data stays private"**: names joined or hyphenated are now matched (hash format 2). Commit messages and pushes are checked by local Git hooks.
- **"The owner is the only author"**: from Gap to Active. The authorship rule runs in commit-msg, pre-push, hook shell and CI's scan range.
- **1.7 Tasks**:
  - Tick "Ask the SRD project…" (confirmed: SRD 5.1 pp.132, 136, 146, 254; 03-guards.md stays as it is).
  - Tick "Add the no-global-mutable-state reflection test".
  - Tick "Check NetArchTest.Rules' license…" (research recorded; neither added).
  - Mark the follow-ups item partly done: parallel builds and PowerShell remain.
  - Tick "Consider a CI check that fails on a Co-Authored-By trailer" (scan range in CI now does it).
- **The 1.7 leak-check item**: Feywild, Plane of Faerie and Shadowfell are back on the allow-list.

## Verification

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test`.
- `dotnet format --verify-no-changes`.
- Each new test shown failing when its check is removed, then passing.
- canary exits 0; scan tree is clean.
- Step 17's one-time scans.
- The hook timing.
- The six live blocks in step 22.
- The reviewer subagent.
- The pre-commit, commit-msg and pre-push hooks, and hook shell, passing on the real commit and push.
- The three CI checks on the pull request.
