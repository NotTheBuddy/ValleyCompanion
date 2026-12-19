# Valley Companion

**Search your chests with B. Check what still needs doing with F6.** Valley Companion is a single-player Stardew Valley mod for SMAPI. On a fresh install you can browse eligible chests and inspect your daily checklist with automatic chores and inventory transfers off.

[Download the Windows beta ZIP](https://github.com/NotTheBuddy/ValleyCompanion/releases/download/v1.8.0-beta.1/ValleyCompanion-1.8.0-beta.1.zip) · [Try the interactive storage map](https://notthebuddy.github.io/ValleyCompanion/) · [Report a problem](https://github.com/NotTheBuddy/ValleyCompanion/issues/new?template=bug.yml)

## Install the preview

Target versions are Stardew Valley 1.6.15 and [SMAPI 4.5.2](https://smapi.io/) on Windows. **Use a single-player test farm or a copy of your save.** In-game validation of this preview is pending. Back up your save before testing.

1. Close the game. If updating, move the previous ValleyCompanion directory outside Mods. An existing config can re-enable automation.
2. Extract the folder from the [installable ZIP](https://github.com/NotTheBuddy/ValleyCompanion/releases/tag/v1.8.0-beta.1) inside Mods. You should see `Mods/ValleyCompanion/manifest.json` and `Mods/ValleyCompanion/ValleyCompanion.dll`.
3. Start through SMAPI. Store an item in an ordinary chest. Press **B**, search by name and hover over the result to check its location. A fresh install should show **BROWSE ONLY**. Let us know if the location or stack count differs.

| Key | First-run behavior |
| --- | --- |
| B | Search and filter shared storage in single player |
| F6 | View crops, people, bundles and other daily reports |
| F5 | Toggle the on-screen checklist |
| F7 | Open settings with Generic Mod Config Menu installed |

To allow transfers and organization, enable conveniences in settings. With no settings mod, quit and edit `Enabled` in the generated `config.json`. Review the [other settings](ValleyCompanion/ModConfig.cs) first. Automation can move items, process goods, donate or sell supplies. To uninstall, close the game and remove the ValleyCompanion directory. Changes already saved will remain.

## Help improve the project

Two [starter tasks](https://github.com/NotTheBuddy/ValleyCompanion/contribute) need no game installation. You can also send a layout link from the [interactive map](https://notthebuddy.github.io/ValleyCompanion/) in a bug report. See [contribution instructions](CONTRIBUTING.md).

- [Python](https://github.com/NotTheBuddy/ValleyCompanion/issues/1) — help a mod author find a misplaced DLL.
- [C#](https://github.com/NotTheBuddy/ValleyCompanion/issues/2) — show a failing layout as a 3×3 diagram.
- [Use the ZIP checker](tools/README.md) or [reuse the storage traversal](tests/README.md) in your own project.

## What happens when a chest touches a machine?

Imagine a row of chests and machines laid out like this.

~~~text
A * * B . C * D
~~~

The sorter keeps chests A and B together and chests C and D together. The gap separates the two production lines. A chest outside any machine network can share category storage with other loose chests across locations.

[SmartStorage](ValleyCompanion/SmartStorage.cs) checks locks and excludes refrigerators, reserved chests and special containers before routing. When Automate is installed but its machine API is unavailable, the sorter pauses. [ChestNetworks](ValleyCompanion/ChestNetworks.cs) computes the groups without touching inventory. That separation lets a developer test the grouping rules with plain coordinates.

[FarmJournal](ValleyCompanion/FarmJournal.cs) checks available stock again when a player approves a suggested sale. A suggestion shrinks if the player has already moved or used some of the stock. The journal also checks outstanding bundles, museum donations and item delivery quests.

## Build from source

To compile from a checkout, install .NET SDK 8, the game and SMAPI. Substitute your game directory in the following command. The first build restores ModBuildConfig from NuGet.

~~~powershell
dotnet build ValleyCompanion/ValleyCompanion.csproj -c Release "-p:GamePath=C:\Games\Stardew Valley"
~~~

Copy `ValleyCompanion/bin/Release/net6.0/ValleyCompanion.dll` and `ValleyCompanion/manifest.json` to a folder called ValleyCompanion under Mods. The project disables automatic deployment.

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

## Credits and license

[MIT](LICENSE). The project uses SMAPI and Pathoschild's ModBuildConfig. Optional integrations include Automate, Chests Anywhere, Generic Mod Config Menu and Better Crafting. Obtain those mods separately from their authors. Game files and third-party mod binaries are excluded.

This is an independent community project. Development and release preparation used AI assistance. See the [verification notes](docs/verification.md) for the distinction between local development results and checks reproducible from this repository.
