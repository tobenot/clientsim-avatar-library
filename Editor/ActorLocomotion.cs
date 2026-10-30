#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor;
using VRC.SDK3.ClientSim;

namespace Luobei.ClientSimActors {
 // Appearance-only adapter. Reads ClientSim's actual velocity/stance; never owns
 // movement, input, player creation, station state, or networking.
 public sealed class ActorLocomotion : IDisposable {
  const string DefaultPath="Packages/io.github.tobenot.clientsim-avatar-library/Editor/Locomotion/DefaultLocomotion.controller";
  static readonly int Motion=Animator.StringToHash("Motion"),Crouching=Animator.StringToHash("Crouching"),Grounded=Animator.StringToHash("Grounded");
  readonly ClientSimPlayer player;readonly Animator animator;readonly RuntimeAnimatorController controller;
  readonly bool automatic;Vector3 lastPosition;double lastTime;float motion,speed;bool crouching,grounded;string mode="initializing";
  public static RuntimeAnimatorController DefaultController(){
   var c=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DefaultPath);
   if(!c)throw new InvalidOperationException("Default locomotion controller missing: "+DefaultPath);
   return c;
  }
  public ActorLocomotion(ClientSimPlayer p,Animator a,RuntimeAnimatorController c){player=p;animator=a;controller=c;automatic=AssetDatabase.GetAssetPath(c)==DefaultPath;lastPosition=p.transform.position;lastTime=EditorApplication.timeSinceStartup;}
  public object Status()=>new{mode,speed,motion,crouching,grounded,automatic,fault};
  bool faulted;string fault="";
  public void Update(){
   if(faulted)return;
   try{UpdateMotion();}catch(Exception e){faulted=true;fault=e.Message;mode="failed";Debug.LogException(e);}
  }
  void UpdateMotion(){
   if(!player||!animator)return;
   double now=EditorApplication.timeSinceStartup;float dt=(float)(now-lastTime);if(dt<=0)return;lastTime=now;
   var position=player.transform.position;var displacement=position-lastPosition;lastPosition=position;
   if(!automatic){mode="project-controller";return;}
   if(animator.runtimeAnimatorController!=controller||!animator.enabled){mode="external-animation";return;}
   if(player.Player.isLocal&&player.GetStationHandler().InStation()){mode="station";return;}
   var velocity=player.Player.GetVelocity();velocity.y=0;
   // Simulated remote players can be moved by their owning test/tool without
   // controller velocity. Measure only normal movement, not teleport-sized jumps.
   if(!player.Player.isLocal&&velocity.sqrMagnitude<.0001f&&dt<.25f&&displacement.magnitude<2f){velocity=displacement/dt;velocity.y=0;}
   speed=velocity.magnitude;
   crouching=false;grounded=true;
   if(player.Player.isLocal){
    var stance=player.GetTrackingProvider().GetPlayerStance();
    // PRONE is deliberately not advertised as a supported locomotion state.
    // Never overwrite a custom animation with a misleading standing loop.
    if(stance==ClientSimPlayerStanceEnum.PRONE){mode="prone-unsupported";animator.SetFloat(Motion,0);return;}
    crouching=stance==ClientSimPlayerStanceEnum.CROUCHING;
    grounded=player.Player.IsPlayerGrounded();
   }
   float walk=player.Player.isLocal?Mathf.Max(.1f,player.Player.GetWalkSpeed()):2f;
   float run=player.Player.isLocal?Mathf.Max(walk+.1f,player.Player.GetRunSpeed()):4f;
   float target=speed<=walk?speed/walk:1+2*(speed-walk)/(run-walk);
   target=Mathf.Clamp(target,0,3);motion=Mathf.MoveTowards(motion,target,Mathf.Min(dt,.1f)*15f);
   animator.SetFloat(Motion,motion);animator.SetBool(Crouching,crouching);animator.SetBool(Grounded,grounded);
   mode=!grounded?"airborne":crouching?(motion>.1f?"crouch-move":"crouch-idle"):(motion<.1f?"idle":motion<1.5f?"walk":"run");
  }
  public void Dispose(){mode="disposed";}
 }
}
#endif
