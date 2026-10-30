#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.ClientSim;
using Object=UnityEngine.Object;
namespace Luobei.ClientSimActors {
 // A render-only lower-body/arms view. Bone transforms and other cameras stay unchanged.
 internal sealed class ActorFirstPerson : IDisposable {
  sealed class Skin {public SkinnedMeshRenderer renderer;public Mesh original,view;}
  sealed class Frame {public Camera camera;public Mesh[] meshes;}
  readonly Camera camera;readonly List<Skin> skins=new List<Skin>();readonly Stack<Frame> frames=new Stack<Frame>(),pool=new Stack<Frame>();
  public ActorFirstPerson(ClientSimPlayer player,Animator animator){
   camera=player.GetCameraProvider().GetCamera();
   var upper=new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.UpperChest,HumanBodyBones.Neck,HumanBodyBones.Head}.Select(animator.GetBoneTransform).Where(t=>t).ToArray();
   var limbs=new[]{HumanBodyBones.LeftShoulder,HumanBodyBones.RightShoulder,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg}.Select(animator.GetBoneTransform).Where(t=>t).ToArray();
   try{
    foreach(var r in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
     var mesh=r.sharedMesh;if(!mesh)continue;
     if(!mesh.isReadable){Debug.LogWarning("ExternalActors: first-person filtering skipped unreadable mesh "+mesh.name);continue;}
     // Resolve skin influences once, not every frame. Keep arms, hands and legs; omit torso/pelvis surfaces that occlude the feet.
     var excluded=r.bones.Select(b=>b&&!limbs.Any(a=>b==a||b.IsChildOf(a))&&upper.Any(t=>b==t||b.IsChildOf(t))).ToArray();
     var weights=mesh.boneWeights;if(weights.Length!=mesh.vertexCount)continue;
     var hide=weights.Select(w=>Weight(w.boneIndex0,w.weight0,excluded)+Weight(w.boneIndex1,w.weight1,excluded)+Weight(w.boneIndex2,w.weight2,excluded)+Weight(w.boneIndex3,w.weight3,excluded)>.25f).ToArray();
     if(!hide.Any(v=>v))continue;
     var copy=Object.Instantiate(mesh);copy.name=mesh.name+"_FirstPerson";copy.hideFlags=HideFlags.HideAndDontSave;
     skins.Add(new Skin{renderer=r,original=mesh,view=copy});
     for(int sub=0;sub<mesh.subMeshCount;sub++){
      var triangles=mesh.GetTriangles(sub);var kept=new List<int>(triangles.Length);
      for(int i=0;i<triangles.Length;i+=3)if(!hide[triangles[i]]&&!hide[triangles[i+1]]&&!hide[triangles[i+2]]){kept.Add(triangles[i]);kept.Add(triangles[i+1]);kept.Add(triangles[i+2]);}
      copy.SetTriangles(kept,sub,false);
     }
    }
    Camera.onPreCull+=Before;Camera.onPostRender+=After;
   }catch{Dispose();throw;}
  }
  static float Weight(int index,float value,bool[] excluded)=>index>=0&&index<excluded.Length&&excluded[index]?value:0;
  void Before(Camera rendering){
   var frame=pool.Count>0?pool.Pop():new Frame{meshes=new Mesh[skins.Count]};frame.camera=rendering;
   for(int i=0;i<skins.Count;i++){
    var s=skins[i];frame.meshes[i]=s.renderer?s.renderer.sharedMesh:null;if(!s.renderer)continue;
    // Leave an independently replaced mesh alone. A nested camera sees the original,
    // then its post-render restores the outer camera's first-person selection.
    if(frame.meshes[i]==s.original||frame.meshes[i]==s.view)s.renderer.sharedMesh=rendering==camera?s.view:s.original;
   }
   frames.Push(frame);
  }
  void After(Camera rendering){if(frames.Count>0&&frames.Peek().camera==rendering)RestoreFrame();}
  void RestoreFrame(){var frame=frames.Pop();for(int i=0;i<skins.Count;i++)if(skins[i].renderer)skins[i].renderer.sharedMesh=frame.meshes[i];pool.Push(frame);}
  public void Dispose(){Camera.onPreCull-=Before;Camera.onPostRender-=After;while(frames.Count>0)RestoreFrame();foreach(var s in skins)if(s.view)Object.DestroyImmediate(s.view);skins.Clear();pool.Clear();}
 }
}
#endif
