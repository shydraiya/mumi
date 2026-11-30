using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class GoalScoringSetup
    {
        public const string Folder=RoundFlowSetup.Root+"/GoalEvidence";
        public static readonly string[] Ids={"SC_OFFICE_BRIBERY","SC_ILLEGAL_TAX","SC_PAST_MURDER"};
        public static readonly string[] Titles={"관직 매수 기록","부당 징수 장부","5년 전 살인 관련 기록"};
        public static void Configure(RoundSettings settings)
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var descriptions=new[]{"사또가 임 판서에게 재물을 건네 관직을 얻은 사실을 드러내는 기록이다.","사또가 백성들의 재물을 부당하게 거두어들인 사실을 드러내는 장부다.","5년 전 사또가 한 여인을 겁탈하고 살해한 사실을 드러내는 기록이다."};
            for(int i=0;i<3;i++)
            {
                string path=Folder+"/"+Ids[i]+".asset";var item=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
                if(item==null){item=ScriptableObject.CreateInstance<DiscoveryItem>();AssetDatabase.CreateAsset(item,path);}
                var data=new SerializedObject(item);data.FindProperty("itemId").stringValue=Ids[i];data.FindProperty("displayName").stringValue=Titles[i];data.FindProperty("description").stringValue=descriptions[i];data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
                var entry=settings.evidence.FirstOrDefault(e=>e.item==item);if(entry==null){entry=new EvidenceDefinition{item=item};settings.evidence=settings.evidence.Concat(new[]{entry}).ToArray();}
                entry.transferable=true;entry.dialogueOnly=false;entry.provisional=false;
            }
            RoleObjective O(string id,string title,ObjectiveRule rule,int points=2,string evidence=null,int other=-1)=>new RoleObjective{id=id,title=title,rule=rule,points=points,evidenceId=evidence,otherRole=other};
            RoleObjective Safe()=>O("avoid_accusation","최종 살인범으로 지목되지 않기",ObjectiveRule.NotAccused,6);
            settings.roles[0].objectives=new[]{Safe(),O("hide_bribery","관직 매수 기록을 소유해 숨기기",ObjectiveRule.OwnEvidence,2,Ids[0]),O("hide_tax","부당 징수 장부를 소유해 숨기기",ObjectiveRule.OwnEvidence,2,Ids[1]),O("hide_murder","5년 전 살인 관련 기록을 소유해 숨기기",ObjectiveRule.OwnEvidence,2,Ids[2])};
            settings.roles[1].objectives=new[]{Safe(),O("identify_culprit","마지막 최종 투표에서 진범에게 투표하기",ObjectiveRule.CorrectFinalVote),O("keep_token","가문 유품을 종료 시 소유하기",ObjectiveRule.OwnEvidence,2,"VL_FAMILY_TOKEN"),O("learn_family","재상 일가의 옛 기록을 견문록에 등록하기",ObjectiveRule.DiscoverEvidence,2,"VL_FAMILY_RECORD")};
            settings.roles[2].objectives=new[]{Safe(),O("hide_weapon","천에 싸인 둔기를 종료 시 소유해 숨기기",ObjectiveRule.OwnEvidence,2,"VL_WRAPPED_OBJECT"),O("protect_husband","남편이 최종 살인범으로 지목되지 않게 하기",ObjectiveRule.OtherRoleNotAccused,2,null,1),O("learn_past","재상 일가의 옛 기록을 견문록에 등록하기",ObjectiveRule.DiscoverEvidence,2,"VL_FAMILY_RECORD")};
            settings.roles[3].objectives=new[]{Safe(),O("expose_bribery","관직 매수 기록이 전체 공개되게 하기",ObjectiveRule.PublicEvidence,2,Ids[0]),O("expose_tax","부당 징수 장부가 전체 공개되게 하기",ObjectiveRule.PublicEvidence,2,Ids[1]),O("expose_murder","5년 전 살인 관련 기록이 전체 공개되게 하기",ObjectiveRule.PublicEvidence,2,Ids[2])};
            const string guideTitle="개인 목표와 점수";
            var guide=new RoundGuidePage{title=guideTitle,text="각 배역은 개인 목표로 최대 12점을 얻습니다. 최종 살인범으로 지목되지 않으면 6점이며, 동률·전원 기권 등으로 아무도 지목되지 않아도 해당합니다. 나머지 6점은 개인 배역서의 목표를 따릅니다.\n\n소유 목표는 게임 종료 시 실제 소유자를 기준으로 판정합니다. 1차 조사 기록이나 수락되지 않은 양도 제안만으로는 소유 점수가 생기지 않습니다. 발견 기록과 전체 공개 기록은 양도 후에도 유지됩니다. 공개된 물증도 종료 시 소유하면 사또의 숨김 점수에 포함됩니다. 기생의 공개 목표는 누가 공개했는지와 무관하게 판정합니다.\n\n최종 투표 목표는 재투표가 있으면 마지막 투표를 기준으로 합니다. 기권·미투표는 정답 투표 점수를 얻지 못합니다. 종료 시 호스트가 점수를 한 번 확정해 모든 참가자에게 총점·공동 순위·목표별 판정 사유를 보여 줍니다. 공개 전에는 다른 사람의 목표 점수가 전달되지 않습니다."};
            settings.additionalRulesPages=(settings.additionalRulesPages??Array.Empty<RoundGuidePage>()).Where(p=>p!=null&&p.title!=guideTitle).Concat(new[]{guide}).ToArray();
            EditorUtility.SetDirty(settings);
        }
        [MenuItem("Mumi/Round Flow/Apply Personal Goals and Evidence")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");Configure(settings);
            var map=Object.FindFirstObjectByType<VillageLayout>();if(map==null)throw new InvalidOperationException("Open Village first.");
            Place(map,settings);EditorSceneManager.MarkSceneDirty(map.gameObject.scene);EditorSceneManager.SaveScene(map.gameObject.scene);AssetDatabase.SaveAssets();
        }
        public static void Place(VillageLayout map,RoundSettings settings)
        {
            Configure(settings);var investigation=map.GetComponentInChildren<VillageInvestigationLayout>();if(investigation==null)throw new InvalidOperationException("Investigation root missing.");
            var old=investigation.transform.Find("Personal Goal Evidence");if(old!=null)Object.DestroyImmediate(old.gameObject);
            var root=new GameObject("Personal Goal Evidence");root.transform.SetParent(investigation.transform,false);var layout=root.AddComponent<GoalEvidenceLayout>();
            var positions=new[]{new Vector2(-8.8f,11.5f),new Vector2(-8,-14),new Vector2(9,-13)};var approaches=new[]{new Vector2(-7.5f,10.8f),new Vector2(-6.7f,-13),new Vector2(7.8f,-12)};
            var points=new VillageInteractionPoint[3];
            Vector3 Ground(Vector2 p)=>new Vector3(p.x,map.terrain.SampleHeight(new Vector3(p.x,0,p.y))+map.terrain.transform.position.y,p.y);
            var paperMat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/RecordPaper.mat");if(paperMat==null){paperMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));paperMat.color=new Color(.68f,.59f,.41f);AssetDatabase.CreateAsset(paperMat,Folder+"/RecordPaper.mat");}
            for(int i=0;i<3;i++)
            {
                var table=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Naganeupseong/Prefabs/Prop/Small_Dining_Table.prefab"));table.name=Titles[i]+" · 문서 받침";table.transform.SetParent(root.transform,false);table.transform.localScale=Vector3.one*.65f;table.transform.position=Ground(positions[i]);
                var bounds=table.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});table.transform.position+=Vector3.up*(Ground(positions[i]).y-bounds.min.y);
                bounds=table.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=Titles[i];go.transform.SetParent(root.transform,false);go.transform.position=new Vector3(positions[i].x,bounds.max.y+.018f,positions[i].y);go.transform.localScale=new Vector3(.40f,.025f,.30f);go.GetComponent<Renderer>().sharedMaterial=paperMat;
                var trigger=go.GetComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(1.5f,5,1.5f);
                var item=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(Folder+"/"+Ids[i]+".asset");var inspect=go.AddComponent<InspectableObject>();var data=new SerializedObject(inspect);data.FindProperty("item").objectReferenceValue=item;data.ApplyModifiedPropertiesWithoutUndo();go.AddComponent<RoundEvidencePickup>().itemId=item.Id;
                points[i]=new VillageInteractionPoint{key=item.Id,target=inspect,approach=Ground(approaches[i])+Vector3.up*.06f};
            }
            layout.points=points;investigation.points=investigation.points.Where(p=>!Ids.Contains(p.key)).Concat(points).ToArray();Physics.SyncTransforms();
        }
    }
}
