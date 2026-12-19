# Chest network checks

Run this command from the repository root with the .NET 8 SDK.

```sh
dotnet run --project tests/ChestNetworks.Tests.csproj -c Release
```

The console project compiles the [same traversal](../ValleyCompanion/ChestNetworks.cs)
as the mod. It needs no game installation, save file, SMAPI or external packages.
A failed check exits with a nonzero status and identifies the map or layout number.

Seven examples check group boundaries and order. For example, in `A**B.C*D`
the machines connect chests A and B, while the gap keeps C and D on a separate
line. Diagonal neighbors stay separate. The order matters because a sorter
can choose the first available chest.

An independent union-find model checks all 262,144 possible 3×3 layouts.
Each tile can be empty, a chest, a machine or both. The model checks whether
each chest appears exactly once, in the correct group, with the correct
machine flag. To reproduce a failed layout, read its number as two bits per
tile from the least significant pair, moving across each row from top left.
The low bit marks a chest and the high bit marks a machine.

To reuse the traversal in another project, include `ChestNetworks.cs` and
preserve the [MIT license](../LICENSE). Call `ChestNetworks.Find` once per
map with a dictionary of eligible chests, a set of machine positions and
a coordinate offset function. Omit blocked tiles from both collections.
See [Program.cs](Program.cs) for a tuple-based example. In-game filtering,
item movement and save persistence require separate integration checks.
