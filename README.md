# Game Master Campaign Builder (working title)

A free, open-source desktop app for Windows, macOS and Linux that helps game masters plan, run and record tabletop campaigns: adventures and encounters, maps, session notes and a record of how the world changes. Compatible with fifth edition.

**Status:** early setup. There is nothing to install yet.

## Setup

After cloning, run this once in the repository folder:

```
git config core.hooksPath .githooks
```

It turns on the leak check, which runs before each commit and push, checks commit messages, and blocks text that must not be published.

## How this project is built

The code is written by an LLM, Claude Code, from specs and plans I approve. I review and approve every change, and I am the project's only author. The tests and guards exist partly for that reason. Early commits carry a co-author line that the tool added by default.

## License

Apache License 2.0. See LICENSE and NOTICE.
