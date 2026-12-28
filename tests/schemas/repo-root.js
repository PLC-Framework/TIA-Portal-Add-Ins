const fs = require("fs");
const path = require("path");

// Found by the solution file rather than by counting folders up from here, so that moving a
// test does not break it: they have already moved twice.
module.exports = function repoRoot(from) {
    let dir = from;

    for (;;) {
        if (fs.existsSync(path.join(dir, "TIA-Portal-Add-Ins.slnx"))) return dir;

        const parent = path.dirname(dir);
        if (parent === dir) throw new Error("TIA-Portal-Add-Ins.slnx not found above " + from);

        dir = parent;
    }
};
