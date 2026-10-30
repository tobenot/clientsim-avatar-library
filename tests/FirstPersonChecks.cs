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
using Object=UnityEngine.Object;
[InitializeOnLoad] public static class FirstPersonChecks {
 const string K="ActorFirstPerson.";
 static string Output=>SessionState.GetString(K+"output","");
 static double deadline;static float readyAt,stageAt;static int stage;static bool ready,done;
 static ClientSimPlayer player;static Animator actor;static Camera camera;
 static List<object> samples=new List<object>();static List<string> errors=new List<string>();
 static FirstPersonChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;Application.logMessageReceived+=(m,s,t)=>{if(Output!=""&&(t==LogType.Error||t==LogType.Exception))errors.Add(m);};}
 public static void Run(){var args=Environment.GetCommandLineArgs();var output=args[Array.IndexOf(args,"-firstPersonOutput")+1];Directory.CreateDirectory(output);SessionState.SetString(K+"output",output);SessionState.SetString(K+"scene",SceneManager.GetActiveScene().path);if(SceneManager.GetActiveScene().isDirty)throw new Exception("Dirty scene");EditorSceneManager.OpenScene("Assets/Luobei/ProgressivePetrification/Scenes/DemoLean.unity");EditorApplication.isPlaying=true;}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Devices(){if(Output=="")return;InputSystem.settings=Object.Instantiate(InputSystem.settings);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;if(Keyboard.current==null)InputSystem.AddDevice<Keyboard>();if(Mouse.current==null)InputSystem.AddDevice<Mouse>();}
 static object Vec(Vector3 v)=>new{x=v.x,y=v.y,z=v.z};
 static void Tick(){
  if(Output==""||done||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
  if(deadline==0)deadline=EditorApplication.timeSinceStartup+55;
  try{
   if(EditorApplication.timeSinceStartup>deadline)throw new Exception("First person check timed out");
   if(!ready){actor=ExternalActors.ActiveAnimator;if(!actor||!Networking.IsNetworkSettled)return;if(readyAt==0){readyAt=Time.time;return;}if(Time.time-readyAt<1)return;
    player=Networking.LocalPlayer.GetClientSimPlayer();camera=player.GetCameraProvider().GetCamera();if(!camera)throw new Exception("No actual player camera");
    foreach(var menu in Resources.FindObjectsOfTypeAll<ClientSimMenu>().Where(m=>m.gameObject.scene.IsValid()))menu.CloseMenu();
    ready=true;stageAt=Time.time;LookDown();return;
   }
   if(Time.time-stageAt<1)return;
   if(stage==0){Capture("standing-down");InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.C));stage=1;stageAt=Time.time;return;}
   if(stage==1){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());LookDown();stage=2;stageAt=Time.time;return;}
   if(stage==2){Capture("crouching-down");InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.C));stage=3;stageAt=Time.time;return;}
   if(stage==3){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());((ClientSimDesktopTrackingProvider)player.GetTrackingProvider()).LookTowardsPoint(camera.transform.position+player.transform.forward*5);stage=4;stageAt=Time.time;return;}
   Capture("standing-forward");CaptureOther();ExternalActors.Cleanup();if(Resources.FindObjectsOfTypeAll<Mesh>().Any(m=>m.name.EndsWith("_FirstPerson")))throw new Exception("First-person meshes retained after cleanup");done=true;File.WriteAllText(Output+"/result.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=errors.Count==0,version=ExternalActors.Version,samples,errors},Newtonsoft.Json.Formatting.Indented));EditorApplication.isPlaying=false;
  }catch(Exception e){done=true;File.WriteAllText(Output+"/failure.json",e.ToString());EditorApplication.isPlaying=false;}
 }
 static void LookDown(){InputSystem.QueueDeltaStateEvent(Mouse.current.delta,new Vector2(0,-1000));}
 static void Capture(string name){
  var renderers=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);var meshes=renderers.Select(r=>r.sharedMesh).ToArray();var head=actor.GetBoneTransform(HumanBodyBones.Head);var headBefore=head.localToWorldMatrix;
  int w=960,h=720;var rt=new RenderTexture(w,h,24);var tex=new Texture2D(w,h,TextureFormat.RGB24,false);var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;float oldAspect=camera.aspect;
  try{camera.targetTexture=rt;camera.aspect=(float)w/h;camera.Render();if(renderers.Where((r,i)=>r.sharedMesh!=meshes[i]).Any()||head.localToWorldMatrix!=headBefore)throw new Exception("Render modified persistent mesh/bone state");RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+".png",tex.EncodeToPNG());
   samples.Add(new{name,cameraName=camera.name,cameraId=camera.GetInstanceID(),position=Vec(camera.transform.position),rotation=Vec(camera.transform.eulerAngles),camera.cullingMask,camera.nearClipPlane,actorLayer=actor.gameObject.layer,actorLayerName=LayerMask.LayerToName(actor.gameObject.layer),feet=new[]{HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,HumanBodyBones.Head,HumanBodyBones.Hips,HumanBodyBones.LeftEye,HumanBodyBones.RightEye}.Where(b=>actor.GetBoneTransform(b)).Select(b=>new{bone=b.ToString(),position=Vec(actor.GetBoneTransform(b).position),viewport=Vec(camera.WorldToViewportPoint(actor.GetBoneTransform(b).position))}).ToArray(),renderers=actor.GetComponentsInChildren<Renderer>(true).Select(r=>new{r.name,r.enabled,layer=r.gameObject.layer,shadow=r.shadowCastingMode.ToString(),cameraIncludes=(camera.cullingMask&(1<<r.gameObject.layer))!=0,bounds=Vec(r.bounds.center)}).ToArray(),status=ExternalActors.Status()});
  }finally{camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);}
 }
 static void CaptureOther(){
  var original=camera;var go=new GameObject("First person check external camera");var other=go.AddComponent<Camera>();other.enabled=false;other.transform.position=player.transform.position+player.transform.forward*3+Vector3.up*.8f;other.transform.LookAt(player.transform.position+Vector3.up*.65f);other.fieldOfView=38;other.cullingMask=1<<actor.gameObject.layer;other.clearFlags=CameraClearFlags.SolidColor;other.backgroundColor=new Color(.18f,.2f,.23f);
  try{camera=other;Capture("external-full-avatar");}finally{camera=original;Object.DestroyImmediate(go);}
 }
 static void State(PlayModeStateChange s){if(Output==""||s!=PlayModeStateChange.EnteredEditMode)return;EditorApplication.delayCall+=()=>{var output=Output;var old=SessionState.GetString(K+"scene","");if(!string.IsNullOrEmpty(old))EditorSceneManager.OpenScene(old);bool ok=done&&!File.Exists(output+"/failure.json")&&errors.Count==0;File.WriteAllText(output+"/finished.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{ok,playing=EditorApplication.isPlaying,dirty=SceneManager.GetActiveScene().isDirty,errors}));SessionState.EraseString(K+"output");if(Application.isBatchMode)EditorApplication.Exit(ok?0:1);};}
}
#endif
