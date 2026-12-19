using System;
using System.Collections.Generic;

namespace ValleyCompanion;

/// <summary>Partitions storage for one map without reading or moving any items.</summary>
internal static class ChestNetworks
{
    // Preserve traversal order because the sorter uses the first available chest.
    private static readonly (int X, int Y)[] Steps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    /// <summary>
    /// Start at each unvisited chest in input order. Travel through chests and
    /// machines, returning only chests in breadth-first order. Exclude private
    /// and blocked tiles from both inputs. Use default tile equality throughout.
    /// </summary>
    internal static IEnumerable<(List<TChest> Chests, bool HasMachine)> Find<TTile, TChest>(
        IReadOnlyDictionary<TTile, TChest> chests,
        IReadOnlySet<TTile> machines,
        Func<TTile, int, int, TTile> offset) where TTile : notnull
    {
        var seen = new HashSet<TTile>();
        foreach (var origin in chests.Keys)
        {
            if (!seen.Add(origin)) continue;
            var group = new List<TChest>();
            var queue = new Queue<TTile>();
            bool connected = false;
            queue.Enqueue(origin);
            while (queue.TryDequeue(out var tile))
            {
                if (chests.TryGetValue(tile, out var chest)) group.Add(chest);
                if (machines.Contains(tile)) connected = true;
                foreach (var (dx, dy) in Steps)
                {
                    var next = offset(tile, dx, dy);
                    if ((chests.ContainsKey(next) || machines.Contains(next)) && seen.Add(next))
                        queue.Enqueue(next);
                }
            }
            yield return (group, connected);
        }
    }
}
