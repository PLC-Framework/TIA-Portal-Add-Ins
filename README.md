<h1 align="center">TIA Portal V20, V21, V21.1 Add-Ins and Satellite apps</h1>

<p align="center"> <img src="assets/Brand/favicon.svg" alt="PLC-Framework" width="140" height="140"> </p>

<p align="center"><b><a href="https://plc-framework.github.io/TIA-Portal-Add-Ins/">Documentation</a></b> · English · <a href="README.es.md">Español</a></p>

A <b>TIA Portal Add-In</b> that brings a project's folder structure and naming rules under one versioned configuration file, plus the <b>desktop apps it launches</b> from the TIA menu. Written against Siemens Openness for <b>TIA Portal V17–V20, V21 and V21.1</b>.

## What it does

Right-click the project, a PLC, a folder or a selection of blocks, and:

|  |  |
| --- | --- |
| **Config. Editor** | edits `.plc-framework\config.json` — the folder hierarchy and the naming rules — with validation while you type |
| **Create project hierarchy** | creates that folder tree inside the PLC, software units included |
| **Data block snapshot** | reads the selected data blocks over the CPU's own web server into one `.xlsx` per block |
| **Open project folder** | opens the folder the project lives in, where `.plc-framework\` and its exports and reports are |
| **Core updater** | compares the program with the core library it is built on, then downloads what is missing or out of date and moves core blocks back into their folders — only what you ask for |
| **Export objects** | writes the selection to `.plc-framework\exports\` in every format TIA offers for each object |
| **Import objects** | takes files from a Windows folder into a folder of the project, asking once before it overwrites anything |

The configuration lives **inside the TIA project**, in `.plc-framework\`, so it travels with the project.

## Quick start

1. **Requirements**: TIA Portal V17–V20, V21 or V21.1, .NET Framework 4.8, administrator rights once, and your Windows user in the local **"Siemens TIA Openness"** group — without it the Add-In does not appear, and TIA gives no clue why.
2. Download the release archive, unpack it anywhere, and run `install.cmd` as administrator.
3. In TIA Portal, enable it in *Options → Add-Ins*: the package is **not signed**, so TIA lists it as untrusted until you do. That is expected, not a fault.
4. Restart TIA Portal — a package copied while it is running is not picked up — then right-click the project or a PLC in the project tree.

Uninstalling, and what to do when the Add-In does not show up: [Getting started](docs/index.html#getting-started).

## What to expect

This is **early**. It is used daily on one engineer's projects and has been exercised against two real CPUs and TIA Portal V20, V21 and V21.1, but you are among the first people outside that. The hierarchy and the naming rules come from **your** `config.json`: without one you get the editor and a template to start from, not a result, so try it on a scratch project first. There is no migration yet between versions of the configuration format. Feedback is the point of publishing it: open an issue with what you did, what happened, and the version from the About window.

## Building

**You cannot build this from a clean clone**, and that is not an oversight: it compiles against Siemens Openness assemblies that are licensed and must not be redistributed, so they live outside the repository. Released binaries are the supported way to run it. Everything else — the configuration model and its validators, the web server client, the windows — builds and is exercised without TIA Portal. See [Development](docs/index.html#development).

## Documentation

One page, in English and Spanish, at **[plc-framework.github.io/TIA-Portal-Add-Ins](https://plc-framework.github.io/TIA-Portal-Add-Ins/)** — the same as [docs/index.html](docs/index.html) in this repository.

1. [Getting started](docs/index.html#getting-started) — requirements, installing, uninstalling, troubleshooting
2. [Configuring a project](docs/index.html#configuration) — the `config.json` contract, its validators, the JSON Schema, and how secrets stay out of it
3. [A GitHub token for reading a core](docs/index.html#github-token) — a token that can read one repository and nothing else, and where it goes
4. [The satellite apps](docs/index.html#satellites) — what each window does, and the decisions behind it
5. [Architecture](docs/index.html#architecture) — the layering, the naming convention, where everything installs
6. [Openness notes](docs/index.html#openness-notes) — the Add-In API as the assemblies declare it, V20/V21 differences, the Publisher, partial trust
7. [Development](docs/index.html#development) — building, testing, and how releases are cut
8. [Reference](docs/index.html#reference) — the [S7-1x00 Webserver API](docs/index.html#s7-1x00-webserver-api) measured against two real CPUs, [S7 export files](docs/index.html#s7-exports), [template manifests](docs/index.html#template-manifest), and the Openness object model of [V20](docs/index.html#tia-portal-v20-openness-object-model) and [V21](docs/index.html#tia-portal-v21-openness-object-model)

## How this was built

Written with the help of **[Claude Code](https://claude.com/claude-code)**. Every design decision, and every claim of "verified" in the documentation, is the maintainer's: the Openness findings were read out of the assemblies, the web server measurements taken against two real CPUs, and the release installed on two real machines.

## Licence

MIT — see [LICENSE](LICENSE). The released binaries include third-party components under their own terms; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

**Not affiliated with or endorsed by Siemens.** TIA Portal and Openness are Siemens products, licensed separately, and you need them for any of this to do anything. No Siemens binary is redistributed here.
