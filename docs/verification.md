# Verification notes

## Installable preview 1.8.0-beta.1

On Windows, the Release build compiled with no errors or warnings. The installable ZIP passed the archive checker and contains only the mod DLL, manifest, license and installation notes.

A local check loaded the DLL directly from that ZIP and constructed its settings object. Shared storage was on, conveniences and all 16 Auto-prefixed switches were off. Normalizing the defaults left all 73 properties unchanged. These checks cover the shipped defaults. Existing configurations may override them.

The [browser map](https://notthebuddy.github.io/ValleyCompanion/) models the grouping step using JavaScript. The demo covers empty cells, chests and machines. It does not simulate inventory transfers, locks or other mods. Run `node tests/browser-map.cjs` to check the sample cases with Node.js 18 or newer.

In-game verification of this preview is outstanding. Try the browse-only check in [the install guide](../INSTALL.txt) first. For the advanced checks below, use a copy of a single-player save and opt in only to the features being tested.

## Source release 1.7.1

The mod built in Release mode on Windows with .NET SDK 8.0.426 against the local game and SMAPI installation. The compiler reported zero errors and zero warnings. The release changes how the storage traversal is organized. A full in-game run of this version remains outstanding.

| Check | Result | What it establishes |
| --- | --- | --- |
| [Seven named layouts](../tests/Program.cs) | Passed | Separate lines, gaps, diagonals, empty maps and traversal order |
| [All 3×3 layouts](../tests/README.md) | 262,144 passed | Chest membership and machine flags agree with an independent union-find calculation |
| [Python archive checks](../tools/test_check_mod_zip.py) | 14 passed | Examples cover manifests, missing files, case mismatches, duplicate IDs, dependency warnings, path handling and exit codes |

The grid has nine cells and four possible states per cell. Each is empty, a chest, a machine or both. This yields 4⁹ layouts. Only the seven examples assert the exact traversal order. The exhaustive test checks membership and connectivity. It cannot establish that every in-game object was classified correctly.

The release checker was also run locally against nine historical mod-pack ZIPs. Each contained 12 manifests. Across 108 manifest reads the checker reported zero errors and 42 warnings about bundled dependencies. Those warnings flag redistribution questions for a maintainer to review. The archives share mods across versions. These are repeated test inputs, with no implication of independent users, deployments or adoption by the other projects. The archives contain third-party software and are excluded from this repository.

## Development history before publication

The first public source release follows nine local source snapshots. The version numbers below describe development history. The earlier snapshots were not published as GitHub releases.

| Local version | Main change |
| --- | --- |
| 1.0.0 | Daily reports, configuration and planner |
| 1.1.0 | Bundle automation and activity records |
| 1.2.0 | Shared storage and daily care |
| 1.3.0 | Fishing, shipping and exploration |
| 1.3.1 | Mine exit indicators |
| 1.4.0 | Shared supplies and remote shops |
| 1.5.0 | Machine processing and chest organization |
| 1.6.0 | Combat and cavern support |
| 1.7.0 | Museum desk and farm journal |

The 1.7.0 development log records checks on an isolated farm copy for full backpacks, partial transfers, protected storage, duplicate donations and overnight sale totals. It also records 3,600 comparisons of the mine exit predictor with in-game behavior. Those checks apply to the older build. The original local logs contain private paths and the saved game is excluded.

## In-game checks for a new build

Use an isolated copy of a single-player farm, and disable unrelated automation while testing each feature. Record game, SMAPI and mod versions alongside any observed difference.

1. Put two chests next to a machine and a second line beyond a gap. Sort them. Check that each line retains its supplies, including item quality and quantity.
2. Mark the middle chest of a line with `Keep:`. Verify the sorter leaves it alone and does not route other items across it.
3. Withdraw into a nearly full backpack. Compare the number removed from the chest with the number accepted by the backpack.
4. Open a journal sale suggestion, reduce the available quantity and approve the suggestion. Check the bin and remaining inventory. Repeat the click and check that the item total is conserved.
5. Try an item needed for a bundle and a first museum specimen. Verify the journal protects both. Compare the overnight result with the items actually shipped.
