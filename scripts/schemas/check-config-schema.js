// Runs config.schema.json over the system template and a corpus of deliberately broken
// variants. Two assertions, and the second is the interesting one:
//
//   - every variant the schema SHOULD catch is rejected;
//   - every variant it CANNOT express is accepted - proving the documented limit rather
//     than trusting the prose. Those are exactly what Core's validators exist for.
//
// This exists because the contract is now stated three times: the tables of docs/index.html,
// Core's validators, and the schema. Add a type to a closed set in CodingStyleValidator.cs and the
// schema does not follow on its own - this is what turns that drift into a failing run.
//
// ajv is installed into .vnode\ at the repository root, which git ignores: this is a .NET
// solution and a versioned node_modules\ would be the only one, kept alive by a single test.
// From the root:
//
//     npm install --prefix .vnode ajv@8
//     set NODE_PATH=%CD%\.vnode\node_modules
//     node scripts\schemas\check-config-schema.js
//
// Newtonsoft.Json.Schema would have been the in-house choice - the repo already carries
// Newtonsoft.Json - and it is commercially licensed beyond 1000 validations an hour, which
// is a poor thing to bury in a test.
const fs = require("fs");
const path = require("path");
const Ajv = require("ajv");

// Found by the solution file rather than by counting folders up from here. This script has
// already moved once - scripts\ into scripts\schemas\ - and a hardcoded "..\.." breaks
// silently the next time, resolving to a folder that simply has no config.json in it.
function repoRoot(from) {
    let dir = from;

    for (;;) {
        if (fs.existsSync(path.join(dir, "TIA-Portal-Add-Ins.slnx"))) return dir;

        const parent = path.dirname(dir);
        if (parent === dir) throw new Error("TIA-Portal-Add-Ins.slnx not found above " + from);

        dir = parent;
    }
}

const repo = repoRoot(__dirname);
const schema = JSON.parse(fs.readFileSync(
    path.join(repo, "src/Satellite.ConfigEditor/Resources/config.schema.json"), "utf8"));

const ajv = new Ajv({ allErrors: true, strict: false });
const validate = ajv.compile(schema);

const clone = (o) => JSON.parse(JSON.stringify(o));

function set(doc, dotted, value) {
    const parts = dotted.split(".");
    let node = doc;
    for (let i = 0; i < parts.length - 1; i++) {
        const key = parts[i].match(/^\d+$/) ? Number(parts[i]) : parts[i];
        node = node[key];
    }
    const last = parts[parts.length - 1];
    node[last.match(/^\d+$/) ? Number(last) : last] = value;
    return doc;
}

function drop(doc, dotted) {
    const parts = dotted.split(".");
    let node = doc;
    for (let i = 0; i < parts.length - 1; i++) {
        const key = parts[i].match(/^\d+$/) ? Number(parts[i]) : parts[i];
        node = node[key];
    }
    delete node[parts[parts.length - 1]];
    return doc;
}

// --- the system template, which must be clean -------------------------------------------
let failures = 0;

// What every new configuration starts from, so it is held to the schema it ships beside.
const template = JSON.parse(fs.readFileSync(
    path.join(repo, "src/Satellite.ConfigEditor/Resources/config.template.json"), "utf8"));

const clean = validate(template);
console.log(`system template ${clean ? "valid" : "INVALID"}`);
if (!clean) {
    failures++;
    console.log(ajv.errorsText(validate.errors, { separator: "\n         " }));
}

// The template carries no repository, so the variants start from it with one of each source.
const base = Object.assign(clone(template), {
    coreRepo: {
        source: "github",
        apiUrl: "https://api.github.com/",
        owner: "PLC-Framework",
        repository: "code",
        branch: "main",
        token: "${CORE_REPO_TOKEN}",
        folder: "plc/s7-1x00/core",
        dependencyFile: "core.json"
    },
    templateRepo: {
        source: "local",
        repositoryPath: "C:/path/to/your/repository",
        folder: "plc/s7-1x00/template",
        dependencyFile: "template.json"
    }
});

// --- variants the schema must reject -----------------------------------------------------
const mustFail = {
    "version missing":                  (d) => drop(d, "version"),
    "version 1":                        (d) => set(d, "version", 1),
    "version 3":                        (d) => set(d, "version", 3),
    "version null":                     (d) => set(d, "version", null),
    "metadata missing":                 (d) => drop(d, "metadata"),
    "metadata.version without the v":   (d) => set(d, "metadata.version", "2.0"),
    "metadata.version, one component":  (d) => set(d, "metadata.version", "v2"),
    "metadata.version, three digits":   (d) => set(d, "metadata.version", "v100.0"),
    "source missing":                   (d) => drop(d, "coreRepo.source"),
    "source null":                      (d) => set(d, "coreRepo.source", null),
    "source an empty string":           (d) => set(d, "coreRepo.source", ""),
    "source wrong case":                (d) => set(d, "coreRepo.source", "GitHub"),
    "source outside the set":           (d) => set(d, "templateRepo.source", "gitlab"),
    "source remote, the former name":   (d) => set(d, "coreRepo.source", "remote"),
    "github: apiUrl not absolute":      (d) => set(d, "coreRepo.apiUrl", "api.github.com"),
    "github: apiUrl wrong scheme":      (d) => set(d, "coreRepo.apiUrl", "ftp://api.github.com/"),
    "github: apiUrl over plain http":   (d) => set(d, "coreRepo.apiUrl", "http://api.github.com/"),
    "github: apiUrl with a password":   (d) => set(d, "coreRepo.apiUrl", "https://user:password@api.github.com/"),
    "github: apiUrl with a query":      (d) => set(d, "coreRepo.apiUrl", "https://api.github.com/?key=value"),
    "github: apiUrl with a fragment":   (d) => set(d, "coreRepo.apiUrl", "https://api.github.com/#value"),
    "github: owner missing":            (d) => drop(d, "coreRepo.owner"),
    "github: repository null":          (d) => set(d, "coreRepo.repository", null),
    "github: branch empty":             (d) => set(d, "coreRepo.branch", ""),
    "github: branch only whitespace":   (d) => set(d, "coreRepo.branch", "   "),
    "local: repositoryPath missing":    (d) => drop(d, "templateRepo.repositoryPath"),
    "local: repositoryPath empty":      (d) => set(d, "templateRepo.repositoryPath", ""),
    "folder missing":                   (d) => drop(d, "coreRepo.folder"),
    "folder only whitespace":           (d) => set(d, "templateRepo.folder", "  "),
    "dependencyFile missing":           (d) => drop(d, "templateRepo.dependencyFile"),
    "dependencyFile empty":             (d) => set(d, "coreRepo.dependencyFile", ""),
    "hierarchy missing":                (d) => drop(d, "hierarchy"),
    "codingStyle missing":              (d) => drop(d, "codingStyle"),
    "hierarchy.blocks missing":         (d) => drop(d, "hierarchy.blocks"),
    "hierarchy.blocks not an array":    (d) => set(d, "hierarchy.blocks", {}),
    "group without a name":             (d) => drop(d, "hierarchy.blocks.0.name"),
    "group name empty":                 (d) => set(d, "hierarchy.blocks.0.name", ""),
    "softwareUnits missing a list":     (d) => set(d, "hierarchy.softwareUnits", { blocks: [], tagTables: [] }),
    "no catalogue at all":              (d) => drop(d, "codingStyle.objectRules"),
    "the catalogue under its former name": (d) => {
        d.codingStyle.rules = d.codingStyle.objectRules;
        return drop(d, "codingStyle.objectRules");
    },
    "rule without an id":               (d) => drop(d, "codingStyle.objectRules.0.id"),
    "rule without a regex":             (d) => drop(d, "codingStyle.objectRules.0.regex"),
    "block type outside the set":       (d) => set(d, "codingStyle.blocks.0.type", "DB"),
    "block type wrong case":            (d) => set(d, "codingStyle.blocks.0.type", "ob"),
    "type from another section":        (d) => set(d, "codingStyle.technologyObjects.0.type", "OB"),
    "implements empty":                 (d) => set(d, "codingStyle.blocks.0.implements", []),
    "implements missing":               (d) => drop(d, "codingStyle.blocks.0.implements"),
    "implements a string, not a list":  (d) => set(d, "codingStyle.blocks.0.implements", "naming"),
    "implements entry blank":           (d) => set(d, "codingStyle.blocks.0.implements", ["  "]),

    // The optional interface nested in a type. Its section names are spelled as TIA spells
    // them, like the five closed sets above, so "static" is as wrong as "OB" would be.
    "interface not an array":           (d) => iface(d, { type: "Static", implements: ["variable"] }),
    "interface section without a type": (d) => iface(d, [{ implements: ["variable"] }]),
    "interface type outside the set":   (d) => iface(d, [{ type: "Retain", implements: ["variable"] }]),
    "interface type wrong case":        (d) => iface(d, [{ type: "static", implements: ["variable"] }]),
    "interface implements missing":     (d) => iface(d, [{ type: "Static" }]),
    "interface implements empty":       (d) => iface(d, [{ type: "Static", implements: [] }]),
    "interface implements blank entry": (d) => iface(d, [{ type: "Static", implements: ["  "] }]),

    // An interface rule names something that lives inside an object, so it has nothing
    // inside it of its own. Expressible here, unlike most of what this pair of catalogues
    // makes possible, because it is a property that must simply not be there.
    "an interface rule declares an interface": (d) => {
        d.codingStyle.interfaceRules[0].interface =
            [{ type: "Static", implements: ["variable"] }];
        return d;
    }
};

/** Puts an interface on the first object rule, which is where an interface now lives. */
function iface(doc, value) {
    doc.codingStyle.objectRules[0].interface = value;
    return doc;
}

// --- variants it cannot express, and Core's validators own --------------------------------
const mustPass = {
    "implements names a rule that does not exist":
        (d) => set(d, "codingStyle.blocks.0.implements", ["no_such_rule"]),
    "two rules share an id":
        (d) => set(d, "codingStyle.objectRules.1.id", d.codingStyle.objectRules[0].id),
    "two sibling folders share a name":
        (d) => set(d, "hierarchy.blocks.1.name", d.hierarchy.blocks[0].name),
    "a regex that does not compile":
        (d) => set(d, "codingStyle.objectRules.0.regex", "["),

    // Same two limits as above, one level down: no cross-references, and uniqueItems
    // compares whole objects rather than the one field that has to be unique.
    "an interface implements a rule that does not exist":
        (d) => iface(d, [{ type: "Static", implements: ["no_such_rule"] }]),
    "the same interface section listed twice":
        (d) => iface(d, [{ type: "Static", implements: ["variable"] },
                         { type: "Static", implements: ["constant"] }]),

    // And the shape itself has to be accepted, or every case above would "pass" for the
    // wrong reason.
    "a well-formed interface":
        (d) => iface(d, [{ type: "Input", implements: ["variable"] },
                         { type: "Constant", implements: ["constant"] }]),

    "a tag table's two sections, which are different things":
        (d) => iface(d, [{ type: "Tag", implements: ["variable"] },
                         { type: "UserConstant", implements: ["constant"] }]),

    "an id used in both catalogues":
        (d) => set(d, "codingStyle.interfaceRules.0.id", d.codingStyle.objectRules[0].id),

    // No repository is no section. Core cannot tell an absent one from a null, so the schema
    // must not either, or it would underline a file Core loads without a word.
    "no repository at all":
        (d) => drop(drop(d, "coreRepo"), "templateRepo"),
    "a repository section that is null":
        (d) => set(d, "coreRepo", null),

    // The fields of the other source are kept and ignored, by Core and here alike.
    "github, with a repositoryPath left empty":
        (d) => set(d, "coreRepo.repositoryPath", ""),
    "local, with the github fields half-written":
        (d) => set(set(d, "templateRepo.owner", ""), "templateRepo.apiUrl", "api.github.com"),

    // No token is a public repository.
    "github with no token":
        (d) => drop(d, "coreRepo.token"),
    "github with an empty token":
        (d) => set(d, "coreRepo.token", "")
};

console.log("\n--- must be rejected ---");
for (const [name, mutate] of Object.entries(mustFail)) {
    const ok = validate(mutate(clone(base)));
    const where = ok ? "" : (validate.errors[0].instancePath || "/");
    console.log(`  ${ok ? "MISSED " : "caught "} ${name.padEnd(34)} ${where}`);
    if (ok) failures++;
}

console.log("\n--- beyond JSON Schema: must pass here, Core catches them ---");
for (const [name, mutate] of Object.entries(mustPass)) {
    const ok = validate(mutate(clone(base)));
    console.log(`  ${ok ? "passes " : "UNEXPECTEDLY REJECTED"} ${name}`);
    if (!ok) failures++;
}

console.log(`\n${failures === 0 ? "OK - every expectation held" : failures + " EXPECTATION(S) BROKEN"}`);
process.exit(failures === 0 ? 0 : 1);
