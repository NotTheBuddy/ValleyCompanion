# Valley Companion

A single-player [SMAPI](https://smapi.io/) mod that brings storage, museum donations, daily planning and shipping into one place. The source includes two small tools that other mod developers can use without a copy of the game.

| For | Start here |
| --- | --- |
| Players | [Build and install](#build-and-install) and [first run](#first-run) |
| Mod authors | [Find connected storage](tests/README.md) in C# or [check a mod ZIP](tools/README.md) with Python |
| Contributors | [Reproduce the checks](#run-the-checks) and [see what they cover](docs/verification.md) |

## What happens when a chest touches a machine?

Imagine a row of chests and machines laid out like this.

~~~text
A * * B . C * D
~~~

The sorter keeps chests A and B together and chests C and D together. The gap separates the two production lines. A chest outside any machine network can share category storage with other loose chests across locations.

[SmartStorage](ValleyCompanion/SmartStorage.cs) checks locks and excludes refrigerators, reserved chests and special containers before routing. When Automate is installed but its machine API is unavailable, the sorter pauses. [ChestNetworks](ValleyCompanion/ChestNetworks.cs) computes the groups without touching inventory. That separation lets a developer test the grouping rules with plain coordinates.

[FarmJournal](ValleyCompanion/FarmJournal.cs) checks available stock again when a player approves a suggested sale. A suggestion shrinks if the player has already moved or used some of the stock. The journal also checks outstanding bundles, museum donations and item delivery quests.

## Build and install

The source release targets Windows, Stardew Valley 1.6.15, SMAPI 4.5.2 and the .NET 8 SDK. The mod targets .NET 6 to match the game. The first build restores ModBuildConfig from NuGet.

1. Install the game, [SMAPI](https://smapi.io/) and a .NET 8 SDK. Download this repository and open a shell at its root.
2. Replace the example game directory with the folder containing the game and SMAPI.

~~~powershell
dotnet build ValleyCompanion/ValleyCompanion.csproj -c Release "-p:GamePath=C:\Games\Stardew Valley"
~~~

3. In the game's Mods directory, create a folder named ValleyCompanion. Copy these two files into it.

   - `ValleyCompanion/manifest.json`
   - `ValleyCompanion/bin/Release/net6.0/ValleyCompanion.dll`

4. Launch through SMAPI. Automatic deployment is disabled during the build. The GitHub source ZIP requires a build before installation.

## First run

**Back up your save and start with a copy.** Several features start enabled, including automatic chest sorting, processing, donations, shipping of selected surplus items and combat assists. These can move or consume items and change progression. In the title menu, configure the mod with Generic Mod Config Menu, or launch once, quit before loading a farm and edit the generated `config.json`. See [ModConfig.cs](ValleyCompanion/ModConfig.cs) for settings and defaults.

| Default key | Action |
| --- | --- |
| B | Search shared storage |
| I | Open the museum desk |
| V | Review shipping |
| F6 | Open the planner |
| F7 | Open settings |

Use the Chests Anywhere name prefixes `Keep:` or `Manual:` to exclude a chest from the sorter. This is a rule for the sorter. Other mods may use different rules.

## Run the checks

From the repository root, use .NET 8 and Python 3.10 or newer. These checks need no game, SMAPI, third-party Python libraries or save files.

~~~sh
dotnet run --project tests/ChestNetworks.Tests.csproj -c Release
python -m unittest discover -s tools -v
~~~

To inspect an installable SMAPI mod ZIP, run the following command. The checker reads the archive in place.

~~~sh
python tools/check_mod_zip.py --json path/to/mod.zip
~~~

## Contributing

For a routing problem, include a minimal tile map, expected groups and observed groups. For a packaging problem, include the relevant filenames, a small example manifest and the checker output. Remove private paths and identifying information. Please keep saves, game files and third-party mods out of issues and pull requests.

## Credits and license

[MIT](LICENSE). The project uses SMAPI and Pathoschild's ModBuildConfig. Optional integrations include Automate, Chests Anywhere, Generic Mod Config Menu and Better Crafting. Obtain those mods separately from their authors. Game files and third-party mod binaries are excluded.

This is an independent community project. Development and release preparation used AI assistance. See the [verification notes](docs/verification.md) for the distinction between local development results and checks reproducible from this repository.
