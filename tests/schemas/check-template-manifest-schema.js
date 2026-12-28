// Runs template-manifest.v1.schema.json over manifests of three kinds:
//
//   - good ones, which it accepts;
//   - broken ones it must reject;
//   - broken ones it CANNOT express, which it must accept - proving the documented limit rather
//     than trusting the prose. Those are the template engine's to refuse.
//
// How a number is written is beyond it too, and has no case here: JSON.parse reads 5.0 and 1e1 as
// 5 and 10, so nothing is left for a schema to see. The engine refuses both in an integer.
//
// ajv is installed as for check-config-schema.js, whose header has the commands. From the root:
//
//     set NODE_PATH=%CD%\.vnode\node_modules
//     node tests\schemas\check-template-manifest-schema.js
const fs = require("fs");
const path = require("path");
const Ajv = require("ajv");

const repoRoot = require("./repo-root");

const schema = JSON.parse(fs.readFileSync(
    path.join(repoRoot(__dirname), "docs/schemas/template-manifest.v1.schema.json"), "utf8"));

// Not strict: allowComments, allowTrailingCommas and errorMessage are VS Code's own.
const ajv = new Ajv({ allErrors: true, strict: false });
const validate = ajv.compile(schema);

// --- the manifests, each the smallest one with what its name says ---------------------------
const NAME = { name: "name", type: "string", min: 1, max: 24 };

const manifest = (sections) => Object.assign({ $schema: "s", version: 1 }, sections);
const variable = (keys) => manifest({ variables: [Object.assign({ name: "x" }, keys)] });
const tia = (...versions) => manifest({ tiaVersions: versions });
const tiaValue = (value) => tia({ version: "20", variables: [value] });
const types = (...entries) => manifest({ variables: [NAME], generatedTypes: entries });

const without = (key) => {
    const left = manifest({});
    delete left[key];
    return left;
};

const good = {
    "nothing but the format":              manifest({}),
    "every section, every type":           manifest({
        tiaVersions: [
            { version: "20", variables: [{ name: "supervisions", value: "3" }, { name: "beta", value: false }] },
            { version: "21.1", variables: [{ name: "supervisions", value: 4 }, { name: "beta", value: true }] }
        ],
        variables: [
            NAME,
            { name: "sensors", type: "list", min: 1, max: 10, values: ["occupied", "clear"] },
            { name: "logged", type: "boolean", default: true },
            { name: "steps", type: "integer", min: -5, max: 5, default: 0 },
            { name: "speed", type: "float", min: 0, max: 1.5, default: 0.5 },
            { name: "edition", type: "string", pattern: "^\\d+\\.\\d+$", default: "0.1" },
            { name: "mode", type: "enumeration", values: ["auto", "manual"] }
        ],
        generatedTypes: [
            { name: "settings", prefix: "", suffix: "Settings" },
            { name: "seq-link", suffix: "SeqLink" }
        ]
    }),
    "sections that are empty":             manifest({ tiaVersions: [], variables: [], generatedTypes: [] }),
    "sections that are null":              manifest({ tiaVersions: null, variables: null, generatedTypes: null }),
    "a list that starts empty":            variable({ type: "list", min: 1, max: 3 }),
    "a list with no values in it":         variable({ type: "list", min: 1, max: 3, values: [] }),
    "a number that starts empty":          variable({ type: "integer", min: 1, max: 3, default: null }),
    "a float written without decimals":    variable({ type: "float", min: 0, max: 10, default: 5 }),
    "a text that starts empty":            variable({ type: "string", min: 1, max: 3, default: "" }),
    "a pattern, and a min that is null":   variable({ type: "string", pattern: "a", min: null }),
    "limits, and a pattern that is null":  variable({ type: "string", pattern: null, min: 0, max: 9 }),
    "a pattern of a thousand characters":  variable({ type: "string", pattern: "a".repeat(1000) }),
    "an empty text to choose":             variable({ type: "enumeration", values: ["", "a"] }),
    "choices that differ in case":         variable({ type: "enumeration", values: ["a", "A"] }),
    "a name that only looks like Scriban's": variable({ name: "If", type: "boolean" }),
    "a TIA version with no values":        tia({ version: "20" }),
    "a type name with accents and spaces": types({ name: "año nuevo" })
};

const mustFail = {
    "not an object":                       [],
    "$schema missing":                     without("$schema"),
    "$schema blank":                       manifest({ $schema: "  " }),
    "$schema null":                        manifest({ $schema: null }),
    "version missing":                     without("version"),
    "version 2":                           manifest({ version: 2 }),
    "version in quotes":                   manifest({ version: "1" }),
    "a key nobody knows":                  manifest({ header: {} }),
    "variables not a list":                manifest({ variables: {} }),

    "variable not an object":              manifest({ variables: ["x"] }),
    "variable without a name":             manifest({ variables: [{ type: "boolean" }] }),
    "variable with an id, as before":      variable({ id: "x", type: "boolean" }),
    "variable without a type":             variable({}),
    "type under a former name":            variable({ type: "bool" }),
    "type wrong case":                     variable({ type: "List", min: 0, max: 1 }),
    "name starting with a digit":          variable({ name: "1x", type: "boolean" }),
    "name with a hyphen":                  variable({ name: "a-b", type: "boolean" }),
    "name with an accent":                 variable({ name: "año", type: "boolean" }),
    "name ending in a line feed":          variable({ name: "x\n", type: "boolean" }),
    "name the template uses":              variable({ name: "types", type: "boolean" }),
    "name the template uses, any case":    variable({ name: "Uid", type: "boolean" }),
    "name Scriban keeps":                  variable({ name: "if", type: "boolean" }),

    "list without a min":                  variable({ type: "list", max: 3 }),
    "list with a null max":                variable({ type: "list", min: 0, max: null }),
    "list with a negative min":            variable({ type: "list", min: -1, max: 3 }),
    "list with a fraction for a max":      variable({ type: "list", min: 0, max: 2.5 }),
    "list with a default":                 variable({ type: "list", min: 0, max: 3, default: [] }),
    "list of numbers":                     variable({ type: "list", min: 0, max: 3, values: [1] }),
    "boolean in quotes":                   variable({ type: "boolean", default: "true" }),
    "boolean with a min":                  variable({ type: "boolean", min: 0 }),
    "boolean with a null min":             variable({ type: "boolean", min: null }),
    "integer without a max":               variable({ type: "integer", min: 0 }),
    "integer with a fraction":             variable({ type: "integer", min: 0, max: 3, default: 1.5 }),
    "integer with an empty default":       variable({ type: "integer", min: 0, max: 3, default: "" }),
    "integer with a pattern":              variable({ type: "integer", min: 0, max: 3, pattern: "a" }),
    "float without a min":                 variable({ type: "float", max: 1 }),
    "float in quotes":                     variable({ type: "float", min: 0, max: 1, default: "0.5" }),
    "string with neither rule":            variable({ type: "string" }),
    "string with half a rule":             variable({ type: "string", min: 1 }),
    "string with both rules":              variable({ type: "string", min: 1, max: 3, pattern: "a" }),
    "string with a min and a pattern":     variable({ type: "string", min: 1, pattern: "a" }),
    "string with a negative min":          variable({ type: "string", min: -1, max: 3 }),
    "string with a fraction for a max":    variable({ type: "string", min: 0, max: 3.5 }),
    "string with a number for a default":  variable({ type: "string", min: 0, max: 3, default: 1 }),
    "string with an empty pattern":        variable({ type: "string", pattern: "" }),
    "string with a pattern not a text":    variable({ type: "string", pattern: 5 }),
    "string with too long a pattern":      variable({ type: "string", pattern: "a".repeat(1001) }),
    "string with values":                  variable({ type: "string", min: 0, max: 3, values: ["a"] }),
    "enumeration without values":          variable({ type: "enumeration" }),
    "enumeration with null values":        variable({ type: "enumeration", values: null }),
    "enumeration with none to choose":     variable({ type: "enumeration", values: [] }),
    "enumeration with one twice":          variable({ type: "enumeration", values: ["a", "b", "a"] }),
    "enumeration of numbers":              variable({ type: "enumeration", values: [1, 2] }),
    "enumeration with a default":          variable({ type: "enumeration", values: ["a"], default: "a" }),

    "TIA version missing":                 tia({ variables: [] }),
    "TIA version not in quotes":           tia({ version: 20 }),
    "TIA version with a leading zero":     tia({ version: "020" }),
    "TIA version ending in .0":            tia({ version: "21.0" }),
    "TIA version with a V":                tia({ version: "V20" }),
    "TIA version, a key nobody knows":     tia({ version: "20", values: [] }),
    "TIA value without a value":           tiaValue({ name: "x" }),
    "TIA value that is null":              tiaValue({ name: "x", value: null }),
    "TIA value that is a list":            tiaValue({ name: "x", value: [] }),
    "TIA value Scriban's name":            tiaValue({ name: "for", value: 1 }),
    "TIA value, a key nobody knows":       tiaValue({ name: "x", value: 1, type: "integer" }),

    "generated type without a name":       types({ suffix: "S" }),
    "generated type with a dot":           types({ name: "a.b" }),
    "generated type ending in a space":    types({ name: "a " }),
    "generated type Windows refuses":      types({ name: "a:b" }),
    "generated type, blank":               types({ name: " " }),
    "generated type, suffix a number":     types({ name: "a", suffix: 1 }),
    "generated type, sufix":               types({ name: "a", sufix: "S" }),
    "generated types and no variables":    manifest({ generatedTypes: [{ name: "a" }] }),
    "generated types and no name":         manifest({ variables: [{ name: "Name", type: "string", min: 0, max: 9 }], generatedTypes: [{ name: "a" }] }),
    "generated types, name not a string":  manifest({ variables: [{ name: "name", type: "boolean" }], generatedTypes: [{ name: "a" }] })
};

const beyond = {
    "two variables of one name":           manifest({ variables: [NAME, NAME] }),
    "two names that differ in case":       manifest({ variables: [NAME, Object.assign({}, NAME, { name: "Name" })] }),
    "a min above its max":                 variable({ type: "integer", min: 5, max: 1 }),
    "a number outside its limits":         variable({ type: "float", min: 0, max: 1, default: 1.5 }),
    "a number past what the engine holds": variable({ type: "float", min: 0, max: 1e100 }),
    "a number with too many decimals":     variable({ type: "float", min: 0, max: 1, default: 1e-29 }),
    "a text longer than its max":          variable({ type: "string", min: 0, max: 3, default: "four" }),
    "a list longer than its max":          variable({ type: "list", min: 0, max: 1, values: ["a", "b"] }),
    "a pattern that is not one":           variable({ type: "string", pattern: "[" }),
    "a text its pattern does not take":    variable({ type: "string", pattern: "\\d+", default: "v12" }),
    "a TIA version listed twice":          tia({ version: "20" }, { version: "20" }),
    "a TIA value set twice":               tia({ version: "20", variables: [{ name: "x", value: 1 }, { name: "x", value: 2 }] }),
    "a TIA value one version lacks":       tia({ version: "20", variables: [{ name: "x", value: 1 }] }, { version: "21" }),
    "a TIA value named as a variable":     manifest({ variables: [NAME], tiaVersions: [{ version: "20", variables: [{ name: "name", value: 1 }] }] }),
    "two generated types of one name":     types({ name: "a", suffix: "A" }, { name: "A", suffix: "B" }),
    "two generated types named alike":     types({ name: "a", suffix: "S" }, { name: "b", suffix: "S" })
};

let failures = 0;

console.log("--- must be accepted ---");
for (const [name, document] of Object.entries(good)) {
    const ok = validate(document);
    console.log(`  ${ok ? "accepts" : "WRONGLY REJECTED"} ${name}`);
    if (ok) continue;

    failures++;
    console.log(`         ${ajv.errorsText(validate.errors, { separator: "\n         " })}`);
}

console.log("\n--- must be rejected ---");
for (const [name, document] of Object.entries(mustFail)) {
    const ok = validate(document);
    const where = ok ? "" : (validate.errors[0].instancePath || "/");
    console.log(`  ${ok ? "MISSED " : "caught "} ${name.padEnd(36)} ${where}`);
    if (ok) failures++;
}

console.log("\n--- beyond JSON Schema: must pass here, the template engine catches them ---");
for (const [name, document] of Object.entries(beyond)) {
    const ok = validate(document);
    console.log(`  ${ok ? "passes " : "UNEXPECTEDLY REJECTED"} ${name}`);
    if (!ok) failures++;
}

console.log(`\n${failures === 0 ? "OK - every expectation held" : failures + " EXPECTATION(S) BROKEN"}`);
process.exit(failures === 0 ? 0 : 1);
