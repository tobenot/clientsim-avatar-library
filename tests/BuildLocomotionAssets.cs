#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
// Optional authoring tool, not needed by consumers. Source must be the licensed
// Quaternius Standard in-place FBX, imported as Humanoid. No FBX goes into the package.
public static class BuildLocomotionAssets {
 public static void Run(){
  var args=Environment.GetCommandLineArgs();string source=args[Array.IndexOf(args,"-motionSource")+1];
  const string dir="Packages/io.github.tobenot.clientsim-avatar-library/Editor/Locomotion";
  Directory.CreateDirectory(dir);AssetDatabase.Refresh();
  string[] takes={"Idle_Loop","Walk_Loop","Jog_Fwd_Loop","Sprint_Loop","Crouch_Idle_Loop","Crouch_Fwd_Loop","Jump_Loop"};
  var all=AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>().ToArray();
  var clips=takes.Select(n=>{
   var original=all.Single(c=>!c.name.StartsWith("__preview__")&&c.name.EndsWith("|"+n));
   if(!original.humanMotion)throw new Exception("Not Humanoid: "+n);
   string path=dir+"/"+n+".anim";if(File.Exists(path))throw new Exception("Refuse overwrite: "+path);
   var copy=UnityEngine.Object.Instantiate(original);copy.name=n;
   var settings=AnimationUtility.GetAnimationClipSettings(copy);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(copy,settings);
   AssetDatabase.CreateAsset(copy,path);return copy;
  }).ToArray();
  var c=AnimatorController.CreateAnimatorControllerAtPath(dir+"/DefaultLocomotion.controller");
  c.AddParameter("Motion",AnimatorControllerParameterType.Float);c.AddParameter("Crouching",AnimatorControllerParameterType.Bool);c.AddParameter("Grounded",AnimatorControllerParameterType.Bool);
  c.parameters=c.parameters.Select(p=>{if(p.name=="Grounded")p.defaultBool=true;return p;}).ToArray();
  var sm=c.layers[0].stateMachine;
  var standing=sm.AddState("Standing");var stand=new BlendTree{name="Idle Walk Run",blendType=BlendTreeType.Simple1D,blendParameter="Motion",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(stand,c);
  stand.AddChild(clips[0],0);stand.AddChild(clips[1],1);stand.AddChild(clips[2],2);stand.AddChild(clips[3],3);standing.motion=stand;standing.iKOnFeet=true;
  var crouching=sm.AddState("Crouching");var crouch=new BlendTree{name="Crouch idle move",blendType=BlendTreeType.Simple1D,blendParameter="Motion",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(crouch,c);
  crouch.AddChild(clips[4],0);crouch.AddChild(clips[5],1);crouching.motion=crouch;crouching.iKOnFeet=true;
  var airborne=sm.AddState("Airborne");airborne.motion=clips[6];sm.defaultState=standing;
  Transition(standing,crouching,"Crouching",true);Transition(crouching,standing,"Crouching",false);
  Transition(standing,airborne,"Grounded",false);Transition(crouching,airborne,"Grounded",false);
  var back=Transition(airborne,standing,"Grounded",true);back.AddCondition(AnimatorConditionMode.IfNot,0,"Crouching");
  back=Transition(airborne,crouching,"Grounded",true);back.AddCondition(AnimatorConditionMode.If,0,"Crouching");
  AssetDatabase.SaveAssets();
  var dependencies=AssetDatabase.GetDependencies(dir+"/DefaultLocomotion.controller",true);
  if(dependencies.Any(p=>p!=dir+"/DefaultLocomotion.controller"&&!p.StartsWith(dir+"/")))throw new Exception("Unexpected dependency: "+string.Join(",",dependencies));
  File.WriteAllText(args[Array.IndexOf(args,"-motionReport")+1],Newtonsoft.Json.JsonConvert.SerializeObject(new{ok=true,source,takes,dependencies},Newtonsoft.Json.Formatting.Indented));
 }
 static AnimatorStateTransition Transition(AnimatorState a,AnimatorState b,string param,bool value){var t=a.AddTransition(b);t.hasExitTime=false;t.duration=.15f;t.AddCondition(value?AnimatorConditionMode.If:AnimatorConditionMode.IfNot,0,param);return t;}
}
#endif
