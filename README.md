# Game Master Campaign Builder (working title)

Game Master Campaign Builder is an open-source desktop app for game masters running fifth edition campaigns. macOS is the supported system: it is hand-tested and the source of releases. Windows and Linux builds are experimental: they are built and tested in CI on every change but are not hand-tested by the project. Reports and help from people on those systems are welcome.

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
