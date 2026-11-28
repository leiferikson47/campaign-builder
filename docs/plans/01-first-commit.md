# Task 01: the public repo's first commit (guards only)

## Context

The GitHub repository `leiferikson47/campaign-builder` becomes public with its first push, and Git history is permanent. So the first commit holds only the guards: the readme, the license, the notice, the ignore rules and the instructions for Claude Code. No code and no data. A local-only notes file (`CLAUDE.local.md`) is created but never committed; the `.gitignore` keeps it out.

Pre-flight:
1. Design doc section: repository setup (task 01 of the build order).
2. Boundaries touched: private data (the `.gitignore` private section and the never-committed local notes file).
3. Unverified: the exact contents of the `dotnet new gitignore` template (seen only after it runs); that the CLAUDE.md core matches the master instructions doc (not read in this task).
4. Check: none yet as an automated check (flagged gap: the never-commit rules will need a CI step later). For this commit the checks are manual: the staged list and `git check-ignore`.

## Already checked (read-only, before this plan)

- Step 1: the folder `~/Projects/campaign-builder` is completely empty (`ls -la` shows only `.` and `..`; `find` shows only `.`). Not even a `.claude` folder.
- Step 2, all passed:
  - Git 2.54.0; .NET SDK 10.0.402.
  - `gh auth status`: logged in as `leiferikson47`, HTTPS, scope includes `repo`.
  - `git config user.email` ends in `@users.noreply.github.com`.
  - `gh repo view`: `campaign-builder`, visibility PUBLIC, `isEmpty: true`, no default branch yet.
- The folder is not a Git repository yet.

## Steps after approval

3. `git init -b main` (creates the hidden `.git` folder that holds the history; `main` is the branch name).
4. Write `README.md`, `NOTICE`, `CLAUDE.md` and `CLAUDE.local.md` with exactly the owner-supplied text, marker lines left out, each ending with one newline.
5. LICENSE: download `https://www.apache.org/licenses/LICENSE-2.0.txt` with `curl -fsSL` into a new empty folder in the session scratchpad, check its first lines read "Apache License / Version 2.0, January 2004" and it has about 202 lines, then copy it unchanged to `LICENSE`. Report its SHA-256 fingerprint.
6. `.gitignore`: run `dotnet new gitignore`, then append the owner's private section exactly (it starts with a blank line). Check that the template's rules don't ignore any of the six files (step 8 proves this).
7. Write this plan, as approved, to `docs/plans/01-first-commit.md`. It contains no private content (no private folder paths, no email address).
8. `git add -A`, then `git status --short`. The staged list must be exactly: `.gitignore`, `CLAUDE.md`, `LICENSE`, `NOTICE`, `README.md`, `docs/plans/01-first-commit.md`. Then `git check-ignore -v CLAUDE.local.md` must print the matching `.gitignore` line. If either differs: stop and show the owner.
9. Show `git diff --cached --stat` and **wait for the owner's OK**.
10. After the OK only:
    - `git commit -m "Initial commit: README, license, notice, gitignore and CLAUDE.md"` (with the Claude co-author line, unless the owner says to leave it out)
    - `git remote add origin https://github.com/leiferikson47/campaign-builder.git`
    - `git push -u origin main`
11. Report every command with its output, what was checked and what remains unverified.

## Files

- Committed: `README.md`, `LICENSE`, `NOTICE`, `.gitignore`, `CLAUDE.md`, `docs/plans/01-first-commit.md`
- Created, never committed: `CLAUDE.local.md`

## Verification

- Staged list is exactly the six files (step 8).
- `git check-ignore -v CLAUDE.local.md` prints a `.gitignore` match (step 8).
- After the push: `gh repo view leiferikson47/campaign-builder` shows `main` as the default branch, and `git ls-tree -r --name-only HEAD` lists exactly the six files.

## Open questions (defaults proposed)

1. Commit message attribution: add the line `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` under your message? Default: yes. Reply "no" to keep the message exactly as written.
2. The CLAUDE.md core says it is pasted from the master instructions doc. Should I read that doc and compare before committing? Default: no, it's outside this task; do it as a follow-up check.

## Design document updates

- Record task 01 done: public repo created with guards only (README, Apache-2.0 LICENSE, NOTICE, .gitignore with the private section, CLAUDE.md).
- Enforcement map gap: the never-commit rules are enforced only by `.gitignore` for now; a CI check is still needed.
