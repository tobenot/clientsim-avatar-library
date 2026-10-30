# ClientSim Avatar Library

Load external Humanoid avatars in VRChat ClientSim and share one local library across projects.

**Configure once per computer/user. Install the package in each World. Keep your character files outside every project.**

A developer-oriented, Editor-only plugin by **LuobeiLetters (tobenot)**. MIT-licensed source. Not affiliated with or endorsed by VRChat.

## Multi-player preview

This checkout is **0.2.0-preview.3**, a locally verified candidate, not a published VCC update. The public listing still provides 0.1.0 (local-player-only).

In the candidate, the selected character applies to **every ClientSim-created player**, including players added during Play. Use ClientSim's normal player creation controls. The plugin does not spawn players or implement their behavior. All players use the same machine/project selection, with independent model instances, Animators and bone providers. No per-player library setup is required; choosing different characters per player is not implemented.

One AssetBundle is shared per Play session. The public player roster is reconciled every 0.2 seconds once ClientSim is ready. Leaving players release only their own model. Local eye calibration is never applied to remote players. Exit Play or call `ExternalActors.Cleanup()` to restore saved Robot providers/renderers and unload the bundle; explicit cleanup remains in Robot mode until the next Play.

`status.players[]` reports each player's ID, local/remote role, model instance, Animator and bone checks. Top-level avatar fields and `ActiveAnimator` remain **local-player-only** for existing consumers. Use `ExternalActors.GetAnimator(playerId)` and `PlayerModelReady(VRCPlayerApi, Animator)` for per-player adapters. Existing `ModelReady(Animator)` remains local-only. A failed player bind restores that player's Robot and is reported in `failedPlayers[]`; other successful bindings remain active.

## First-person view (preview.3)

The local model is on ClientSim's `PlayerLocal` layer rather than inheriting the Robot mesh's `MirrorReflection` layer, which the player camera excludes. Looking down can now show your own legs and shoes.

The player's own camera uses a **limbs-only view**: torso, pelvis, neck and head-weighted triangles are omitted while arms/hands and legs/feet remain. This prevents the face, torso and clothing from blocking the downward view. It is not a full-body first-person view. Filtering is derived once from Humanoid bone weights, with no named-avatar patch or per-frame mesh rebuild. Original source meshes, bone transforms and player APIs are unchanged. Other cameras receive the original complete meshes; nested camera render callbacks restore the outer view afterwards.

Verified in the existing consumer using the actual `PlayerCamera`, synthetic mouse input for looking down, and C for crouch/stand. Standing shows both shoes partially near the bottom edge. Crouching still has thigh occlusion and does **not** show both shoes completely. Forward view is clear and a separate camera retains the complete head/body/limbs. Per-camera mesh restoration, unchanged head transform and generated-mesh release at cleanup were also exercised. Actual mirror surfaces, shadows, VR/SRP and physical mouse operation are not claimed by this check.

Unreadable meshes are left unfiltered with a warning rather than failing avatar loading. Unusual weighting, rigid attachments and different clothing may require separate adaptation. The check does not change camera FOV, culling mask, near clip, or the SDK's 70-degree downward pitch limit.

## Install with VCC

1. Open **VCC → Settings → Packages → Add Repository**.
2. Add this listing URL:

   ```text
   https://raw.githubusercontent.com/tobenot/clientsim-avatar-library/main/vpm/index.json
   ```

3. Close that project's Unity Editor, then manage a compatible **World** project in VCC and add **ClientSim Avatar Library**. Close Unity before package/SDK updates to avoid locked native DLLs.
4. Open Unity. Use **Tools → Luobei → ClientSim Actors**.

Package ID: `io.github.tobenot.clientsim-avatar-library`.

The listing and versioned ZIP must both be publicly reachable. A private clone alone does not make the package installable through a public VCC listing. For local development, VCC's **User Packages** can use a checkout containing `package.json`.

## First use

You provide your own legitimately obtained character. This repository contains **no avatar models, textures, outfits, shaders or SDK binaries**.

1. Export a compatible appearance package from your character source, as below.
2. In **ClientSim Actors → Machine defaults — configure once**, browse to your external character library, select the character, enable it, and save.
3. Enter ClientSim Play using your normal World workflow. The external model supplies the appearance and Humanoid Avatar; the World retains its player root, input, interactions and Station behavior.
4. New compatible Worlds with this package installed inherit the same defaults. No project JSON or repeated library path is needed.

Choose **Use another character** for a project-specific character, or **Use default Robot** to disable it only in that World. **Use machine default** returns to inheritance while preserving the project's animation setting. Changes apply **next Play**, not during an existing session.

### Export a character

The source must already contain exactly one valid Humanoid Animator and its appearance dependencies. In this version the exporter ships with the Worlds-dependent plugin, so use a **Worlds/ClientSim-compatible source project**. An Avatar-only SDK project is not a supported installation target. Export is an Editor C# entry suitable for Agents; it does not require a separate authoring wizard.

For example, select your character root in Unity and call the following from your own Editor menu or an existing authorized Editor automation entry:

```csharp
using Luobei.ClientSimActors;
using UnityEditor;

public static class MyCharacterExport
{
    [MenuItem("Tools/My World/Export selected character")]
    public static void ExportSelected()
    {
        ExternalActorExport.Export(
            Selection.activeGameObject,
            "D:/MyCharacterLibrary", // your external library, not this project's Assets
            "my-character",         // a new safe id: letters, digits, underscore, hyphen
            "My character");
    }
}
```

An Agent can instead call the same public C# method with an explicit source GameObject. Do not export a whole scene as a character. Supply a **new ID** when the source changes: this version preserves an existing bundle and does not prove content identity from matching metadata.

The export copy retains meshes, weights, materials, textures and a valid Humanoid Avatar. It strips MonoBehaviours, physics/colliders, authoring components and animation controllers. A bounded bind-matrix repair may resolve missing weighted skin bones; all repairs are listed in `export-report.json`. Original scene/model assets are not rewritten. Review any repairs on your own character.

Unity's bundle builder uses temporary assets under `Assets/Luobei/ClientSimActors/Editor/ExportStaging`; the exporter removes that temporary staging asset in `finally`. The result stays in the external library, not in the project or Git.

### Animations belong to the World

The avatar's own Humanoid skeleton is retained. **Leave the project animation Controller empty for the bundled default locomotion**: idle, forward walk/run, crouch idle/move and a basic airborne loop. Actual ClientSim speed and local stance drive the appearance, with root motion disabled. This does not reuse the Robot's Animator or replace ClientSim input/movement. No per-project motion paths are required.

An explicitly configured project Controller takes priority and is not automatically driven. The existing `idleControllerPath` field keeps its name for compatibility. The automatic driver also yields when that Animator is disabled, its controller is replaced, or the local player is in a Station. Restore the default controller / leave the Station to resume. PlayableGraph-only overrides should disable the Animator or use a project adapter for explicit output ownership.

Remote players get their own animation driver, never the local keyboard/stance. When the SDK exposes no velocity, small continuous root movement is measured with nominal 2 m/s walk and 4 m/s run thresholds. Remote crouch tracking is not supplied by this plugin. The bundled Humanoid clips are Quaternius Standard CC0 assets, separately attributed in `Editor/Locomotion/NOTICE.md` and `THIRD-PARTY.md`.

Humanoid clips can be retargeted. Transform-path-bound wardrobe/material/face curves require their own adaptation. Custom Station output handoff may require a project-owned adapter; this package does **not** install a petrification mechanic or claim every Station system is automatically compatible.

## Agent / CLI use

Start with [AGENTS.md](AGENTS.md). Python 3, standard library only; no private hostnames, SSH helpers or account credentials.

From a Unity project directory with the package loaded:

```sh
# One-time machine default. Substitute your actual library and id.
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py machine-set --library D:/MyCharacterLibrary --actor my-character

# Every installed consumer inherits it; no repeated path argument.
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py status
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py list
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py settings

# Optional per-project exceptions:
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py select --actor another-character
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py disable
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py use-defaults
```

`--project /absolute/World` targets another local installed project. The CLI does not open Unity, enter Play, export assets or upload anything. `status.selectedActor` is configuration; **`phase=loaded` and `loadedActor`** prove live binding. `settings` reports the effective config and where each value comes from.

## Files and configuration

```text
package.json                 VPM / Unity package manifest
Editor/                      Editor-only assembly and public C# API
Tools~/actors.py              local Agent client, ignored by Unity's asset importer
AGENTS.md                    executable first-use and protocol contract
vpm/index.json               public package listing (repository only)
scripts/build_release.py     deterministic ZIP + checksum/listing generation
```

Machine defaults use .NET `LocalApplicationData`: `%LOCALAPPDATA%/Luobei/ClientSimActors/settings.json` on Windows. Project overrides, when needed, are `UserSettings/LuobeiClientSimActor.json`. Both are local settings, not character payloads. The character library is a directory containing one subdirectory per `actorId`, each with `actor.json`, self-contained `actor.bundle` and optional export report.

```json
{
  "schemaVersion": 1,
  "enabled": true,
  "libraryRoot": "D:/MyCharacterLibrary",
  "actorId": "my-character"
}
```

The above is the machine configuration. A project needs **no file** for inheritance. An optional project-local idle setting is:

```json
{
  "schemaVersion": 2,
  "mode": "inherit",
  "idleControllerPath": "Assets/MyWorld/Animation/Idle.controller"
}
```

Project modes: `inherit`, `actor` with an explicit `actorId`, or `robot`. An optional nonempty `libraryRoot` overrides the machine's library. An empty/omitted library inherits. Prototype-1 selection files remain pinned until explicitly migrated with `use-defaults`; that migration retains the local idle path.

## Candidate verification

The candidate was compiled and run in an existing Windows Unity 2022.3.22f1 / Worlds 3.10.2 consumer under `Packages`. Automated ClientSim Play checks used one local player and two players created by `ClientSimMain.SpawnRemotePlayer`:

- Three distinct model instances and Animators, with provider/API agreement for six bones per player.
- Moving one remote root updates only that player's skeleton. Evaluating the consumer's Humanoid animation on one remote does not animate the other.
- Remote join/removal does not change the local Animator alias, camera position or eye height. Legacy and per-player ready callbacks have the expected scopes.
- Remove one remote, spawn a replacement, restore all remaining Robots, unload the shared bundle, and re-enter Play without stale bindings.
- Final Edit mode is clean, with no live model bindings. A review image captures all three actual models, not three unrelated project views.

Those multiplayer checks are **model replacement** checks, not input, Station, multiplayer networking or human playtest claims. A separate preview.2 batch check fed W/Shift/C into Unity Input System and observed ClientSim movement, animated leg cycles, crouched body height, standing restoration, remote isolation and temporary project-controller takeover/resumption. Its 18-second fixed-step engine-camera video is not physical keyboard, desktop focus, native-client or human playtest evidence. The validation project originally had the new Input System disabled; the check temporarily enabled Both and supplied idle keyboard/mouse devices for batch mode, then restored the original settings. Configure ClientSim's required input backend separately for interactive use; this plugin does not modify project input settings.

## Compatibility and limitations

Tested target: **Unity 2022.3.22f1, VRChat Worlds/ClientSim 3.10.2, Windows64, Built-in render pipeline**. This initial manifest pins Worlds `3.10.2` because the serialized binding is version-sensitive; broader SDK versions need explicit verification. Packages must match the Unity version stored in the export metadata. Do not downgrade or upgrade an unrelated SDK installation just to try the plugin; use a compatible project.

The installed ClientSim provider exposes bone reads but not a public custom-avatar setter. The binding uses Unity Editor `SerializedObject` on the SDK's serialized `avatarAnimator` field, then checks the provider. **That seam is version-sensitive, not a stable public VRChat avatar-switch API.** No SDK source is modified and no private reflection is used. Failed loads restore the saved default model.

Verified during development: one appearance package shared by two existing Worlds, live LocalPlayer provider/API bone consistency, initial standing eye calibration, and a project-specific complete Station lifecycle with output restoration, walking and reentry. The VPM ZIP was then installed through the official VPM CLI with Unity closed; after reopening, the `Packages` Editor assembly loaded the same external character, inherited the machine defaults, matched the six queried player bones and evaluated the consumer's own Humanoid animation. This packaged-consumer check is not a repeat of the complete custom Station lifecycle. See [CHANGELOG.md](CHANGELOG.md).

Not verified or provided: another avatar's full compatibility, arbitrary SDK/Unity versions, native VRChat avatar switching, VR/FBT, Avatar FX/expressions, PhysBones, direction-aware strafing/backward locomotion, prone animation, live hot-swap or a generic Station adapter. Local crouch body animation was exercised; full head/eye alignment through crouch, prone or rescaling remains unverified. The basic airborne loop is included but not part of the walk/run/crouch runtime acceptance. This is an Editor tool; uploaded Worlds do not read users' local avatar libraries.

## Build / maintain

```sh
python scripts/build_release.py
python -m unittest discover -s tests -v
```

The default build creates a ZIP with `package.json` at its root, a release `package.json`, `SHA256SUMS`, and a candidate `dist/index.json` with `zipSHA256`. It leaves the public `vpm/index.json` unchanged. Use `--update-listing` only when preparing an authorized release. Generated ZIPs stay out of Git. The listing retains published versions; never delete old release downloads in use by projects.

See [RELEASING.md](RELEASING.md) for the explicit publish steps. No service daemon, project registry, telemetry or cross-device synchronization is installed.

## License

[MIT](LICENSE). Copyright © 2026 LuobeiLetters (tobenot). Dependencies and avatars remain under their own licenses; this repository's MIT license does not relicense VRChat, Unity or third-party appearance assets. See [THIRD-PARTY.md](THIRD-PARTY.md).
