using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class SisterOrnamentSetup
    {
        public const string Model="Assets/MeshyImports/StoryClues/Authored/Unity/Prefabs/CL013_Sisters Ornament.prefab";
        [MenuItem("Mumi/Round Flow/Apply Sister Ornament")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            const string path=RoundFlowSetup.Root+"/StoryEvidence/SisterOrnament.asset";
            var item=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
            if(item==null){item=ScriptableObject.CreateInstance<DiscoveryItem>();AssetDatabase.CreateAsset(item,path);}
            var data=new SerializedObject(item);
            data.FindProperty("itemId").stringValue=EpilogueScript.SisterOrnament;
            data.FindProperty("displayName").stringValue="언니의 장신구";
            data.FindProperty("description").stringValue="사또가 지니고 있던 장신구다. 기생의 언니가 생전에 지녔던 물건으로, 사또가 언니를 살해한 범인임을 드러내는 물증이다.\n\n기생이 최종 투표 종료 시 이 장신구를 소유하고 있으면, 이를 증거로 사또를 고발한다. 다른 사람이 발견하거나 공개한 기록만으로는 이 소유 조건을 만족하지 않는다.";
            data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
            var entry=settings.evidence.FirstOrDefault(e=>e.item==item);
            if(entry==null){entry=new EvidenceDefinition{item=item};settings.evidence=settings.evidence.Concat(new[]{entry}).ToArray();}
            entry.transferable=true;entry.dialogueOnly=false;entry.provisional=false;
            string playerPath=AssetDatabase.GetAssetPath(settings.roles[0].playerPrefab);
            var root=PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                var animator=root.GetComponentInChildren<Animator>();
                var old=animator.transform.GetComponentsInChildren<RoundEvidencePickup>(true).FirstOrDefault(p=>p.itemId==item.Id);
                if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var holder=new GameObject("Evidence · 언니의 장신구");holder.transform.SetParent(animator.transform,false);
                holder.transform.position=root.transform.TransformPoint(new Vector3(.23f,1.05f,.36f));
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));visual.transform.SetParent(holder.transform,false);
                foreach(var component in visual.GetComponentsInChildren<InspectableObject>())UnityEngine.Object.DestroyImmediate(component);
                foreach(var collider in visual.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(collider);
                visual.transform.localRotation=Quaternion.Euler(90,0,0);
                Bounds Bounds()=>visual.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                var bounds=Bounds();visual.transform.localScale*=.22f/Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z));
                bounds=Bounds();visual.transform.position+=holder.transform.position-bounds.center;
                var box=holder.AddComponent<BoxCollider>();box.isTrigger=true;
                var scale=holder.transform.lossyScale;box.size=new Vector3(.32f/Mathf.Abs(scale.x),.32f/Mathf.Abs(scale.y),.20f/Mathf.Abs(scale.z));
                holder.AddComponent<InspectableObject>().Configure(item,box);holder.AddComponent<RoundEvidencePickup>().itemId=item.Id;
                // Follow the pelvis while keeping the authored world placement. Generic Meshy rigs use named bones.
                var pelvis=animator.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name.Equals("Hips",StringComparison.OrdinalIgnoreCase)||t.name.Equals("pelvis",StringComparison.OrdinalIgnoreCase));
                if(pelvis!=null)holder.transform.SetParent(pelvis,true);
                PrefabUtility.SaveAsPrefabAsset(root,playerPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            DiscoveryItem Statement(string id,string title,string text)
            {
                string file=RoundFlowSetup.Root+"/StoryEvidence/"+id+".asset";
                var value=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(file);
                if(value==null){value=ScriptableObject.CreateInstance<DiscoveryItem>();AssetDatabase.CreateAsset(value,file);}
                var so=new SerializedObject(value);so.FindProperty("itemId").stringValue=id;so.FindProperty("displayName").stringValue=title;so.FindProperty("description").stringValue=text;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(value);
                if(!settings.evidence.Any(e=>e.item==value))settings.evidence=settings.evidence.Concat(new[]{new EvidenceDefinition{item=value,dialogueOnly=true}}).ToArray();
                return value;
            }
            foreach(var npc in settings.soloRoleDialogues.Where(n=>n.soloRole==0||n.soloRole==3))
            {
                bool sato=npc.soloRole==0;string id=sato?"SO_SATO_ORNAMENT":"SO_GISAENG_ORNAMENT";
                var initial=Statement(id+"_INITIAL",npc.displayName+": 장신구 · 첫 진술",sato?"내 물건을 함부로 살피지 마시오. 그런 장신구에 관해 할 말은 없소.":"언니가 지녔던 장신구가 있어요. 그 물건의 행방을 찾고 싶어요.");
                var truth=Statement(id+"_TRUTH",npc.displayName+": 장신구 · 증거 제시 후",sato?"그 장신구를 찾아냈구나…. 그 여인을 죽인 것은 나다. 하지만 어사의 죽음은 내가 한 일이 아니다.":"이건 제 언니의 장신구예요. 사또가 언니를 살해했다는 증거예요. 이 물건을 가지고 그 죄를 고발하겠어요.");
                npc.topics=npc.topics.Where(t=>t.testimony.Id!=initial.Id).Concat(new[]{new NpcTopic{question="언니의 장신구에 관해 묻는다",testimony=initial,truth=truth,requiredOwned=new[]{item.Id},access=new EvidenceAccess{roleMask=1<<1}}}).ToArray();EditorUtility.SetDirty(npc);
            }
            if(!settings.ValidateEvidence(out string error))throw new Exception(error);
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
        }
    }
}
