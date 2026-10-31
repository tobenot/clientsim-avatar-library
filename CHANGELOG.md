# Changelog

## 0.2.0-preview.6 (unpublished optional-preview candidate)

- Add a project-only Basic locomotion preview switch, default off and applied next Play, with motion-on / motion-off CLI actions. Character/default selection preserves the choice.
- Off keeps appearance-only SDK policy. On uses recorded Quaternius CC0 Humanoid clips/controller only when the Robot has no Controller, with independent velocity/stance parameter drivers. Existing SDK/project Controllers are not overwritten.
- Keep Robot Animator, original meshes/layers, tracking, eye height and cameras unchanged. Do not restore earlier head/body filtering.
- This is an optional plugin approximation, not official ClientSim animation or full AV3 simulation.
- Exercise off/on/off Play sessions in the existing consumer, with real ClientSim Input System movement, walk/run/crouch/stand bone changes, remote isolation and Controller takeover/resume. Restore original configuration and finish clean Edit.

## 0.2.0-preview.5 (unpublished appearance-only candidate)

- Remove custom locomotion, bundled clips/controller and first-person mesh filtering.
- Inherit the installed Robot controller (including null), Animator settings, appearance transform and layer. Keep the original Animator enabled.
- Do not change tracking, eye height, cameras or meshes. Retain legacy idleControllerPath data without applying it.
- Keep shared external loading, per-player model/bone bindings, ready APIs and Robot restoration.
- Move volatile progress/investigation out of AGENTS.md, leaving stable operating instructions and source navigation.
- Exercise the existing Packages consumer with local/remotes, provider restoration and Play reentry. Record unchanged SDK null controllers, complete appearance meshes and the uncompensated sample view-point offset.

## 0.2.0-preview.4 (unpublished candidate)

- Correct the rejected limbs-only first-person policy: retain chest, abdomen, pelvis and clothing with natural body occlusion.
- Restrict mesh filtering to Head and its descendants. Keep neck/torso geometry rather than cutting it to reveal feet.
- Actual PlayerCamera downward captures show the chest/clothing without face/hair. Verify forward view, separate-camera complete avatar, mesh/bone restoration and generated-mesh cleanup. Crouch body occlusion remains, not a failure to be hidden by deleting torso geometry.

## 0.2.0-preview.3 (unpublished candidate)

- Fix local-avatar invisibility in the actual first-person camera by using PlayerLocal instead of the Robot mesh's MirrorReflection layer.
- Add render-only first-person limbs filtering derived from Humanoid skin weights. Keep original full meshes for other cameras, restore nested render state, and release generated meshes during cleanup.
- Actual PlayerCamera + synthetic mouse/C checks show standing legs/shoes, a clear forward view, and the original full avatar in a separate camera. Standing shoes are partially framed; crouching still has thigh occlusion, not complete visibility of both feet.
- Keep camera culling/FOV/near clip and SDK pitch limit unchanged. No mirror, shadow, VR or full-body first-person claim.

## 0.2.0-preview.2 (unpublished candidate)

- Add bundled Quaternius Standard CC0 Humanoid clips and a default idle/walk/run/crouch controller. No avatar, source FBX or material payload.
- Read ClientSim velocity/local stance each update. Keep movement, input and player creation SDK-owned; root motion is disabled.
- Yield to project controllers, replaced/disabled Animators and local Stations. Keep per-player drivers isolated and report a driver fault once. Remote speed settings are not read through unsupported local-only SDK calls.
- Actual Input System W/Shift/C automation exercised walk/run leg animation, crouch/stand body height, remote isolation and project-controller takeover/resumption in the existing Packages consumer. Includes an 18-second fixed-step engine-camera capture, not human/native-client proof.
- Local crouch tracking/eye alignment, directional strafing/backward motion, prone, remote crouch and arbitrary Station adapters are not claimed.

## 0.2.0-preview.1 (unpublished candidate)

- Apply the selected appearance to all ClientSim-created players, including later joins.
- Independent per-player model/Animator/provider state, with one shared bundle and isolated removal/restoration.
- Keep local camera/eye calibration and legacy APIs local-only. Add `GetAnimator(playerId)`, `PlayerModelReady`, `players[]` and `failedPlayers[]`.
- Find the SDK runtime main object even when it uses hidden/DontSave flags.
- Real Packages consumer checks passed: local plus two remotes, six bones per player, isolated root movement and Humanoid animation, leave/rejoin, Robot restoration, bundle release and Play reentry.
- Scope remains model replacement. No player-spawning, input, networking or game-mechanic implementation. All players share the configured character; per-player selection is not provided.
- Runtime checks temporarily enabled the consumer's Input System and restored its original settings afterwards. No SDK source changes.

## 0.1.0

Initial developer release.

- External self-contained Windows Humanoid appearance packages, loaded only for
  Editor/ClientSim Play sessions.
- One machine/user library and default character; new installed Worlds inherit
  without a project configuration file.
- Optional per-project character/Robot/library overrides; animations stay local
  to each World.
- Selection/settings UI, structured live load status and local Python Agent CLI.
- C# appearance exporter with source-copy stripping, weighted-skin validation and
  recorded bounded bind-matrix repair.
- Editor-only VPM package, deterministic release ZIP and VCC repository listing.

Verification status before the first published release:

- Prototype source was exercised in two existing Unity 2022.3.22f1 / Worlds 3.10.2
  projects using the same external character file.
- One project's custom Station lifecycle, walking, restoration and reentry were
  exercised. The second project evaluated its own Humanoid animation against the
  shared model. This is not two complete Station lifecycle tests.
- Shared defaults, explicit project disable, missing project settings and scoped
  overrides were exercised through the portable CLI against the real Editors.
- The versioned ZIP was installed through official VPM CLI 0.1.28 with Unity
  closed. The reopened consumer loaded the external model from the Editor-only
  package under `Packages`, inherited machine defaults, matched the queried
  provider/API bones and evaluated its own Humanoid animation. This is a packaged
  consumer check, not another complete custom Station lifecycle.
- The initial manifest pins Worlds 3.10.2. Close Unity before VCC/VPM installs:
  native SDK DLL locks can make a package transaction fail even if the old CLI
  exits with code 0. Check installer output and actual installed versions.
- No claim of another character, arbitrary SDK versions, native VRChat, VR/FBT
  or human first-use acceptance.
