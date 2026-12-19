/* A browser model of ChestNetworks.Find. Dots are empty, C is a chest, * is a machine.
   Each entry in the result describes one four-way component containing a chest. */
function findGroups(rows) {
  const w = rows[0].length, cells = rows.join(''), seen = new Set(), groups = [];
  for (let first = 0; first < cells.length; first++) {
    if (cells[first] !== 'C' || seen.has(first)) continue;
    const tiles = [first], chests = [], machines = [];
    seen.add(first);
    for (let i = 0; i < tiles.length; i++) {
      const t = tiles[i];
      (cells[t] === 'C' ? chests : machines).push(t);
      const col = t % w;
      for (const n of [col + 1 < w ? t+1 : -1, col > 0 ? t-1 : -1, t+w, t-w]) {
        if ((cells[n] === 'C' || cells[n] === '*') && !seen.has(n)) {
          tiles.push(n);
          seen.add(n);
        }
      }
    }
    groups.push({tiles, chests, machines});
  }
  return groups;
}
if (typeof module !== 'undefined') module.exports = findGroups;
