# ClientSim Avatar Library

Load external Humanoid avatars in VRChat ClientSim and share one local library across projects.

**Configure once per computer/user. Install the package in each World. Keep your character files outside every project.**

A developer-oriented, Editor-only plugin by **LuobeiLetters (tobenot)**. MIT-licensed source. Not affiliated with or endorsed by VRChat.

## Multi-player preview

**0.2.0-preview.6 is an unpublished candidate with an optional basic locomotion preview, off by default.** The public VCC listing remains 0.1.0. The default remains appearance-only; head/body filtering and camera/tracking changes from earlier previews are not restored.

The selected character applies to every ClientSim-created player, including later joins. Each player has an independent model instance, Animator and bone-provider binding, while one external AssetBundle is shared per Play session. Player creation, input, movement and camera policy remain ClientSim-owned. Animation is unchanged unless this project explicitly enables the separate preview described below.

The replacement inherits the installed Robot's controller (including `null`), Animator settings, appearance transform and layer. The original Robot Animator remains enabled; only its renderers are hidden while the replacement is bound. With the preview switch off, no controller or motion driver is added. With it on, a bundled controller is used only when the Robot has none. There is no head/body mesh filter, eye-height adjustment or camera movement. Inheriting the Robot's rendering layer also means it does not force the local body into a camera that excludes that layer.

Leaving players release only their own model. Exit Play or call `ExternalActors.Cleanup()` to restore saved Robot providers/renderers and unload the shared bundle. Explicit cleanup remains in Robot mode until the next Play.

`status.players[]` reports each player's ID, local/remote role, model instance, Animator and bone-provider checks. Top-level avatar fields, `ActiveAnimator` and `ModelReady(Animator)` remain local-player-only. Use `GetAnimator(playerId)` and `PlayerModelReady(VRCPlayerApi, Animator)` for project-owned per-player adapters. A failed player bind restores that player's Robot without rolling back the others.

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

Choose **Use another character** for a project-specific character, or **Use default Robot** to disable it only in that World. **Use machine default** returns to inheritance while preserving legacy configuration values. Changes apply **next Play**, not during an existing session.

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

### Animation ownership

The appearance package supplies a valid Humanoid skeleton, not an avatar runtime. By default the loader inherits the installed Robot's Animator configuration. `idleControllerPath` is retained for compatibility but ignored.

**Optional switch:** open **Tools → Luobei → ClientSim Actors**, tick **Basic locomotion preview**, then click **Save this project**. Stop and enter Play again. Untick and save to return to appearance-only next Play. The switch is project-only, defaults off for absent/legacy settings, and is preserved when changing characters or choosing machine defaults. It does nothing when external characters are disabled.

When enabled and the Robot has no Controller, the plugin assigns its bundled Humanoid controller, disables root motion, and reads ClientSim velocity/local stance to drive idle, walking, running, crouching and a basic airborne loop. Per-player drivers are independent. The driver yields when a consumer replaces/disables the Animator and resumes if its own Controller returns. Robot animation, input and tracking are not modified.

This is a **plugin-provided approximation**, not ClientSim's original animation or full VRChat Avatar simulation. Actions derive from the recorded Quaternius CC0 source, not the VRChat AV3 assets. Directional strafing/backward clips, prone, remote crouch, Station animation and Avatar FX/IK/expressions are not provided. The switch does not force the local body into first-person cameras or calibrate its view point.

Project-owned gameplay may consume `ActiveAnimator` or the per-player API, as a separate adapter. This package does not install a Station or petrification mechanic. Humanoid retargeting and transform-path-bound material/wardrobe animations remain responsibilities of those consumers.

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

# Optional basic animation, project-only and applied next Play:
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py motion-on
python Packages/io.github.tobenot.clientsim-avatar-library/Tools~/actors.py motion-off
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

The above is the machine configuration. A project needs **no file** for inheritance. An optional project override is:

```json
{
  "schemaVersion": 2,
  "mode": "actor",
  "actorId": "my-character",
  "basicLocomotion": false
}
```

Project modes: `inherit`, `actor` with an explicit `actorId`, or `robot`. An optional nonempty `libraryRoot` overrides the machine's library. An empty/omitted library inherits. Prototype-1 selection files remain pinned until explicitly migrated with `use-defaults`; that migration retains the legacy idle path without applying it.

## Candidate verification

The preview.6 switch was exercised in the same Packages consumer through **off → on → off** Play sessions. Off retained the SDK Controller/Animator policy with no motion driver. On used Input System W/Shift/C input through ClientSim, observed walking/running leg cycles and crouch/stand hip movement, kept the remote player isolated, and yielded/resumed when the consumer replaced/restored the Controller. The final off session again had no added Controller/driver. Original project settings were restored byte-for-byte and the run ended in clean Edit mode with Unity exit code 0. This is automated Editor/ClientSim evidence, not physical keyboard, native-client, VR or full Avatar-system validation.

### Earlier appearance-only baseline

The appearance-only candidate was exercised in the existing Packages consumer (Unity 2022.3.22f1, Worlds 3.10.2, Windows/Built-in), with one local and two SDK-created remote players. It retained per-player models/bones and the SDK controller/layer/Animator policy, left the appearance meshes unmodified, handled removal/rejoin, restored Robot providers/renderers, released the shared bundle and reentered Play. It finished in clean Edit mode. The existing `tests/MultiplayerAvatarChecks.cs` records this bounded lifecycle; its separate review camera is appearance evidence, not a claim of first/third-person user interaction or a full Avatar runtime.

The installed Robot had no animation Controller. The replacement therefore also had none. The local Robot layer was MirrorReflection, while remote players used Player. The sample character's package view point differed from the unchanged SDK head tracking by approximately 0.424 m; the loader did not compensate. This is an observed view-point offset, not a measured vertical-only error or a camera-calibration feature to add silently. Temporary stale compiler references to removed source files appeared during initial import; Unity rebuilt its compilation graph and subsequently executed both Play cycles, ending with exit code 0. No error-free-import claim is made.

The optional preview reuses the recorded CC0 motion assets/driver, not the rejected head/body/camera adaptations. Earlier recordings do not establish correctness of the new switch. The plugin does not alter the consumer's input backend.

## Compatibility and limitations

Tested target: **Unity 2022.3.22f1, VRChat Worlds/ClientSim 3.10.2, Windows64, Built-in render pipeline**. This initial manifest pins Worlds `3.10.2` because the serialized binding is version-sensitive; broader SDK versions need explicit verification. Packages must match the Unity version stored in the export metadata. Do not downgrade or upgrade an unrelated SDK installation just to try the plugin; use a compatible project.

The installed ClientSim provider exposes bone reads but not a public custom-avatar setter. The binding uses Unity Editor `SerializedObject` on the SDK's serialized `avatarAnimator` field, then checks the provider. **That seam is version-sensitive, not a stable public VRChat avatar-switch API.** No SDK source is modified and no private reflection is used. Failed loads restore the saved default model.

Historical development exercised external loading in two Worlds and a project-specific Station lifecycle. Those results refer to their recorded earlier versions, not a repeat of Station integration for this candidate.

Not provided: arbitrary SDK/Unity compatibility, native VRChat avatar switching, VR/FBT, Avatar FX/expressions, PhysBones, a full client locomotion runtime, first-person body adaptation, live hot-swap or a generic Station adapter. No automatic avatar-height calibration is performed, so appearance height and SDK tracking height can differ. Uploaded Worlds do not read users' local avatar libraries.

## Build / maintain

```sh
python scripts/build_release.py
python -m unittest discover -s tests -v
```

The default build creates a ZIP with `package.json` at its root, a release `package.json`, `SHA256SUMS`, and a candidate `dist/index.json` with `zipSHA256`. It leaves the public `vpm/index.json` unchanged. Use `--update-listing` only when preparing an authorized release. Generated ZIPs stay out of Git. The listing retains published versions; never delete old release downloads in use by projects.

See [RELEASING.md](RELEASING.md) for the explicit publish steps. No service daemon, project registry, telemetry or cross-device synchronization is installed.

## License

[MIT](LICENSE). Copyright © 2026 LuobeiLetters (tobenot). Dependencies and avatars remain under their own licenses; this repository's MIT license does not relicense VRChat, Unity or third-party appearance assets. See [THIRD-PARTY.md](THIRD-PARTY.md).
