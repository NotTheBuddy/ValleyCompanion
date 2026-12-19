# Contributing to Valley Companion

A small example that reproduces a problem is useful even if you never write code.

## Report a preview bug

[Search existing issues](https://github.com/NotTheBuddy/ValleyCompanion/issues) first. If the problem is new, [open a bug report](https://github.com/NotTheBuddy/ValleyCompanion/issues/new?template=bug.yml).

Use a throwaway single-player farm or a copy of your save. Start with the smallest setup that shows the problem. Include the preview version, operating system, game and SMAPI versions, relevant settings and any other mods needed to reproduce it.

For example, a transfer report could read like this.

> Leave room for three pieces of wood in a chest. Try to deposit ten from the backpack. I expected seven to stay in the backpack. Only six remained. I saw this twice on a test farm.

For a sorting problem, sketch the layout. In `A**B.C*D`, letters are chests, stars are machines and the dot is an empty tile. Say which chests should share supplies and which actually did.

Reports are public. Remove names, account details and local paths from error excerpts. Keep save files, full logs, game files, DLLs and other people's mods out of reports and pull requests. For a ZIP problem, a short list of relative filenames and a made-up manifest usually suffice.

## Try a first code change

These two tasks run without Stardew Valley or SMAPI. Check the issue for its current status and acceptance criteria.

- [#1 · Suggest where a misplaced DLL was found](https://github.com/NotTheBuddy/ValleyCompanion/issues/1). Start in [the ZIP checker](tools/check_mod_zip.py) and use [the Python tests](tools/test_check_mod_zip.py) to create a tiny example archive.
- [#2 · Print the 3×3 map when a layout fails](https://github.com/NotTheBuddy/ValleyCompanion/issues/2). See the [layout encoding](tests/README.md) and [C# test program](tests/Program.cs).

Fork the repository, create a branch and run the relevant command from the repository root before and after your change.

| Area | Requirement | Command |
| --- | --- | --- |
| Archive checker | Python 3.10 or newer | `python -m unittest discover -s tools -v` |
| Chest grouping | .NET 8 SDK | `dotnet run --project tests/ChestNetworks.Tests.csproj -c Release` |

For gameplay changes, follow the [build guide](README.md) and choose a relevant [in-game check](docs/verification.md). Explain what you tested and what still needs a player to verify. A focused pull request with a reproducible example makes review easier.
