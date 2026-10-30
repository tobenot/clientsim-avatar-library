#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using VRC.SDKBase;
using VRC.SDK3.ClientSim;
using Object=UnityEngine.Object;

namespace Luobei.ClientSimActors {
[Serializable] public class ActorSelection {
 public int schemaVersion=1;public bool enabled;public string libraryRoot="",actorId="",idleControllerPath="";
}
[Serializable] public class ActorPackage {
 public int schemaVersion=1;public string id,displayName,bundleFile="actor.bundle",prefabAsset="actor",animatorPath="",sourceUnityVersion,buildTarget="StandaloneWindows64",renderPipeline="BuiltIn";
 public Vector3 viewPosition;public string[] dependencies=new string[0];
}
[InitializeOnLoad] public static class ExternalActors {
 public const string Version="0.2.0-preview.3";
 public static string Project=>Path.GetFullPath(Application.dataPath+"/..").Replace('\\','/');
 public static string ConfigPath=>Project+"/UserSettings/LuobeiClientSimActor.json";
 public static string Mailbox=>Project+"/UserSettings/LuobeiClientSimActors";
 // Legacy members remain local-player-only. Use GetAnimator/PlayerModelReady for other players.
 public static Animator ActiveAnimator=>bindings.Values.FirstOrDefault(b=>b.isLocal)?.animator;
 public static RuntimeAnimatorController BaseController {get;private set;}
 public static Animator GetAnimator(int playerId)=>bindings.TryGetValue(playerId,out var b)?b.animator:null;
 public static event Action<Animator> ModelReady;
 public static event Action<VRCPlayerApi,Animator> PlayerModelReady;
 sealed class Binding {
  public int id;public bool isLocal;public ClientSimPlayer player;public ClientSimPlayerAvatarManager manager;
  public GameObject instance;public Animator animator,robot;public bool robotEnabled;
  public Renderer[] renderers;public bool[] rendererEnabled;
  public Transform trackingHead;public Vector3 savedHeadLocalPosition;public float oldHeight;public bool heightChanged;
  public ActorLocomotion locomotion;public ActorFirstPerson firstPerson;
 }
 sealed class Failure {public ClientSimPlayer player;public string error;}
 static readonly Dictionary<int,Binding> bindings=new Dictionary<int,Binding>();
 static readonly Dictionary<int,Failure> failures=new Dictionary<int,Failure>();
 static ActorSelection selection;static ActorPackage package;static string phase="edit",error="";
 static AssetBundle bundle;static GameObject prefab;static bool running,prepared;static double nextTick,deadline;
 static VRCPlayerApi[] playerBuffer=new VRCPlayerApi[0];
 static readonly HashSet<int> liveIds=new HashSet<int>();
 static readonly HumanBodyBones[] diagnosticBones={HumanBodyBones.Head,HumanBodyBones.Hips,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot};
 static ExternalActors(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;AssemblyReloadEvents.beforeAssemblyReload+=Cleanup;Directory.CreateDirectory(Mailbox);File.WriteAllText(Mailbox+"/editor.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{project=Project,pid=System.Diagnostics.Process.GetCurrentProcess().Id,version=Version,loadedUtc=DateTime.UtcNow}));}
 public static ActorSelection ReadConfig()=>ActorSettings.Resolve();
 public static void Configure(ActorSelection value)=>ActorSettings.Configure(value);
 static bool IsWithin(string path,string root){return (Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
 public static string PackageDir(ActorSelection s){
  if(!Path.IsPathRooted(s.libraryRoot)||IsWithin(s.libraryRoot,Project))throw new InvalidDataException("Library must be an absolute directory outside the consumer project: "+s.libraryRoot);
  if(!System.Text.RegularExpressions.Regex.IsMatch(s.actorId??"","^[a-zA-Z0-9_-]+$"))throw new InvalidDataException("Invalid actor id");
  return Path.Combine(s.libraryRoot,s.actorId);
 }
 public static ActorPackage ReadPackage(ActorSelection s){
  string dir=PackageDir(s),file=Path.Combine(dir,"actor.json");if(!File.Exists(file))throw new FileNotFoundException("Missing actor metadata",file);
  var p=JsonUtility.FromJson<ActorPackage>(File.ReadAllText(file));
  if(p==null||p.schemaVersion!=1||p.id!=s.actorId)throw new InvalidDataException("Metadata schema/id mismatch: "+file);
  if(p.buildTarget!="StandaloneWindows64"||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)throw new InvalidDataException("Prototype requires Windows64 Editor target");
  if(p.renderPipeline!="BuiltIn"||UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline)throw new InvalidDataException("Prototype requires Built-in render pipeline");
  if(p.sourceUnityVersion!=Application.unityVersion)throw new InvalidDataException("Bundle Unity version differs: "+p.sourceUnityVersion+" vs "+Application.unityVersion);
  if(p.dependencies!=null&&p.dependencies.Length!=0)throw new InvalidDataException("Prototype accepts self-contained bundles only");
  var b=Path.GetFullPath(Path.Combine(dir,p.bundleFile??""));if(!IsWithin(b,dir)||!File.Exists(b))throw new FileNotFoundException("Missing/unsafe bundle",b);
  if(string.IsNullOrEmpty(p.prefabAsset)||p.viewPosition.y<=0)throw new InvalidDataException("Missing prefab or invalid local-space view position");return p;
 }
 public static object List(string libraryRoot=null){var root=libraryRoot??ReadConfig().libraryRoot;if(!Directory.Exists(root))return new object[0];return Directory.GetDirectories(root).OrderBy(x=>x).Select(dir=>{try{var c=new ActorSelection{libraryRoot=root,actorId=Path.GetFileName(dir)};var p=ReadPackage(c);return (object)new{id=p.id,name=p.displayName,ready=true,error=""};}catch(Exception e){return new{id=Path.GetFileName(dir),name="",ready=false,error=e.Message};}}).ToArray();}
 public static object Status(){
  var s=ReadConfig();var local=bindings.Values.FirstOrDefault(b=>b.isLocal);var a=local?.animator;
  return new{version=Version,project=Project,pid=System.Diagnostics.Process.GetCurrentProcess().Id,enabled=s.enabled,selectedActor=s.actorId,settings=ActorSettings.Snapshot(),loadedActor=local!=null?package?.id:"",phase,error,playing=EditorApplication.isPlaying,
   animator=a?a.name:null,animatorId=a?a.GetInstanceID():0,avatar=a&&a.avatar?a.avatar.name:null,playerId=local?.id??0,
   controller=a?AssetDatabase.GetAssetPath(a.runtimeAnimatorController):null,defaultRendererVisible=DefaultVisible(local),eyeError=EyeError(local),
   bundlePath=package!=null&&selection!=null?Path.Combine(PackageDir(selection),package.bundleFile):null,bones=BoneStatus(local),
   boundPlayerCount=bindings.Count,players=bindings.Values.OrderBy(b=>b.id).Select(b=>new{playerId=b.id,isLocal=b.isLocal,playerName=b.player&&b.player.Player!=null?b.player.Player.displayName:null,loadedActor=package?.id,animatorId=b.animator?b.animator.GetInstanceID():0,instanceId=b.instance?b.instance.GetInstanceID():0,locomotion=b.locomotion?.Status(),defaultRendererVisible=DefaultVisible(b),eyeError=EyeError(b),bones=BoneStatus(b)}).ToArray(),
   failedPlayers=failures.OrderBy(kv=>kv.Key).Select(kv=>new{playerId=kv.Key,error=kv.Value.error}).ToArray()};
 }
 static bool DefaultVisible(Binding b)=>b?.renderers!=null&&b.renderers.Any(r=>r&&r.enabled);
 static float EyeError(Binding b)=>b!=null&&b.isLocal&&b.trackingHead&&b.instance&&package!=null?Vector3.Distance(b.trackingHead.position,b.instance.transform.TransformPoint(package.viewPosition)):-1f;
 static object BoneStatus(Binding b){
  if(b==null||!b.animator||!b.player)return null;
  return diagnosticBones.Select(bone=>{var t=b.animator.GetBoneTransform(bone);return new{bone=bone.ToString(),present=(bool)t,providerMatches=t&&b.player.GetAvatarDataProvider().GetBoneTransform(bone)==t,apiError=t?Vector3.Distance(b.player.Player.GetBonePosition(bone),t.position):-1f};}).ToArray();
 }
 public static Animator Resolve(ClientSimPlayer p){return p?.GetAvatarDataProvider()?.GetBoneTransform(HumanBodyBones.Hips)?.GetComponentInParent<Animator>();}
 static void State(PlayModeStateChange s){
  if(s==PlayModeStateChange.EnteredPlayMode){
   Cleanup();error="";
   try{selection=ReadConfig();running=selection.enabled;phase=running?"waiting-player":"default-robot";deadline=EditorApplication.timeSinceStartup+30;}
   catch(Exception e){phase="failed-default-restored";error=e.ToString();WriteStatus();}
  }
  if(s==PlayModeStateChange.ExitingPlayMode)Cleanup();
  if(s==PlayModeStateChange.EnteredEditMode){phase="edit";WriteStatus();}
 }
 static void Tick(){
  if(EditorApplication.isPlaying&&!EditorApplication.isCompiling)foreach(var b in bindings.Values)b.locomotion?.Update();
  if(EditorApplication.timeSinceStartup<nextTick)return;nextTick=EditorApplication.timeSinceStartup+.2;
  if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
  if(EditorApplication.isPlaying&&running){
   if(Networking.LocalPlayer!=null&&Networking.IsNetworkSettled){
    try{if(!prepared)Prepare();ReconcilePlayers();}
    catch(Exception e){error=e.ToString();Cleanup();phase="failed-default-restored";Debug.LogError("ExternalActors: "+error);WriteStatus();File.Copy(Mailbox+"/status.json",Mailbox+"/last-failed.json",true);}
   }else if(!prepared&&EditorApplication.timeSinceStartup>deadline){running=false;phase="failed-default-restored";error="ClientSim LocalPlayer not ready within 30 seconds";WriteStatus();}
  }
  ProcessMailbox();
 }
 // SDK 3.10.2's event dispatcher accessor is internal. Reconcile its public player
 // roster at 5 Hz instead of reflection, patching SDK code, or creating our own players.
 static void ReconcilePlayers(){
  int count=VRCPlayerApi.GetPlayerCount();if(playerBuffer.Length<count)playerBuffer=new VRCPlayerApi[count];
  Array.Clear(playerBuffer,0,playerBuffer.Length);VRCPlayerApi.GetPlayers(playerBuffer);liveIds.Clear();
  foreach(var api in playerBuffer)if(api!=null)liveIds.Add(api.playerId);
  bool changed=false;
  foreach(var b in bindings.Values.ToArray())if(!liveIds.Contains(b.id)||!b.player||!b.instance){Restore(b);bindings.Remove(b.id);changed=true;}
  foreach(var id in failures.Keys.ToArray())if(!liveIds.Contains(id)){failures.Remove(id);changed=true;}
  // Bind local first so its initial eye-height adjustment precedes remote model placement.
  foreach(var api in playerBuffer.Where(p=>p!=null).OrderByDescending(p=>p.isLocal)){
   var target=api.GetClientSimPlayer();if(!target)continue;
   if(bindings.TryGetValue(api.playerId,out var previous)){
    if(previous.player==target)continue;Restore(previous);bindings.Remove(api.playerId);changed=true;
   }
   if(failures.TryGetValue(api.playerId,out var failure)&&failure.player==target)continue;
   failures.Remove(api.playerId);
   try{var b=Bind(target);bindings.Add(b.id,b);NotifyReady(b);}
   catch(Exception e){failures[api.playerId]=new Failure{player=target,error=e.ToString()};Debug.LogError("ExternalActors player "+api.playerId+": "+e);}
   changed=true;
  }
  phase=failures.Count>0?(bindings.Count>0?"partially-loaded":"failed-default-restored"):(bindings.Count>0?"loaded":"waiting-player");
  error=failures.Count>0?string.Join("\n",failures.Select(kv=>"Player "+kv.Key+": "+kv.Value.error)):"";
  if(changed){WriteStatus();File.Copy(Mailbox+"/status.json",Mailbox+(failures.Count>0?"/last-failed.json":"/last-loaded.json"),true);}
 }
 static ClientSimMain FindMain()=>Resources.FindObjectsOfTypeAll<ClientSimMain>().FirstOrDefault(m=>m.gameObject.scene.IsValid());
 static void SetAnimator(ClientSimPlayerAvatarManager target,Animator value){
  // Official installed ClientSim source serializes this field but has no public setter.
  var serialized=new SerializedObject(target);var prop=serialized.FindProperty("avatarAnimator");
  if(prop==null||prop.propertyType!=SerializedPropertyType.ObjectReference)throw new NotSupportedException("ClientSim avatarAnimator serialized seam unavailable");
  prop.objectReferenceValue=value;serialized.ApplyModifiedPropertiesWithoutUndo();
 }
 static void Prepare(){
  package=ReadPackage(selection);phase="loading";
  bundle=AssetBundle.LoadFromFile(Path.Combine(PackageDir(selection),package.bundleFile));if(!bundle)throw new InvalidDataException("AssetBundle.LoadFromFile returned null");
  prefab=bundle.LoadAsset<GameObject>(package.prefabAsset);if(!prefab)throw new InvalidDataException("Prefab not found: "+package.prefabAsset);
  var at=string.IsNullOrEmpty(package.animatorPath)?prefab.transform:prefab.transform.Find(package.animatorPath);var a=at?at.GetComponent<Animator>():null;
  if(!a||!a.avatar||!a.avatar.isHuman||!a.avatar.isValid)throw new InvalidDataException("Loaded prefab has no valid Humanoid at animatorPath");
  if(prefab.GetComponentsInChildren<MonoBehaviour>(true).Length>0)throw new InvalidDataException("Appearance package must not require MonoBehaviour scripts");
  BaseController=string.IsNullOrEmpty(selection.idleControllerPath)?null:AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(selection.idleControllerPath);
  if(!string.IsNullOrEmpty(selection.idleControllerPath)&&!BaseController)throw new InvalidDataException("Project idle controller not found: "+selection.idleControllerPath);
  if(!BaseController)BaseController=ActorLocomotion.DefaultController();
  prepared=true;
 }
 static Binding Bind(ClientSimPlayer target){
  var b=new Binding{id=target.Player.playerId,isLocal=target.Player.isLocal,player=target};
  try{
   b.manager=target.GetAvatarDataProvider() as ClientSimPlayerAvatarManager;if(!b.manager)throw new NotSupportedException("Installed player uses another Avatar provider");
   b.robot=Resolve(target);if(!b.robot)throw new InvalidDataException("Default Humanoid Animator missing");
   b.robotEnabled=b.robot.enabled;b.renderers=b.robot.GetComponentsInChildren<Renderer>(true);b.rendererEnabled=b.renderers.Select(r=>r.enabled).ToArray();
   b.instance=Object.Instantiate(prefab);b.instance.SetActive(false);b.instance.name="ExternalActor_"+package.id+"_Player"+b.id;b.instance.hideFlags=HideFlags.DontSave;
   var at=string.IsNullOrEmpty(package.animatorPath)?b.instance.transform:b.instance.transform.Find(package.animatorPath);b.animator=at.GetComponent<Animator>();
   b.instance.transform.SetParent(b.manager.transform,false);b.instance.transform.localPosition=Vector3.zero;b.instance.transform.localRotation=Quaternion.identity;
   b.instance.transform.localScale=Vector3.one/b.manager.transform.lossyScale.y;
   var a=b.animator;a.runtimeAnimatorController=BaseController;a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.enabled=true;
   int modelLayer=b.isLocal?LayerMask.NameToLayer("PlayerLocal"):b.robot.gameObject.layer;
   if(modelLayer<0)throw new InvalidOperationException("ClientSim PlayerLocal layer missing");
   foreach(var t in b.instance.GetComponentsInChildren<Transform>(true)){t.gameObject.layer=modelLayer;t.gameObject.hideFlags=HideFlags.DontSave;}
   foreach(var skin in b.instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true;
   b.instance.SetActive(true);a.Rebind();if(BaseController)a.Update(0);
   SetAnimator(b.manager,a);
   if(b.manager.GetBoneTransform(HumanBodyBones.Hips)!=a.GetBoneTransform(HumanBodyBones.Hips))throw new InvalidOperationException("Avatar provider did not accept new Animator");
   foreach(var r in b.renderers)r.enabled=false;b.robot.enabled=false;
   // Remote prefab has no local tracking/input systems. Never access those here.
   if(b.isLocal){
    b.trackingHead=target.GetTrackingProvider()?.GetTrackingTransform(VRCPlayerApi.TrackingDataType.Head);if(b.trackingHead)b.savedHeadLocalPosition=b.trackingHead.localPosition;
    var main=FindMain();if(main){b.oldHeight=main.HeightManager.GetAvatarEyeHeightAsMeters();b.heightChanged=true;main.HeightManager.SetAvatarEyeHeightByMeters(package.viewPosition.y);}
    b.instance.transform.localScale=Vector3.one/b.manager.transform.lossyScale.y;
    if(b.trackingHead)b.trackingHead.position=b.instance.transform.TransformPoint(package.viewPosition);
   }
   if(b.isLocal)b.firstPerson=new ActorFirstPerson(target,a);
   b.locomotion=new ActorLocomotion(target,a,BaseController);
   return b;
  }catch{Restore(b);throw;}
 }
 static void NotifyReady(Binding b){
  // A consumer callback failure must not roll back a successful player binding.
  if(b.isLocal&&ModelReady!=null)foreach(Action<Animator> callback in ModelReady.GetInvocationList())try{callback(b.animator);}catch(Exception e){Debug.LogException(e);}
  if(PlayerModelReady!=null)foreach(Action<VRCPlayerApi,Animator> callback in PlayerModelReady.GetInvocationList())try{callback(b.player.Player,b.animator);}catch(Exception e){Debug.LogException(e);}
 }
 static void Restore(Binding b){
  try{
   b.firstPerson?.Dispose();b.locomotion?.Dispose();
   if(b.manager&&b.robot)SetAnimator(b.manager,b.robot);
  }finally{
   if(b.robot)b.robot.enabled=b.robotEnabled;
   if(b.renderers!=null)for(int i=0;i<b.renderers.Length;i++)if(b.renderers[i])b.renderers[i].enabled=b.rendererEnabled[i];
   if(b.trackingHead)b.trackingHead.localPosition=b.savedHeadLocalPosition;
   var main=b.heightChanged?FindMain():null;if(main&&main.HeightManager!=null)main.HeightManager.SetAvatarEyeHeightByMeters(b.oldHeight);
   b.heightChanged=false;if(b.instance)Object.DestroyImmediate(b.instance);
  }
 }
 public static void Cleanup(){
  running=false;
  foreach(var b in bindings.Values.ToArray())try{Restore(b);}catch(Exception e){Debug.LogException(e);}
  bindings.Clear();failures.Clear();liveIds.Clear();playerBuffer=new VRCPlayerApi[0];
  if(bundle)bundle.Unload(true);bundle=null;prefab=null;BaseController=null;package=null;prepared=false;
  if(EditorApplication.isPlaying)phase="default-robot";
 }
 static void WriteStatus(){Directory.CreateDirectory(Mailbox);File.WriteAllText(Mailbox+"/status.json",Newtonsoft.Json.JsonConvert.SerializeObject(Status(),Newtonsoft.Json.Formatting.Indented));}
 [Serializable] class Request{public string id,action,project,actorId,libraryRoot;public int pid;public bool enabled=true;}
 static void ProcessMailbox(){
  var file=Mailbox+"/request.json";if(!File.Exists(file))return;var q=JsonUtility.FromJson<Request>(File.ReadAllText(file));
  if(q==null||!System.Text.RegularExpressions.Regex.IsMatch(q.id??"","^[a-z0-9-]{1,80}$"))return;
  var dir=Mailbox+"/"+q.id;if(File.Exists(dir+"/started.json"))return;Directory.CreateDirectory(dir);File.WriteAllText(dir+"/started.json",JsonUtility.ToJson(q));
  try{
   if(q.project!=Project||q.pid!=System.Diagnostics.Process.GetCurrentProcess().Id)throw new InvalidOperationException("Project/PID mismatch");
   object result;
   switch(q.action){
    case "list":result=List(q.libraryRoot);break;
    case "status":result=Status();break;
    case "settings":result=ActorSettings.Snapshot();break;
    case "machine-set":ActorSettings.SaveMachine(new ActorMachineDefaults{enabled=q.enabled,libraryRoot=q.libraryRoot,actorId=q.actorId});result=ActorSettings.Snapshot();break;
    case "use-defaults":ActorSettings.UseDefaults();result=Status();break;
    case "validate":result=Newtonsoft.Json.Linq.JObject.Parse(JsonUtility.ToJson(ReadPackage(ReadConfig())));break;
    case "select":ActorSettings.Select(q.actorId,q.libraryRoot);result=Status();break;
    case "disable":ActorSettings.Disable();result=Status();break;
    default:throw new InvalidOperationException("Unknown actor action: "+q.action);
   }
   File.WriteAllText(dir+"/result.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=true,id=q.id,result},Newtonsoft.Json.Formatting.Indented));
  }catch(Exception e){File.WriteAllText(dir+"/result.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=false,id=q.id,error=e.ToString()},Newtonsoft.Json.Formatting.Indented));}
 }
}
public class ExternalActorsWindow:EditorWindow {
 ActorProjectOverrides project;ActorMachineDefaults machine;string message="";bool advanced,editMachine;Vector2 scroll;
 [MenuItem("Tools/Luobei/ClientSim Actors")]public static void Open(){GetWindow<ExternalActorsWindow>("ClientSim Actors");}
 void OnEnable(){Reload();}
 void Reload(){try{project=ActorSettings.ReadProject();machine=ActorSettings.ReadMachine();}catch(Exception e){message=e.Message;}}
 void Act(Action action){try{action();message="Saved. Applied next Play.";Reload();}catch(Exception e){message=e.Message;}}
 static string Folder(string label,string path){EditorGUILayout.BeginHorizontal();path=EditorGUILayout.TextField(label,path);if(GUILayout.Button("Browse",GUILayout.Width(65))){var chosen=EditorUtility.OpenFolderPanel(label,path,"");if(!string.IsNullOrEmpty(chosen))path=chosen;}EditorGUILayout.EndHorizontal();return path;}
 static string Character(string root,string current){
  var ids=Directory.Exists(root)?Directory.GetDirectories(root).Select(Path.GetFileName).OrderBy(x=>x).ToArray():new string[0];
  if(ids.Length==0)return EditorGUILayout.TextField("Character ID",current);
  // Keep an invalid or removed selection visible; don't silently choose another actor.
  var options=new[]{string.IsNullOrEmpty(current)?"Choose character":"Current: "+current}.Concat(ids).ToArray();
  int pick=EditorGUILayout.Popup("Character",0,options);return pick>0?ids[pick-1]:current;
 }
 void OnGUI(){
  if(project==null||machine==null){EditorGUILayout.HelpBox(message,MessageType.Error);if(GUILayout.Button("Reload"))Reload();return;}
  scroll=EditorGUILayout.BeginScrollView(scroll);
  EditorGUILayout.LabelField("ClientSim Actors",EditorStyles.boldLabel);
  EditorGUILayout.HelpBox("One library + default character for all installed projects on this machine/user. Changes apply next Play.",MessageType.Info);
  using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
   int mode=project.mode=="actor"?1:project.mode=="robot"?2:0;
   project.mode=new[]{"inherit","actor","robot"}[EditorGUILayout.Popup("This project",mode,new[]{"Use machine default","Use another character","Use default Robot"})];
   var effective=new ActorSelection{enabled=project.mode=="actor"||(project.mode=="inherit"&&machine.enabled),actorId=project.mode=="actor"?project.actorId:machine.actorId,libraryRoot=string.IsNullOrWhiteSpace(project.libraryRoot)?machine.libraryRoot:project.libraryRoot};
   EditorGUILayout.LabelField("Effective character",effective.enabled?effective.actorId:"Default Robot");
   EditorGUILayout.LabelField("Library",effective.libraryRoot,EditorStyles.wordWrappedLabel);
   if(project.mode=="actor")project.actorId=Character(effective.libraryRoot,project.actorId);
   if(ActorSettings.Legacy)EditorGUILayout.HelpBox("Old project settings are pinned. Use machine default to inherit future changes; project animations are preserved.",MessageType.Warning);
   if(GUILayout.Button("Save this project"))Act(()=>ActorSettings.SaveProject(project));
   if(GUILayout.Button("Use machine default (keep project animations)"))Act(()=>ActorSettings.UseDefaults());
   advanced=EditorGUILayout.Foldout(advanced,"Project animation / optional library override");
   if(advanced){
    var controller=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(project.idleControllerPath??"");
    var selected=(RuntimeAnimatorController)EditorGUILayout.ObjectField("Idle controller",controller,typeof(RuntimeAnimatorController),false);
    if(selected!=controller)project.idleControllerPath=selected?AssetDatabase.GetAssetPath(selected):"";
    EditorGUILayout.HelpBox("Animations belong to this project. No controller means no additional idle animation. Leave library override empty to inherit.",MessageType.Info);
    project.libraryRoot=Folder("Library override",project.libraryRoot);
   }
   EditorGUILayout.Space();editMachine=EditorGUILayout.Foldout(editMachine,"Machine defaults — configure once");
   if(editMachine){
    EditorGUILayout.HelpBox("Affects installed projects that inherit defaults, next Play. Explicit project overrides stay unchanged.",MessageType.Info);
    machine.enabled=EditorGUILayout.Toggle("Use external character",machine.enabled);
    machine.libraryRoot=Folder("Library folder",machine.libraryRoot);machine.actorId=Character(machine.libraryRoot,machine.actorId);
    if(GUILayout.Button("Save machine defaults"))Act(()=>ActorSettings.SaveMachine(machine));
   }
  }
  if(!string.IsNullOrEmpty(message))EditorGUILayout.HelpBox(message,MessageType.Info);
  try{var status=Newtonsoft.Json.Linq.JObject.FromObject(ExternalActors.Status());EditorGUILayout.LabelField("Actual load",status.Value<string>("phase")+" / "+status.Value<string>("loadedActor"));if(!string.IsNullOrEmpty(status.Value<string>("error")))EditorGUILayout.HelpBox(status.Value<string>("error"),MessageType.Error);
   diagnostics=EditorGUILayout.Foldout(diagnostics,"Agent / diagnostic JSON");if(diagnostics)EditorGUILayout.TextArea(status.ToString());
  }catch(Exception e){EditorGUILayout.HelpBox(e.Message,MessageType.Error);}
  EditorGUILayout.EndScrollView();
 }
 bool diagnostics;
}
}
#endif
