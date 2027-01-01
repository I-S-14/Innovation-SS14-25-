# AGENTS.md

This file provides guidance to Codex when working with code in this repository.

## Communication

Respond to the user in Russian unless they request another language.

## Project

**Innovation Station** — actively developed fork of Goob Station (itself a fork of Space Station 14). A multiplayer game built on the RobustToolbox engine using C# with an Entity-Component-System (ECS) architecture. Official SS14 docs: https://docs.spacestation14.io/

## Build & Run

```bash
# First-time setup (initializes submodules and downloads engine)
python3 RUN_THIS.py

dotnet restore
dotnet build --configuration DebugOpt   # debug build
dotnet build --configuration Release    # release build

# Run locally
./runserver.sh        # or runserver.bat on Windows
./runclient.sh        # or runclient.bat on Windows

# Tests
dotnet test Content.Tests/Content.Tests.csproj

# Packaging
dotnet run --project Content.Packaging server --platform linux-x64
dotnet run --project Content.Packaging client --no-wipe-release
```

SDK: .NET 10.0.100 (pinned in `global.json`, with feature-band roll-forward). Use `runclient-Tools` / `runserver-Tools` variants for in-game developer tools.

Use published Wizards engine revisions; do not introduce local engine changes.
Successful compilation alone does not establish runtime or prototype compatibility.
Run integration-test processes sequentially when they share `bin/Content.IntegrationTests`: the engine test pool
uses shared `gravestone-*.txt` files. The YAML linter has a separate output directory
and can run alongside an integration test. Do not rebuild output assemblies while
their test/linter processes are using them.

## Architecture

The codebase splits strictly by execution context:

| Project | Purpose |
|---|---|
| `Content.Shared` | Components, events, and systems that run on both client and server |
| `Content.Server` | Server-only systems, database access, admin commands |
| `Content.Client` | Rendering, input, UI |
| `Content.Goobstation.*` | Goob Station feature extensions (Common, Maths, Shared, Server, Client, UIKit) |
| `Content.Corvax.Interfaces.*` | Community extension point interfaces (Server/Client/Shared) |
| `Content.Tests` | Unit tests |
| `Content.YAMLLinter` | Validates game YAML files (runs in CI) |
| `RobustToolbox/` | Engine submodule — do not modify directly |

**ECS pattern**: game logic lives in *Systems* (`EntitySystem` subclasses), state lives in *Components* (`Component` subclasses), and cross-system communication uses *Events*. Systems are registered via IoC; components are serialized via `[DataField]` attributes.

**Dependency direction**: `RobustToolbox → Content.Shared → Content.Server / Content.Client`. Shared code must never depend on Server or Client projects.

Within each project, folders are organized by game domain (e.g. `Access/`, `Atmos/`, `Actions/`), with `Components/`, `Systems/`, and `Events/` subdirectories inside each domain.

## IS14 Project Conventions

### Code placement

All new IS14 code lives under `_IS14/` subdirectories within the appropriate project, mirroring the domain structure used elsewhere:

- `Content.Shared/_IS14/<Domain>/` — namespace `Content.Shared._IS14.<Domain>`
- `Content.Server/_IS14/<Domain>/` — namespace `Content.Server._IS14.<Domain>`
- `Content.Client/_IS14/<Domain>/` — namespace `Content.Client._IS14.<Domain>`

When a change to an **upstream file** (outside `_IS14/`) is unavoidable, wrap it with markers:

```csharp
//IS14-change start
// ... changed lines ...
//IS14-change end
```

This makes upstream diffs easy to locate and minimizes merge conflicts during upstream syncs.

### Prototypes

All new prototypes and YAML data files go in `Resources/Prototypes/_IS14/`.

Every entity prototype owned by this fork, including abstract entities, must have an ID starting with
`IS14` (for example, `IS14ClothingHeadMilitiaCap`). Keep upstream IDs for restored upstream definitions.

Whenever an entity prototype ID changes, update all references and record the rename in
`Resources/migration.yml` in the same change. Add an `OldID: NewID` mapping for each spawnable entity.
For abstract parents, record `# OldID: NewID` as a comment because the map loader rejects abstract targets.
Update existing mappings to avoid duplicate keys or chains.
Check references in maps, localization, code and tests. Preserve IDs of unrelated prototype types that
happen to share the old name.

When an existing upstream prototype needs to be adjusted, **create a child prototype** instead of editing the original:

```yaml
- type: entity
  parent: UpstreamEntityName
  id: IS14UpstreamEntityName
  # only override what's needed
```

Only modify upstream prototypes directly when inheritance cannot achieve the desired result.

### General principle

Minimize the footprint in files outside `_IS14/`. Prefer adding new files over patching existing ones. If upstream logic must be extended, use partial classes, event subscriptions, or child prototypes before resorting to direct edits.

### Working tree and change scope

Check `git status` before starting work. Preserve existing changes unrelated to the task;
do not revert them or include them in your commits.
Do not run destructive commands such as `git reset --hard` or `git clean` without explicit user authorization.
Keep changes focused on the requested task. Avoid unrelated refactoring, mass formatting, and dependency updates.
Report unrelated problems separately; fix them as part of the task only when necessary to complete it.

### Server authority and network prediction

Treat the server as the source of truth for gameplay actions.
Validate permissions, interaction range, entity state, and other action requirements on the server.
Never rely on client UI restrictions or client-supplied data alone to authorize an action.
When changing shared state, check whether `Dirty` calls, network serialization, and prediction support are required.
Ensure prediction replay does not duplicate effects, sounds, or other side effects.

### UI layout and styling

Define UI layout and styling in XAML whenever possible. XAML is easier to edit and supports built-in hot reload.
Keep sizes, colors, margins, spacing, alignment, and other presentation properties in XAML,
using XAML styles and resources where appropriate.
Keep Bound User Interfaces (BUIs) and control C# code focused on populating the UI with data,
handling events, and implementing behavior. Set layout or styling in C# only when runtime behavior requires it
and XAML cannot reasonably express it.

### Localization and UI lifetime

Put new player-facing text in Fluent localization files and reference localization keys from code and XAML.
Check that longer Russian labels fit the UI without clipping or hiding controls.
Clean up event subscriptions and temporary resources when their owning UI or control is disposed.
Check repeated opening and closing, data updates, and deletion of the associated entity.

### Validation and test quality

Choose validation appropriate to the change: check gameplay behavior in game, UI appearance and interaction,
and prototype loading and validation when those areas are affected.
State exactly what was tested and what could not be verified; do not present compilation as runtime validation.
Commit tests that provide lasting regression coverage or verify meaningful behavior.
Do not commit disposable tests used only as scaffolding during test-driven development,
or tests that merely mirror the implementation without checking a useful outcome.
Keep useful regression tests even when they were originally written during test-driven development.
Tests must be deterministic and isolated: control random seeds, time, and shared state where relevant;
avoid dependence on execution order, arbitrary sleeps, or external services.
Do not introduce intermittently failing tests. Investigate and fix nondeterminism rather than masking it
with retries, weaker assertions, or repeated runs until a test happens to pass.

### Preserving functionality

Do not remove or disable components, systems, prototypes, features, or tests merely to make the build pass.
Preserve intended behavior when adapting upstream code.
If preserving behavior requires a separate design decision, explain the incompatibility and available options
instead of silently reducing functionality.

### Commit contents and temporary assets

Commit only files directly required by the project.
Do not commit temporary source assets, scripts, or intermediate files used to generate presentation materials,
such as GIFs for pull requests. Keep these working files outside the repository.
When RSI assets are assembled from PNG images supplied with a prompt, remove the original input PNGs
from the solution and repository once the RSI is complete; retain the PNG files required inside the RSI itself.

## Namespaces

Use **file-scoped namespaces** (`namespace Foo.Bar;`).

IS14 namespace pattern: `Content.[Layer]._IS14.[Domain]`

Upstream namespace pattern: `Content.[Layer].[Domain]` or `Content.[Layer].[Domain].[SubDomain]`

Each project has a `GlobalUsings.cs` with pre-imported namespaces (`System`, `System.Collections.Generic`, core Robust types). No need to re-import those.

## Naming Conventions (enforced as warnings by .editorconfig)

| Symbol | Style | Example |
|---|---|---|
| Types, namespaces, methods, properties, events, public fields, local functions | PascalCase | `MySystem`, `HandleDamage` |
| Interfaces | `I` + PascalCase | `IAccess` |
| Type parameters | `T` + PascalCase | `TEntity` |
| Private instance/static fields | `_camelCase` (underscore prefix) | `_myField` |
| Parameters, local variables, local constants | camelCase | `entityUid` |
| `const` fields (non-private) and `static readonly` (non-private) | PascalCase | `MaxDamage` |

Max line length: 120 characters. Indentation: 4 spaces. YAML/XML/csproj files: 2 spaces.

Prefer `var` throughout. Expression-bodied members for properties and accessors. Accessibility modifiers required on all non-interface members.

## Pull Requests

Write PR descriptions in plain language so players and changelog authors can understand the changes
without reading code, downloading a local build, or testing the feature themselves.
Explain what was added or changed, how it works from the player's perspective, how to use it,
and any relevant limitations or balance implications. For fixes, explain the before and after behavior.
For gameplay-visible changes, include informative GIFs or screenshots showing the actual result;
use GIFs when motion or an interaction sequence is needed to explain the mechanic.
Caption the media so readers can tell which changes it demonstrates. Media should support a complete
written explanation, not replace it. If media cannot be captured, state that limitation explicitly.
Attach presentation media to the PR without committing temporary generation files to the repository.

PR template (`.github/PULL_REQUEST_TEMPLATE.md`) requires:
- Description, balance/reasoning, technical details, media (if gameplay-visible)
- A changelog block using the `:cl:` marker — required for player-facing changes:

```
:cl:
- add: Added fun!
- fix: Fixed fun!
- tweak: Changed fun!
- remove: Removed fun!
```

Breaking changes (renamed namespaces, changed public APIs, renamed prototypes) must be listed explicitly with migration instructions.

Do not push commits unless the user explicitly requests a push in their prompt.
Creating local commits does not authorize pushing them, even when the branch already has an open PR.
PR CI/CD runs an extensive test suite, so avoid triggering it repeatedly by pushing individual commits.
When a push is explicitly requested, batch the completed changes into that push where possible.

Open PRs against `master` in this repository. When pushing is explicitly authorized,
push changes to a feature branch, then target `master` in the PR.
When creating a PR, check the repository's available labels and apply all relevant labels whenever possible.
Verify the labels on the published PR and report any permission or tooling limitations.
The `close-master-pr.yml` workflow checks the source branch (`github.head_ref`), not the PR target:
it closes PRs originating from `master`, `main`, or `develop`.

### UTF-8 and Russian text

Preserve UTF-8 when writing files, PR titles, descriptions, and comments containing Russian text.
Do not pipe non-ASCII PowerShell here-strings into Python or other native programs using the default pipe encoding:
Windows PowerShell can replace Cyrillic characters with literal `?` before the program receives them.
Prefer writing Unicode content to a UTF-8 file with `apply_patch`, then reading that file explicitly as UTF-8.
For GitHub CLI, use `--body-file`; for API requests, serialize JSON and encode the request body as UTF-8.
Setting `[Console]::OutputEncoding` alone does not configure PowerShell's `$OutputEncoding` for native-process input.
If a text pipe is necessary, explicitly configure `$OutputEncoding` as UTF-8 before piping.
After publishing or editing a PR, read its title and body back through the API and compare them with the intended text.
Do not treat a successful HTTP response as proof that Unicode was preserved.

## CI Workflows

Key automated checks (`.github/workflows/`):
- `build-test-debug.yml` — build + unit tests on every PR/push to protected branches
- `yaml-linter.yml` — validates all game YAML via `Content.YAMLLinter`
- `validate-rsis.yml` / `validate-rgas.yml` — sprite and animation format validation
- `check-crlf.yml` — rejects CRLF line endings
- `reuse-updater.yml` — enforces SPDX license compliance

Submodule updates (`RobustToolbox`) are blocked by CI — never commit submodule pointer changes.
