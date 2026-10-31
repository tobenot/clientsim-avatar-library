# Third-party dependencies and assets

This version contains the plugin's source, documentation and generated Controller under MIT, and separately licensed CC0 clips for an optional, default-off motion preview.
It does not redistribute Unity, the VRChat SDK, Newtonsoft.Json, avatars, clothing,
textures, shaders, purchased assets or private project files.

- Install Unity and the VRChat Worlds SDK through their normal official channels.
  Those products retain their own terms and licenses.
- Newtonsoft.Json is resolved through Unity's `com.unity.nuget.newtonsoft-json`
  package. Its upstream license is MIT; no DLL or source copy is included here.
- The integration is built against the installed SDK's ClientSim APIs and a
  version-sensitive serialized binding field. It is an independent integration,
  not an official VRChat extension or a stable API guarantee.
- Supply only avatars/assets that you are entitled to use. A local AssetBundle
  export is not permission to redistribute somebody else's character, outfit,
  texture or shader. The plugin's MIT license applies to this plugin, not to
  resources processed by it.

## Optional preview animation assets

`Editor/Locomotion/*.anim` derives from the recorded Quaternius Universal Animation Library Standard in-place Humanoid source. Clips are CC0 1.0, not relicensed MIT. Exact source SHA-256 and selected takes are recorded in `Editor/Locomotion/NOTICE.md`; the supplied dedication is retained byte-for-byte in `QUATERNIUS-LICENSE.txt`. No source FBX, avatar mesh, texture or VRChat AV3 animation assets are bundled. The preview Controller and parameter adapter are plugin code, not an official VRChat animation runtime.

Primary technical references:

- https://vcc.docs.vrchat.com/vpm/packages/
- https://vcc.docs.vrchat.com/vpm/repos/
- https://vcc.docs.vrchat.com/vpm/cli/
- https://creators.vrchat.com/worlds/clientsim/
- https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AssetBundle.LoadFromFile.html
