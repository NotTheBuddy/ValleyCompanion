const assert = require("node:assert/strict");
const group = require("../docs/networks.js");
function check(rows, expected) {
  assert.deepEqual(group(rows).map(g => [g.chests, g.machines.length]), expected, rows.join("/"));
}
check(["***"], []);
check(["C.", ".*"], [[[0],0]]);
check(["C**C.C*C"], [[[0,3],2], [[5,7],1]]);
check(["..C", "C.."], [[[2],0], [[3],0]]);
check(["CCC","CCC","CCC"], [[[0,1,3,2,4,6,5,7,8],0]]);
check([".......","C*C.C*C","..*...*","C.C...C"], [[[7,9,23],2], [[11,13,27],2], [[21],0]]);
check([".......","C*CCC*C","..*...*","C.C...C"], [[[7,9,10,11,23,13,27],4], [[21],0]]);
console.log("PASS 7 storage map examples");
