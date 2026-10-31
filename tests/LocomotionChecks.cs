#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VRC.SDKBase;
using VRC.SDK3.ClientSim;
using Luobei.ClientSimActors;
using Newtonsoft.Json.Linq;
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class LocomotionChecks {
 const string Key="ActorMotionCheck.";
 static string Output=>SessionState.GetString(Key+"output","");
 static int frame=-1,stage=-1,count;static float started,readyTime;static double deadline;
 static ClientSimPlayer player;static Animator actor;static Camera camera;static RenderTexture rt;static Texture2D tex;static Keyboard keyboard;
 static InputSettings originalInput,batchInput;
 static RuntimeAnimatorController baseline;static Animator remoteActor;static Vector3 remoteBefore;static bool ready,done;
 static readonly List<object> samples=new List<object>();static readonly List<string> errors=new List<string>();
 static readonly Dictionary<string,List<float>> hips=new Dictionary<string,List<float>>(),legs=new Dictionary<string,List<float>>(),speeds=new Dictionary<string,List<float>>();
 static readonly string[] names={"idle","walk","run","stop","crouch","crouch-walk","stand","custom","resume"};
 static readonly float[] ends={1.5f,4,6.5f,8,10.5f,13,15,16.5f,18};
 static LocomotionChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;Application.logMessageReceived+=(m,s,t)=>{if(Output!=""&&(t==LogType.Error||t==LogType.Exception||t==LogType.Assert))errors.Add(m+"\n"+s);};}
 public static void Run(){
  var args=Environment.GetCommandLineArgs();string output=args[Array.IndexOf(args,"-motionReportDir")+1];Directory.CreateDirectory(output);Directory.CreateDirectory(output+"/frames");
  SessionState.SetString(Key+"output",output);SessionState.SetString(Key+"scene",SceneManager.GetActiveScene().path);
  SessionState.SetBool(Key+"configExists",File.Exists(ExternalActors.ConfigPath));
  SessionState.SetString(Key+"config",File.Exists(ExternalActors.ConfigPath)?Convert.ToBase64String(File.ReadAllBytes(ExternalActors.ConfigPath)):"");
  SessionState.SetInt(Key+"cycle",0);SessionState.SetBool(Key+"failed",false);
  Assert(!ActorSettings.ReadProject().basicLocomotion,"Consumer should start with preview off");
  Assert(!ActorSettings.Resolve(new ActorProjectOverrides(),ActorSettings.ReadMachine()).basicLocomotion,"Missing setting defaults on");
  if(SceneManager.GetActiveScene().isDirty)throw new Exception("Scene dirty");
  EditorSceneManager.OpenScene("Assets/Luobei/ProgressivePetrification/Scenes/DemoLean.unity");EditorApplication.isPlaying=true;
 }
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Devices(){
  if(Output=="")return;
  // This batch has no Game View focus. Use an in-memory settings clone only.
  if(SessionState.GetInt(Key+"cycle",0)==1){
   originalInput=InputSystem.settings;batchInput=Object.Instantiate(originalInput);batchInput.hideFlags=HideFlags.HideAndDontSave;InputSystem.settings=batchInput;
   batchInput.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
   batchInput.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
  }
  if(Keyboard.current==null)InputSystem.AddDevice<Keyboard>();if(Mouse.current==null)InputSystem.AddDevice<Mouse>();
 }
 static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
 static void Keys(params Key[] keys){InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));}
 static void Add(Dictionary<string,List<float>> d,string k,float v){if(!d.ContainsKey(k))d[k]=new List<float>();d[k].Add(v);}
 static void Tick(){
  if(Output==""||!EditorApplication.isPlaying||done||EditorApplication.isCompiling)return;
  if(deadline==0)deadline=EditorApplication.timeSinceStartup+100;
  try{
   Assert(EditorApplication.timeSinceStartup<deadline,"Timed out");
   if(!ready){
    actor=ExternalActors.ActiveAnimator;if(!actor||!Networking.IsNetworkSettled)return;
    if(readyTime==0){readyTime=Time.time;return;}if(Time.time-readyTime<1)return;
    player=Networking.LocalPlayer.GetClientSimPlayer();baseline=actor.runtimeAnimatorController;
    if(SessionState.GetInt(Key+"cycle",0)!=1){CheckDisabled();return;}
    Assert(ActorSettings.Resolve().basicLocomotion,"On setting not resolved");
    Assert(baseline&&baseline.name=="DefaultLocomotion","Default controller not selected");
    keyboard=Keyboard.current;Assert(keyboard!=null,"No keyboard");
    foreach(var menu in Resources.FindObjectsOfTypeAll<ClientSimMenu>().Where(m=>m.gameObject.scene.IsValid()))menu.CloseMenu();
    var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Motion check floor";floor.transform.position=new Vector3(40,-.5f,40);floor.transform.localScale=new Vector3(150,1,150);
    player.Player.TeleportTo(new Vector3(40,.05f,40),Quaternion.identity);
    ClientSimMain.SpawnRemotePlayer("Motion isolation");
    camera=new GameObject("Motion review camera").AddComponent<Camera>();camera.enabled=false;camera.fieldOfView=40;
    camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.15f,.18f,.22f);camera.cullingMask=1<<actor.gameObject.layer;
    rt=new RenderTexture(960,720,24);tex=new Texture2D(960,720,TextureFormat.RGB24,false);camera.targetTexture=rt;
    Time.captureFramerate=24;started=Time.time;ready=true;return;
   }
   if(!remoteActor){var other=VRCPlayerApi.AllPlayers.FirstOrDefault(p=>!p.isLocal);if(other==null||!ExternalActors.GetAnimator(other.playerId))return;remoteActor=ExternalActors.GetAnimator(other.playerId);started=Time.time;}
   if(frame==Time.frameCount)return;frame=Time.frameCount;
   float elapsed=Time.time-started;int current=Array.FindIndex(ends,end=>elapsed<end);
   if(current<0){Complete();return;}
   if(current!=stage){
    stage=current;
    switch(names[stage]){
     case "walk":Keys(UnityEngine.InputSystem.Key.W);break;
     case "run":Keys(UnityEngine.InputSystem.Key.W,UnityEngine.InputSystem.Key.LeftShift);break;
     case "crouch":Keys(UnityEngine.InputSystem.Key.C);break;
     case "crouch-walk":Keys(UnityEngine.InputSystem.Key.W);break;
     case "stand":Keys(UnityEngine.InputSystem.Key.C);break;
     case "custom":Keys();actor.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Luobei/ProgressivePetrification/Animation/PetrificationPose14.controller");break;
     case "resume":Keys();actor.runtimeAnimatorController=baseline;break;
     default:Keys();break;
    }
   }
   // Release toggle keys after one processed frame, rather than holding a keyboard shortcut.
   float start=stage==0?0:ends[stage-1];if((names[stage]=="crouch"||names[stage]=="stand")&&elapsed-start>.15f)Keys();
   var s=JObject.FromObject(ExternalActors.Status());var local=s["players"].Single(p=>(bool)p["isLocal"]);
   var remotes=s["players"].Where(p=>!(bool)p["isLocal"]).ToArray();Assert(remotes.Length==1,"Remote not bound");
   remoteActor=ExternalActors.GetAnimator((int)remotes[0]["playerId"]);
   if(count==0)remoteBefore=remoteActor.transform.position;else Assert(Vector3.Distance(remoteBefore,remoteActor.transform.position)<.001f,"Local input moved remote");
   var hip=actor.GetBoneTransform(HumanBodyBones.Hips);var thigh=actor.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
   float h=hip.position.y-player.Player.GetPosition().y,angle=Quaternion.Angle(Quaternion.identity,thigh.localRotation);
   float speed=(float)local["locomotion"]["speed"];
   if(elapsed-start>.5f){Add(hips,names[stage],h);Add(legs,names[stage],angle);Add(speeds,names[stage],speed);}
   samples.Add(new{frame=count,time=elapsed,stage=names[stage],position=new{x=player.Player.GetPosition().x,y=player.Player.GetPosition().y,z=player.Player.GetPosition().z},hipHeight=h,legAngle=angle,trackingHeight=player.GetTrackingProvider().GetTrackingTransform(VRCPlayerApi.TrackingDataType.Head).position.y-player.Player.GetPosition().y,status=local,remoteMode=remotes[0]["locomotion"]?["mode"]});
   camera.transform.position=player.Player.GetPosition()+new Vector3(2.6f,1.15f,3.4f);camera.transform.LookAt(player.Player.GetPosition()+new Vector3(0,.8f,0));
   camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,960,720),0,0);tex.Apply();if(!File.Exists(Output+"/frames/"+names[stage]+".png")&&elapsed-start>.7f)File.WriteAllBytes(Output+"/frames/"+names[stage]+".png",tex.EncodeToPNG());RenderTexture.active=old;count++;
  }catch(Exception e){Fail(e);}
 }
 static void CheckDisabled(){
  var robot=(player.GetAvatarDataProvider() as Component).GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>a!=actor);
  Assert(robot&&robot.enabled,"Robot disabled");
  Assert(actor.runtimeAnimatorController==robot.runtimeAnimatorController,"Off replaced SDK controller");
  Assert(actor.applyRootMotion==robot.applyRootMotion&&actor.cullingMode==robot.cullingMode&&actor.enabled==robot.enabled,"Off changed SDK Animator policy");
  var s=JObject.FromObject(ExternalActors.Status());
  Assert(s["players"].All(p=>p["locomotion"].Type==JTokenType.Null),"Off retained driver");
  Assert(!ActorSettings.Resolve().basicLocomotion,"Off setting not resolved");
  File.WriteAllText(Output+"/off-"+SessionState.GetInt(Key+"cycle",0)+".json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=true,status=s,robotController=robot.runtimeAnimatorController?robot.runtimeAnimatorController.name:null},Newtonsoft.Json.Formatting.Indented));
  Assert(errors.Count==0,"Disabled phase errors: "+string.Join("\n",errors));
  done=true;EditorApplication.isPlaying=false;
 }
 static void Complete(){
  Assert(speeds["walk"].Average()>.5f,"W did not move player");Assert(speeds["run"].Average()>speeds["walk"].Average()*1.2f,"Shift did not increase speed");
  Assert(legs["walk"].Max()-legs["walk"].Min()>8,"No walking leg animation");Assert(legs["run"].Max()-legs["run"].Min()>8,"No running leg animation");
  Assert(hips["crouch"].Average()<hips["idle"].Average()-.12f,"C did not lower animated body");Assert(Mathf.Abs(hips["stand"].Average()-hips["idle"].Average())<.08f,"Standing did not restore body height");
  Assert(samples.Select(JObject.FromObject).Where(s=>(string)s["stage"]=="custom").Skip(3).All(s=>(string)s["status"]["locomotion"]["mode"]=="external-animation"),"Custom animation not respected");
  Assert(errors.Count==0,"Runtime errors: "+string.Join("\n",errors));
  File.WriteAllText(Output+"/motion.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=true,samples,errors,summary=new{walkSpeed=speeds["walk"].Average(),runSpeed=speeds["run"].Average(),idleHip=hips["idle"].Average(),crouchHip=hips["crouch"].Average(),standHip=hips["stand"].Average(),frames=count}},Newtonsoft.Json.Formatting.Indented));
  done=true;Keys();Time.captureFramerate=0;EditorApplication.isPlaying=false;
 }
 static void Fail(Exception e){SessionState.SetBool(Key+"failed",true);done=true;File.WriteAllText(Output+"/failure.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{error=e.ToString(),stage,count,errors,samples,status=ExternalActors.Status()},Newtonsoft.Json.Formatting.Indented));done=true;if(keyboard!=null)Keys();Time.captureFramerate=0;EditorApplication.isPlaying=false;}
 static void State(PlayModeStateChange state){
  if(Output=="")return;
  if(state==PlayModeStateChange.ExitingPlayMode&&batchInput){if(originalInput)InputSystem.settings=originalInput;Object.DestroyImmediate(batchInput);batchInput=null;}
  if(state!=PlayModeStateChange.EnteredEditMode)return;EditorApplication.delayCall+=()=>{
  string output=Output;int cycle=SessionState.GetInt(Key+"cycle",0);
  if(!SessionState.GetBool(Key+"failed",false)&&cycle<2){
   ExternalActors.Cleanup();Assert(!ExternalActors.ActiveAnimator,"Cleanup retained actor");
   SessionState.SetInt(Key+"cycle",cycle+1);ActorSettings.SetBasicLocomotion(cycle==0);
   Assert(ActorSettings.ReadProject().basicLocomotion==(cycle==0),"Saved switch readback mismatch");
   EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;return;
  }
  if(SessionState.GetBool(Key+"configExists",false))File.WriteAllBytes(ExternalActors.ConfigPath,Convert.FromBase64String(SessionState.GetString(Key+"config","")));else if(File.Exists(ExternalActors.ConfigPath))File.Delete(ExternalActors.ConfigPath);
  var scene=SessionState.GetString(Key+"scene","");if(scene!="")EditorSceneManager.OpenScene(scene);else EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
  bool ok=File.Exists(output+"/motion.json")&&File.Exists(output+"/off-0.json")&&File.Exists(output+"/off-2.json")&&!File.Exists(output+"/failure.json")&&errors.Count==0;File.WriteAllText(output+"/finished.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok,playing=EditorApplication.isPlaying,dirty=SceneManager.GetActiveScene().isDirty,errors,status=ExternalActors.Status()}));SessionState.EraseString(Key+"output");EditorApplication.Exit(ok?0:1);
 };}
}
#endif
