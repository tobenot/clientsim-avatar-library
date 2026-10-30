# ClientSim Actors — agent entry

Purpose: reuse one external Humanoid appearance package across installed Unity World projects. Configure the library and default actor **once per machine/OS user**. A new consumer needs the plugin, not another copy of the character or another library-path configuration.

## Install / project bootstrap

Supported, actually tested target: Unity 2022.3.22f1, VRChat Worlds/ClientSim 3.10.2, Windows64, Built-in pipeline. Install a compatible Worlds SDK first. Do not change SDK versions automatically.

Install the VPM package `io.github.tobenot.clientsim-avatar-library` through the VCC listing in README. Public C# APIs are in the Editor-only assembly `Luobei.ClientSimAvatarLibrary.Editor`; `Tools~/actors.py` is the local Python client. Do not copy duplicate scripts into Assets. The C# exporter requires a compatible Worlds/ClientSim source project; Avatar-only projects are not supported by this package.

`Tools~/actors.py` is the portable local Python 3 client. Keep it in any accessible tools directory. No packages, credentials, SSH helpers, host names or private paths needed. It does not start Unity or enter Play.

## Configure once

Run on the computer/user running Unity, with one installed project already open:

```sh
python /path/to/actors.py machine-set --project /path/to/World --library /absolute/external/CharacterLibrary --actor my-character
```

Substitute only your actual paths and package id. Config is `%LOCALAPPDATA%/Luobei/ClientSimActors/settings.json` on Windows, using .NET's LocalApplicationData in the actual Unity user context. It is outside Git and outside the character payload. It is not a separate service or registry of projects.

**Every newly installed consumer with no overrides inherits that default automatically.** Do not generate a project JSON with a repeated libraryRoot/actorId for every project. When a library moves or the usual actor changes, update `machine-set` once; inheriting projects use it next Play. Existing running Play sessions keep their current actor until next Play.

## Ordinary project usage

```sh
# From the Unity project directory, --project is unnecessary:
python /path/to/actors.py status
python /path/to/actors.py list
python /path/to/actors.py settings
# Optional project exceptions:
python /path/to/actors.py select --actor another-character
python /path/to/actors.py disable
python /path/to/actors.py use-defaults
```

`select` changes only this project's actor. It still inherits the library unless deliberately overridden with `--library`. `disable` selects the default Robot **only in this project**. `use-defaults` removes actor/library/mode pins but preserves this project's idle animation. Neither operation modifies the shared defaults.

Existing prototype-1 configs remain pinned for compatibility; explicitly run `use-defaults` once to migrate. The plugin never silently resets an established project selection.

## What a project may need locally

No JSON at all is required for inherited character selection. If a project supplies its own idle controller, keep only an optional local override, for example:

```json
{
  "schemaVersion": 2,
  "mode": "inherit",
  "idleControllerPath": "Assets/MyWorld/Animation/Idle.controller"
}
```

File: `UserSettings/LuobeiClientSimActor.json`. Optional `mode` values: `inherit`, `actor`, `robot`. With `actor`, supply `actorId`. An optional nonempty `libraryRoot` is a deliberate project library override. Empty or omitted strings inherit. Do not put absolute machine paths into committed project files.

The appearance comes from the bundle. Empty `idleControllerPath` selects bundled default locomotion, driven by actual ClientSim movement and local stance. An explicit project Controller owns its animation and receives no automatic locomotion parameters. Do not write a project path merely to enable normal walking/running/crouching. Custom Station/PlayableGraph output still belongs to a project adapter. Generic loading does not install a petrification mechanic.

Inspect `status.players[].locomotion`: `automatic`, `mode`, `speed`, `motion`, `crouching`, `grounded`, `fault`. The driver yields to a replaced/disabled Animator or local Station. A fault is recorded once and stops that player's driver, without interrupting roster reconciliation. `project-controller`/`external-animation`/`station` are intentional ownership states, not binding failures. Remote stance is not inferred from the local keyboard. See README for movement and verification boundaries.

Human entry: **Tools → Luobei → ClientSim Actors**. Default screen: inherit / another character / Robot. Machine setup and optional project animation/library controls are folded sections.

## Multiple ClientSim players (0.2.0-preview.3 candidate)

The project/machine selection applies to all ClientSim players, including later arrivals, without new configuration. Each has an independent instance and Animator, backed by one shared bundle. Per-player character selection is not implemented. Player creation, IDs and gameplay remain ClientSim-owned. Binding follows the public roster within about 0.2 seconds after readiness; do not query immediately after spawning and infer failure before the next reconcile tick.

`ExternalActors.ActiveAnimator`, `ModelReady(Animator)` and top-level status avatar fields remain local-player-only. Use `GetAnimator(playerId)` and `PlayerModelReady(VRCPlayerApi, Animator)` for all players. Consumer callback errors are logged, not used to invalidate a successful model binding.

Require `status.players[]` to cover the expected player IDs, unique `instanceId` and `animatorId`, and matching bones for each player. `boundPlayerCount` is the currently bound total, not the selected setting. `partially-loaded` means at least one bind failed; inspect `failedPlayers[]`, which must be empty for complete success. Remote `eyeError=-1` is intentional, because remote players do not own the local tracking camera. `Cleanup()` restores Robot state and stops binding until next Play.

Development checks are in `tests/MultiplayerAvatarChecks.cs` (not shipped in the package). They are optional, project-specific tests, not normal installation steps. The checked candidate is not yet in the public VCC listing.

## First-person display

The local avatar uses `PlayerLocal`. `ActorFirstPerson` temporarily switches readable skinned meshes to a Humanoid-weight-filtered limbs-only copy for the exact local player camera, restoring them on post-render. Other cameras retain the full model. No skeleton deformation or permanent mesh edit is used. A missing/unreadable mesh may not be filtered; check warnings and the real camera image, not only provider bones. Standing feet are partially visible; crouching has thigh occlusion. Do not claim full-body first-person, mirror, shadow or VR validation.

`tests/FirstPersonChecks.cs` captures the actual SDK camera at normal look limits and checks per-render restoration and cleanup. It is development-only, not an installed runtime dependency. Use the consumer's compatible Input System setup (`Both` if old input must remain) before manual Play.

## Verify, don't infer

1. `settings` reports machine/project files, effective config and field sources. `status.enabled/selectedActor` mean **configuration**, not a live load.
2. Enter ClientSim Play using the project's existing authorized method, then call `status`.
3. Require `phase=loaded`, expected `loadedActor`, valid Humanoid identity and `bones[*].providerMatches=true` / API errors near zero. `bundlePath` must stay outside the project. `validate` and `list.ready` only validate metadata/compatibility/file presence.
4. Exit Play; expect `phase=edit` and no currently loaded actor. `last-loaded.json` preserves the previous successful identity snapshot.
5. For an override, check another inheriting project remains unchanged. Restore defaults after a bounded test if requested.

## Machine-readable protocol

Mailbox: `<project>/UserSettings/LuobeiClientSimActors/`. `editor.json` announces the actual Editor's project, PID and plugin version. The CLI reads it, binds requests to that project/PID, creates a new ID and waits for `<id>/result.json`. Rejections return `ok=false` and an error, not fabricated success.

Actions: `settings`, `list`, `status`, `validate`, `select`, `disable`, `use-defaults`, `machine-set`. `machine-set` requires `enabled`, `libraryRoot`, `actorId`; `select` requires `actorId`, optional `libraryRoot`. All configuration writes require Edit mode and are applied next Play. The mailbox is a single-consumer slot; a pending request must be reconciled before another action in the **same project**. Separate projects have separate mailboxes.

On timeout the CLI returns a request id, receipt path and exit2. Read that exact receipt or repeat with `--request-id ID`; don't issue the same write with a new ID. This client doesn't provide a distributed multi-writer queue. A stale editor marker cannot authorize a new Editor: mismatched project/PID requests are rejected by the plugin.

Typical failures: missing marker = plugin not imported/open; invalid library = choose an absolute directory outside the consumer; unknown actor = `list` and fix the id; Unity/target/pipeline mismatch = use a compatible exported package; Play-mode write = exit Play first. Keep detailed diagnostics for actual errors, not the main usage flow.

## Package / capability boundary

Each library child is a safe `actorId` directory with `actor.json` + self-contained `actor.bundle`; package schema and optional export C# entry are in `README.md`. Export supply is separate from routine project consumption. Keep avatar licenses/appearance files private as appropriate.

Binding currently uses the installed SDK's version-sensitive serialized `avatarAnimator` field through Unity Editor SerializedObject and verifies the provider. This is not a guaranteed public VRChat avatar-switch API. No native-client upload, Avatar FX, expressions, PhysBones, VR/FBT or arbitrary-version claim. Do not distribute private desktop adapters as required dependencies.
