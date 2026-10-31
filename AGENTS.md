# ClientSim Avatar Library — agent entry

Editor-only loader for external Humanoid appearance packages shared across Unity World projects.

## Documentation

- [README.md](README.md): installation, configuration, compatibility and usage.
- [CHANGELOG.md](CHANGELOG.md): version history.
- [RELEASING.md](RELEASING.md): packaging and publication.
- Project progress, decisions, blockers and next actions belong in the task's existing Roadmap and reports, not this file.

## Operating instructions

Keep one installed copy of `io.github.tobenot.clientsim-avatar-library`, without duplicate scripts in Assets. Check the consumer's SDK and Unity compatibility before changing dependencies. Do not change SDK versions automatically.

Configure the external library once per machine/OS user. Machine settings use .NET LocalApplicationData: `%LOCALAPPDATA%/Luobei/ClientSimActors/settings.json` on Windows. Optional project overrides use `UserSettings/LuobeiClientSimActor.json`. Do not commit absolute machine paths or copy character payloads into consumers.

Use `Tools~/actors.py` with local Python 3 on the machine/user running Unity. It uses the standard library and does not launch Unity or enter Play. UI: **Tools → Luobei → ClientSim Actors**.

```sh
python /path/to/actors.py machine-set --project /path/to/World --library /absolute/external/CharacterLibrary --actor my-character
# From the consumer project directory:
python /path/to/actors.py settings
python /path/to/actors.py list
python /path/to/actors.py status
python /path/to/actors.py select --actor another-character
python /path/to/actors.py disable
python /path/to/actors.py use-defaults
```

Replace appearance only. Leave animation, player creation, input, movement, interactions and camera behavior under ClientSim ownership. Project-specific gameplay adapters stay separate from the generic loader. Keep model instances and Animators independent per player and keep the shared bundle outside the consumer.

## Source map

- `Editor/ActorSettings.cs`: machine defaults and project configuration.
- `Editor/ExternalActors.cs`: loading, per-player binding, API and mailbox.
- `Editor/ExternalActorExport.cs`: appearance export.
- `Tools~/actors.py`: portable client.
- `tests/`: development checks, not consumer runtime dependencies.

Assembly: `Luobei.ClientSimAvatarLibrary.Editor`. Local-player API: `ExternalActors.ActiveAnimator`, `ModelReady(Animator)`. Per-player API: `GetAnimator(playerId)`, `PlayerModelReady(VRCPlayerApi, Animator)`. The SDK's serialized `avatarAnimator` binding is version-sensitive, not a guaranteed public avatar-switch API.

## State and request recovery

Configuration selections do not prove loading. During authorized Play inspect `phase`, `loadedActor`, `players[]`, `failedPlayers[]` and bone-provider matches. `validate` and `list.ready` check metadata and file compatibility, not live behavior.

Mailbox: `<project>/UserSettings/LuobeiClientSimActors/`. `editor.json` identifies the project, PID and plugin version. Requests bind to that identity and return `<request-id>/result.json`. Configuration writes require Edit mode and apply next Play.

Reconcile the project's single pending slot before sending another request there. On timeout read the original receipt or reuse `--request-id ID`, rather than repeating an uncertain write under a new ID. Separate projects have separate mailboxes.

Keep private character payloads and device-specific transport out of the public package. Publication follows `RELEASING.md` and its required authorization.
