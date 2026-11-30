using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Mumi.SampleMultiplayer;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class PrologueSetup
    {
        [MenuItem("Mumi/Prologue/Prepare Crime Scene Stage")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit Mode.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!=RoundFlowSetup.VillagePath)scene=EditorSceneManager.OpenScene(RoundFlowSetup.VillagePath);
            var stage=UnityEngine.Object.FindFirstObjectByType<PrologueStage>();
            if(stage==null)
            {
                var map=UnityEngine.Object.FindFirstObjectByType<VillageLayout>();
                stage=new GameObject("Prologue Stage · 사건 현장 연출").AddComponent<PrologueStage>();
                stage.transform.SetParent(map.transform,false);
                Vector3 Ground(float x,float z,float height=0)=>new Vector3(x,map.terrain.SampleHeight(new Vector3(x,0,z))+map.terrain.transform.position.y+height,z);
                Transform Mark(string name,Vector3 p){var mark=new GameObject(name).transform;mark.SetParent(stage.transform,false);mark.position=p;return mark;}
                stage.chiefStart=Mark("Chief Run Start",Ground(14,14));stage.chiefEnd=Mark("Chief At Body",Ground(11.8f,22));
                stage.lookAt=Mark("Camera Look At",Ground(10,20.5f,.9f));
                stage.discoveryCamera=Mark("Discovery Camera",Ground(16,14,4));
                stage.gatherCamera=Mark("Gather Camera",Ground(10,13.2f,5.8f));
                foreach(var camera in new[]{stage.discoveryCamera,stage.gatherCamera})camera.LookAt(stage.lookAt);
                var positions=new[]{new Vector2(8,18.7f),new Vector2(9.4f,17.8f),new Vector2(10.8f,17.8f),new Vector2(12.2f,18.7f)};
                for(int i=0;i<4;i++){var mark=Mark("Player "+i+" Gather",Ground(positions[i].x,positions[i].y,.08f));var target=stage.lookAt.position;target.y=mark.position.y;mark.LookAt(target);stage.playerMarks[i]=mark;}
            }
            stage.chiefPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/VillageNpcs/Chief/VillageNPC_Chief.prefab");
            stage.escortPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/VillageNpcs/Woodcutter/VillageNPC_Woodcutter.prefab");
            stage.escortWalk=AssetDatabase.LoadAllAssetsAtPath("Assets/MeshyImports/VillageNpcs/Woodcutter/Walking.fbx").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview"));
            var escortImporter=(ModelImporter)AssetImporter.GetAtPath("Assets/MeshyImports/VillageNpcs/Woodcutter/Walking.fbx");
            var escortClips=escortImporter.clipAnimations.Length>0?escortImporter.clipAnimations:escortImporter.defaultClipAnimations;
            if(escortClips.Any(c=>!c.loopTime)){foreach(var clip in escortClips)clip.loopTime=true;escortImporter.clipAnimations=escortClips;escortImporter.SaveAndReimport();}
            var importer=(ModelImporter)AssetImporter.GetAtPath("Assets/MeshyImports/VillageNpcs/Chief/Running.fbx");
            var clips=importer.clipAnimations.Length>0?importer.clipAnimations:importer.defaultClipAnimations;
            if(clips.Any(c=>!c.loopTime)){foreach(var clip in clips)clip.loopTime=true;importer.clipAnimations=clips;importer.SaveAndReimport();}
            stage.chiefRun=AssetDatabase.LoadAllAssetsAtPath("Assets/MeshyImports/VillageNpcs/Chief/Running.fbx").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview"));
            var actor=UnityEngine.Object.FindObjectsByType<NpcDialogueActor>(FindObjectsSortMode.None).FirstOrDefault(a=>a.dialogue!=null && a.dialogue.displayName=="촌장");
            stage.villageChief=actor?.gameObject;
            if(stage.chiefPrefab==null || stage.chiefRun==null || stage.villageChief==null)throw new Exception("Chief model, run clip or NPC missing.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Selection.activeGameObject=stage.gameObject;
        }
    }
}
