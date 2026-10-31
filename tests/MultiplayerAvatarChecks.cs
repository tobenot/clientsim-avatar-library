#if UNITY_EDITOR
// Integration check: install only in an authorized compatible World project's Assets/Editor.
// Run with -executeMethod MultiplayerAvatarChecks.Run (no -quit). No scene/assets are saved.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDKBase;
using VRC.SDK3.ClientSim;
using Luobei.ClientSimActors;
using Newtonsoft.Json.Linq;
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class MultiplayerAvatarChecks {
 const string Key="MultiplayerAvatarChecks.";
 static string Out=>SessionState.GetString(Key+"out","");
 static double start,next,stepAt;static int step;static ClientSimPlayer local,remoteA,remoteB;static Animator localAnimator,remoteAnimator;
 static Transform head;static Vector3 headBefore;static float heightBefore;static int removedId,localReady,allReady;
 static readonly List<object> observations=new List<object>();
 static readonly List<string> errors=new List<string>();
 static readonly Dictionary<int,Animator> robots=new Dictionary<int,Animator>();
 static MultiplayerAvatarChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;Application.logMessageReceived+=Log;ExternalActors.ModelReady+=a=>localReady++;ExternalActors.PlayerModelReady+=(p,a)=>allReady++;}
 static void Log(string text,string stack,LogType type){if(Out!=""&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors.Add(text+"\n"+stack);}
 public static void Run(){
  var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-avatarCheckOutput");if(i<0||i+1>=args.Length)throw new Exception("Missing -avatarCheckOutput");
  int sceneArg=Array.IndexOf(args,"-avatarCheckScene");
  if(sceneArg<0||sceneArg+1>=args.Length)throw new Exception("Supply -avatarCheckScene for this consumer");
  string output=args[i+1];Directory.CreateDirectory(output);SessionState.SetString(Key+"out",output);SessionState.SetInt(Key+"cycle",0);SessionState.SetBool(Key+"failed",false);
  SessionState.SetString(Key+"scene",SceneManager.GetActiveScene().path);
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().isDirty)throw new Exception("Expected clean Edit mode");
  EditorSceneManager.OpenScene(args[sceneArg+1]);
  File.WriteAllText(output+"/started.json",JsonUtility.ToJson(new Start{project=ExternalActors.Project,version=ExternalActors.Version,pid=System.Diagnostics.Process.GetCurrentProcess().Id}));
  EditorApplication.isPlaying=true;
 }
 [Serializable] class Start{public string project,version;public int pid;}
 static void Require(bool test,string message){if(!test)throw new Exception(message);}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void BatchDevices(){
#if ENABLE_INPUT_SYSTEM
  if(Application.isBatchMode&&Out!=""){
   if(UnityEngine.InputSystem.Keyboard.current==null)UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
   if(UnityEngine.InputSystem.Mouse.current==null)UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
  }
#endif
 }
 static JObject Snapshot(string label,int expected){
  var s=JObject.FromObject(ExternalActors.Status());Require((string)s["phase"]=="loaded",label+": phase "+s["phase"]+" "+s["error"]);
  var players=(JArray)s["players"];Require(players.Count==expected,label+": wrong player count");
  Require(players.Select(p=>(int)p["animatorId"]).Distinct().Count()==expected,label+": shared animator");
  Require(players.Select(p=>(int)p["instanceId"]).Distinct().Count()==expected,label+": shared instance");
  foreach(var p in players){Require(!(bool)p["defaultRendererVisible"],label+": robot still visible");foreach(var bone in p["bones"])Require((bool)bone["present"]&&(bool)bone["providerMatches"]&&(float)bone["apiError"]<.001f,label+": bone mismatch");}
  observations.Add(new{label,status=s});return s;
 }
 static ClientSimPlayer Spawn(string name,Vector3 position){
  ClientSimMain.SpawnRemotePlayer(name);var api=VRCPlayerApi.AllPlayers.Single(p=>p.displayName==name);var p=api.GetClientSimPlayer();robots[api.playerId]=ExternalActors.Resolve(p);p.transform.position=position;p.transform.rotation=Quaternion.identity;return p;
 }
 static void CheckAppearanceOnly(){
  var details=new List<object>();
  foreach(var api in VRCPlayerApi.AllPlayers){
   var a=ExternalActors.GetAnimator(api.playerId);var robot=robots[api.playerId];
   Require(robot.enabled,"Loader disabled original Robot Animator");
   Require(a.runtimeAnimatorController==robot.runtimeAnimatorController,"Loader invented/replaced SDK controller");
   Require(a.enabled==robot.enabled&&a.applyRootMotion==robot.applyRootMotion&&a.cullingMode==robot.cullingMode&&a.updateMode==robot.updateMode&&a.speed==robot.speed,"Animator policy differs from SDK");
   Require(a.gameObject.layer==robot.gameObject.layer,"Loader changed SDK model layer");
   var manager=api.GetClientSimPlayer().GetAvatarDataProvider() as Component;
   var instance=a.transform;while(instance.parent!=robot.transform.parent&&instance.parent!=null)instance=instance.parent;
   Require(instance.parent==robot.transform.parent,"Model not under original appearance parent");
   Require(Vector3.Distance(instance.localPosition,robot.transform.localPosition)<.001f&&Quaternion.Angle(instance.localRotation,robot.transform.localRotation)<.001f&&Vector3.Distance(instance.localScale,robot.transform.localScale)<.001f,"Loader changed SDK model transform policy");
   var bundle=AssetBundle.GetAllLoadedAssetBundles().Single(b=>b.Contains("actor"));var prefab=bundle.LoadAsset<GameObject>("actor");
   var original=prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);var skins=instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
   Require(original.Length==skins.Length,"Appearance renderer missing");
   for(int i=0;i<skins.Length;i++)Require(skins[i].sharedMesh==original[i].sharedMesh&&skins[i].enabled==original[i].enabled,"Head/body mesh or renderer modified");
   details.Add(new{playerId=api.playerId,controller=a.runtimeAnimatorController?AssetDatabase.GetAssetPath(a.runtimeAnimatorController):null,robotEnabled=robot.enabled,layer=a.gameObject.layer,layerName=LayerMask.LayerToName(a.gameObject.layer),unmodifiedSkins=skins.Length,headPresent=(bool)a.GetBoneTransform(HumanBodyBones.Head)});
  }
  observations.Add(new{label="appearance-only-sdk-policy",players=details});
 }
 static void Advance(){step++;stepAt=EditorApplication.timeSinceStartup;}
 static void Tick(){
  if(Out==""||!EditorApplication.isPlaying||EditorApplication.isCompiling||EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.1;
  if(start==0)start=EditorApplication.timeSinceStartup;
  try{
   Require(EditorApplication.timeSinceStartup-start<65,"Runtime check timeout at step "+step);
   if(!ExternalActors.ActiveAnimator&&step==0)return;
   if(SessionState.GetInt(Key+"cycle",0)==1){Snapshot("play-reentry",1);Require(AssetBundle.GetAllLoadedAssetBundles().Count(b=>b.Contains("actor"))==1,"Bundle not singly loaded");FinishCycle();return;}
   if(step==0){
    Snapshot("local-before-join",1);local=Networking.LocalPlayer.GetClientSimPlayer();localAnimator=ExternalActors.ActiveAnimator;
    var m=local.GetAvatarDataProvider() as Component;robots[local.Player.playerId]=m.GetComponentsInChildren<Animator>(true).Single(a=>a!=localAnimator);
    head=local.GetTrackingProvider().GetTrackingTransform(VRCPlayerApi.TrackingDataType.Head);headBefore=head.localPosition;heightBefore=Resources.FindObjectsOfTypeAll<ClientSimMain>().Single(m=>m.gameObject.scene.IsValid()).HeightManager.GetAvatarEyeHeightAsMeters();
    remoteA=Spawn("Avatar check A",local.transform.position+new Vector3(-1.3f,0,0));remoteB=Spawn("Avatar check B",local.transform.position+new Vector3(1.3f,0,0));Advance();return;
   }
   if(EditorApplication.timeSinceStartup-stepAt<.8)return;
   if(step==1){
    Snapshot("local-plus-two-remotes",3);Require(ExternalActors.ActiveAnimator==localAnimator,"Remote replaced local alias");
    Require(Vector3.Distance(head.localPosition,headBefore)<.001f,"Remote changed local camera");Require(Mathf.Abs(Resources.FindObjectsOfTypeAll<ClientSimMain>().Single(m=>m.gameObject.scene.IsValid()).HeightManager.GetAvatarEyeHeightAsMeters()-heightBefore)<.001f,"Remote changed local eye height");
    Require(localReady==1&&allReady==3,"Wrong local/per-player event counts");
    remoteAnimator=ExternalActors.GetAnimator(remoteA.Player.playerId);
    var localBone=localAnimator.GetBoneTransform(HumanBodyBones.Head).position;var remoteBone=remoteA.Player.GetBonePosition(HumanBodyBones.Head);remoteA.transform.position+=Vector3.right*.25f;
    Require(Vector3.Distance(remoteA.Player.GetBonePosition(HumanBodyBones.Head)-remoteBone,Vector3.right*.25f)<.001f,"Remote bone did not follow its own player");Require(Vector3.Distance(localAnimator.GetBoneTransform(HumanBodyBones.Head).position,localBone)<.001f,"Moving remote moved local skeleton");
    CheckAppearanceOnly();
    Capture();removedId=remoteA.Player.playerId;ClientSimMain.RemovePlayer(remoteA.Player);Advance();return;
   }
   if(step==2){Snapshot("one-remote-left",2);Require(!ExternalActors.GetAnimator(removedId)&&!remoteAnimator,"Removed player retained instance");Require(ExternalActors.ActiveAnimator==localAnimator,"Removal changed local");remoteA=Spawn("Avatar check C",local.transform.position+new Vector3(-1.3f,0,0));Advance();return;}
   if(step==3){
    Snapshot("replacement-joined",3);Require(remoteA.Player.playerId!=removedId,"Unexpected reused ID");Require(localReady==1&&allReady==4,"Duplicate/missing ready event");
    Require(AssetBundle.GetAllLoadedAssetBundles().Count(b=>b.Contains("actor"))==1,"Bundle loaded per player");
    CheckAppearanceOnly();ExternalActors.Cleanup();Require(Vector3.Distance(head.localPosition,headBefore)<.001f,"Cleanup moved tracking head");Require(Mathf.Abs(Resources.FindObjectsOfTypeAll<ClientSimMain>().Single(m=>m.gameObject.scene.IsValid()).HeightManager.GetAvatarEyeHeightAsMeters()-heightBefore)<.001f,"Cleanup changed eye height");foreach(var api in VRCPlayerApi.AllPlayers){var p=api.GetClientSimPlayer();Require(ExternalActors.Resolve(p)==robots[api.playerId],"Robot provider not restored");Require(robots[api.playerId].enabled,"Robot animator disabled after cleanup");Require(robots[api.playerId].GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled),"Robot not visible after cleanup");}
    Require(!Resources.FindObjectsOfTypeAll<Animator>().Any(a=>a.gameObject.scene.IsValid()&&a.name.StartsWith("ExternalActor_")),"Orphan actor root");Advance();return;
   }
   if(step==4){var s=JObject.FromObject(ExternalActors.Status());Require((int)s["boundPlayerCount"]==0&&!ExternalActors.ActiveAnimator,"Cleanup immediately rebound");Require(!AssetBundle.GetAllLoadedAssetBundles().Any(b=>b.Contains("actor")),"Bundle still loaded after cleanup");observations.Add(new{label="cleanup-restored",status=s});FinishCycle();}
  }catch(Exception e){File.WriteAllText(Out+"/failure.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{error=e.ToString(),step,status=ExternalActors.Status(),observations,errors},Newtonsoft.Json.Formatting.Indented));SessionState.SetBool(Key+"failed",true);EditorApplication.isPlaying=false;}
 }
 static void FinishCycle(){Require(errors.Count==0,"Runtime errors: "+string.Join("\n",errors));File.WriteAllText(Out+"/cycle-"+SessionState.GetInt(Key+"cycle",0)+".json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=true,observations,errors},Newtonsoft.Json.Formatting.Indented));EditorApplication.isPlaying=false;}
 static void State(PlayModeStateChange s){
  if(Out=="")return;
  if(s==PlayModeStateChange.EnteredPlayMode){start=0;step=0;stepAt=EditorApplication.timeSinceStartup;}
  if(s!=PlayModeStateChange.EnteredEditMode)return;
  string output=Out;
  if(!SessionState.GetBool(Key+"failed",false)&&SessionState.GetInt(Key+"cycle",0)==0){SessionState.SetInt(Key+"cycle",1);EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;return;}
  EditorApplication.delayCall+=()=>{
   var old=SessionState.GetString(Key+"scene","");if(!string.IsNullOrEmpty(old))EditorSceneManager.OpenScene(old);else EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
   bool ok=!SessionState.GetBool(Key+"failed",false)&&errors.Count==0;
   File.WriteAllText(output+"/finished.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok,version=ExternalActors.Version,playing=EditorApplication.isPlaying,dirty=SceneManager.GetActiveScene().isDirty,scene=SceneManager.GetActiveScene().path,status=ExternalActors.Status(),errors},Newtonsoft.Json.Formatting.Indented));SessionState.EraseString(Key+"out");if(Application.isBatchMode)EditorApplication.Exit(ok?0:1);
  };
 }
 static void Capture(){
  var go=new GameObject("Avatar check review camera");var cam=go.AddComponent<Camera>();cam.transform.position=local.transform.position+new Vector3(0,1.25f,5.2f);cam.transform.LookAt(local.transform.position+new Vector3(0,.8f,0));cam.fieldOfView=42;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.18f,.2f,.23f);
  // Appearance review only: render the avatar layer, not the ClientSim debug menu.
  cam.cullingMask=(1<<localAnimator.gameObject.layer)|(1<<remoteAnimator.gameObject.layer)|(1<<ExternalActors.GetAnimator(remoteB.Player.playerId).gameObject.layer);
  var rt=new RenderTexture(1600,900,24);var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);var previous=RenderTexture.active;
  try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();File.WriteAllBytes(Out+"/three-players.png",tex.EncodeToPNG());}finally{RenderTexture.active=previous;cam.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
 }
}
#endif
