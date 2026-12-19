using ValleyCompanion;
using Tile = (int X, int Y);

static Tile Offset(Tile t, int dx, int dy) => (t.X + dx, t.Y + dy);

// Uppercase letters are chests, * is a machine, . is empty or excluded.
// Expected strings list groups in output order with a + for machine connections.
static void Example(string[] map, string expected)
{
    var chests = new Dictionary<Tile, char>();
    var machines = new HashSet<Tile>();
    for (int y = 0; y < map.Length; y++)
    for (int x = 0; x < map[y].Length; x++)
    {
        char c = map[y][x];
        if (c == '*') machines.Add((x, y));
        else if (c != '.') chests.Add((x, y), c);
    }
    var groups = ChestNetworks.Find(chests, machines, Offset);
    var actual = string.Join(" ", groups.Select(g => string.Concat(g.Chests) + (g.HasMachine ? "+" : "")));
    if (actual != expected)
        throw new Exception($"Map {string.Join("/", map)} gave '{actual}', expected '{expected}'.");
}

Example(["***"], "");
Example(["A.", ".*"], "A");
Example(["A**B.C*D"], "AB+ CD+");
Example(["A*.*B", "..C.."], "A+ B+ C");
Example(["ABC", "DEF", "GHI"], "ABDCEGFHI");
Example([".A.", "B*C", ".D."], "ACBD+");
Example(["AB*", "C.D", "E*F"], "ABCEDF+");
Console.WriteLine("PASS 7 examples including deterministic group and chest order.");

// Independent oracle: union occupied tiles across horizontal and vertical edges.
// Each component is identified by a bit mask of its chest positions.
const int side = 3, cells = side * side, layouts = 1 << (2 * cells);
var positions = new Dictionary<Tile, int>();
var devices = new HashSet<Tile>();
var parent = new int[cells];
var masks = new int[cells];
var powered = new bool[cells];
int Root(int i)
{
    while (parent[i] != i) i = parent[i];
    return i;
}

for (int layout = 0; layout < layouts; layout++)
{
    positions.Clear();
    devices.Clear();
    Array.Clear(masks);
    Array.Clear(powered);
    for (int i = 0; i < cells; i++)
    {
        int kind = (layout >> (2 * i)) & 3;
        Tile t = (i % side, i / side);
        if ((kind & 1) != 0) positions.Add(t, i);
        if ((kind & 2) != 0) devices.Add(t);
        parent[i] = kind == 0 ? -1 : i;
        if (kind == 0) continue;
        if (t.X > 0 && parent[i - 1] >= 0) parent[Root(i - 1)] = i;
        if (t.Y > 0 && parent[i - side] >= 0) parent[Root(i - side)] = i;
    }
    foreach (int i in positions.Values) masks[Root(i)] |= 1 << i;
    foreach (var t in devices) powered[Root(t.Y * side + t.X)] = true;

    foreach (var (group, connected) in ChestNetworks.Find(positions, devices, Offset))
    {
        if (group.Count == 0) throw new Exception($"Empty group in layout {layout}.");
        int root = Root(group[0]);
        int remaining = masks[root];
        foreach (int i in group)
        {
            if ((remaining & (1 << i)) == 0)
                throw new Exception($"Duplicate or misplaced chest {i} in layout {layout}.");
            remaining &= ~(1 << i);
        }
        if (remaining != 0 || powered[root] != connected)
            throw new Exception($"Incomplete group or wrong machine status in layout {layout}.");
        masks[root] = 0;
    }
    if (Array.Exists(masks, mask => mask != 0))
        throw new Exception($"Missing group in layout {layout}.");
}
Console.WriteLine($"PASS all {layouts} layouts of a 3x3 grid against the union-find model.");
