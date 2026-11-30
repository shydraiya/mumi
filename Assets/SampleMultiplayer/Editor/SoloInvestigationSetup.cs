using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class SoloInvestigationSetup
    {
        public const string Folder=RoundFlowSetup.Root+"/SoloInvestigation";
        [MenuItem("Mumi/Solo/Configure Interrogation NPCs")]
        public static void Apply()
        {
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            DiscoveryItem Item(string id,string title,string text)
            {
                string path=Folder+"/"+id+".asset";var item=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
                if(item==null){item=ScriptableObject.CreateInstance<DiscoveryItem>();AssetDatabase.CreateAsset(item,path);}
                var so=new SerializedObject(item);so.FindProperty("itemId").stringValue=id;so.FindProperty("displayName").stringValue=title;so.FindProperty("description").stringValue=text;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
                var entry=settings.evidence.FirstOrDefault(e=>e.item==item);if(entry==null){entry=new EvidenceDefinition{item=item};settings.evidence=settings.evidence.Concat(new[]{entry}).ToArray();}
                entry.dialogueOnly=true;entry.transferable=false;entry.provisional=false;return item;
            }
            NpcTopic Topic(string key,string who,string title,string question,string initial,string truth,string[] owned=null,string[] recorded=null)=>new NpcTopic
            {
                question=question,testimony=Item(key+"_INITIAL",who+": "+title+" · 첫 진술",initial),truth=Item(key+"_TRUTH",who+": "+title+" · 증거 제시 후",truth),
                requiredOwned=owned??Array.Empty<string>(),requiredRecorded=recorded??Array.Empty<string>(),access=new EvidenceAccess{roleMask=1<<1}
            };
            NpcDialogue Actor(int role,string name,NpcTopic[] topics)
            {
                string path=Folder+"/Role"+role+".asset";var dialogue=AssetDatabase.LoadAssetAtPath<NpcDialogue>(path);
                if(dialogue==null){dialogue=ScriptableObject.CreateInstance<NpcDialogue>();AssetDatabase.CreateAsset(dialogue,path);}
                dialogue.npcId="SOLO_ROLE_"+role;dialogue.displayName=name;dialogue.soloOnly=true;dialogue.soloRole=role;dialogue.greeting=role==0?"이런 일로 사또를 붙들어 두다니…. 묻고 싶은 것이 무엇이오?":role==2?"당신도 많이 놀랐지요…. 어떤 일이 궁금해요?":"아는 만큼은 말씀드리지요. 무엇을 물으실 건가요?";dialogue.topics=topics;EditorUtility.SetDirty(dialogue);return dialogue;
            }
            var magistrate=Actor(0,"사또",new[]{
                Topic("SO_SATO_NIGHT","사또","밤의 행적과 옷의 피","그날 밤의 행적과 옷의 얼룩을 설명해 주십시오.","나는 고을의 일을 살피러 왔소. 내 옷에 피라니, 그런 핏자국은 없소. 괜한 소리로 사또를 의심하지 마시오.","…옷에 묻은 피는 맞소. 산길에서 멧돼지에게 쫓기다 상처를 입었소. 다른 길로 빠졌다가 어사의 시신을 발견했지. 내 비리에 관한 것이 있지는 않을까 두려워 품속을 뒤진 것도 사실이오. 하지만 어사를 죽인 것은 내가 아니오.",recorded:new[]{"ST_MAGISTRATE_BLOOD"}),
                Topic("SO_SATO_OFFICE","사또","관직 매수","관직을 얻을 때 임 판서에게 재물을 건넸습니까?","관직은 나라가 내 능력을 보고 맡긴 것이오. 돈으로 관직을 샀다는 말은 모함이오.","그 기록까지 손에 넣었군…. 임 판서에게 재물을 건네고 관직을 얻은 것은 사실이오.",new[]{"SC_OFFICE_BRIBERY"}),
                Topic("SO_SATO_TAX","사또","부당 징수","백성에게 부당하게 재물을 거두었습니까?","관아에서 거둔 것은 마땅히 거둘 몫뿐이오. 부당하게 빼앗은 적은 없소.","장부를 가지고 있다면 더 숨길 수 없겠군. 백성들의 재물을 부당하게 거두어들인 일이 있소.",new[]{"SC_ILLEGAL_TAX"}),
                Topic("SO_SATO_MURDER","사또","오 년 전의 살인","오 년 전 한 여인의 죽음과 관련이 있습니까?","그런 여인에 관해서는 아는 바 없소. 내게 살인을 뒤집어씌우려는 것이오?","그 기록은…! 오 년 전 그 여인을 겁탈하고 살해한 것은 나요. 그렇다고 어사의 죽음까지 내가 저지른 것은 아니오.",new[]{"SC_PAST_MURDER"})
            });
            var wife=Actor(2,"아내",new[]{
                Topic("SO_WIFE_TALK","아내","어사와의 만남","그날 밤 어사와 이야기했습니까?","그분과 따로 이야기한 적 없어요. 집안일을 보며 당신을 기다렸어요.","누군가 보았군요…. 그날 밤 마을 가장자리에서 그분과 이야기한 것은 맞아요. 당신을 데려갈지도 모른다는 생각에 불안했어요.",recorded:new[]{"VL_RESIDENT_LAST_SEEN"}),
                Topic("SO_WIFE_WEAPON","아내","둔기와 귀가","천에 싸인 둔기와 돌아올 때의 짐을 설명해 주세요.","그 둔기는 모르는 물건이에요. 돌아올 때 품에 안았던 건 집에서 쓸 물건이었을 뿐이에요.","그 물건과 제가 돌아오는 것을 본 사람의 말까지 있다면…. 혹시 몰라 가져간 둔기는 제 것이에요. 떠나려는 어사를 붙잡고 싶은 마음에 머리를 내리쳤어요. 쓰러진 모습을 보고 놀라 도망쳤고, 증거를 숨겼어요. 어사를 죽인 사람은 저예요.",new[]{"VL_WRAPPED_OBJECT"},new[]{"VL_RESIDENT_RETURN"}),
                Topic("SO_WIFE_LETTERS","아내","숨겨진 서신","어사의 서신을 본 적 있습니까?","서신이라니요? 저는 그런 것을 본 적 없어요.","…제가 가져와 숨긴 서신들이 맞아요. 그날 그분과 만났고, 시신의 품속에서 서신을 꺼냈어요. 이제 모른다고 발뺌할 수는 없겠네요.",new[]{"ST_MAGISTRATE_LETTERS"},new[]{"VL_RESIDENT_LAST_SEEN"})
            });
            var gisaeng=Actor(3,"기생",new[]{
                Topic("SO_GISAENG_PROMISE","기생","어사와의 약속","그날 밤 어사와 만나기로 했습니까?","어사 나리와 따로 만나기로 한 약속은 없었어요. 그날 밤의 일은 저도 궁금하군요.","그 답신이 당신 손에 있군요. 맞아요. 그날 밤 어사 나리와 다시 만나기로 했어요. 기다렸지만 그분은 나타나지 않았어요.",new[]{"VL_INSPECTOR_REPLY"}),
                Topic("SO_GISAENG_SISTER","기생","사또와의 사연","사또에게 접근한 이유가 있습니까?","사또 곁에서 사람들의 이야기를 들었지요. 제 사적인 사정까지 말하고 싶지는 않아요.","이 기록 속 여인은 제 언니예요. 사또가 언니를 겁탈하고 죽였어요. 저는 언니의 복수를 위해 사또에게 접근했고, 어사 나리에게 그 죄를 고발했어요. 그래서 그날 밤 다시 만나기로 했던 거예요.",new[]{"SC_PAST_MURDER"})
            });
            settings.soloRoleDialogues=new[]{magistrate,wife,gisaeng};settings.soloReplyPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MeshyImports/StoryClues/Authored/Unity/Prefabs/DocumentBundle.prefab");
            if(!settings.ValidateEvidence(out string error))throw new Exception(error);EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
            var doc=new StringBuilder("1인 시연 · 남편 고정\n\n"+RoundSettings.SoloRulesText+"\n\n진술은 NPC의 말이며 자동으로 진실로 판정하지 않습니다. 조건을 충족하고 같은 질문을 다시 하면 증거를 제시한 뒤의 답변이 기록됩니다. 물증만으로 신원·범행이 자동 증명된다고 표시하지 않습니다.\n\n");
            foreach(var actor in settings.soloRoleDialogues)foreach(var topic in actor.topics)doc.AppendLine("["+actor.displayName+"] "+topic.question+"\n초기: "+topic.testimony.Description+"\n추궁 조건 · 소유: "+string.Join(", ",topic.requiredOwned)+" / 견문록: "+string.Join(", ",topic.requiredRecorded)+"\n추궁 후: "+topic.truth.Description+"\n");
            File.WriteAllText("Docs/Story/1인시연_NPC_진술과_추궁조건.txt",doc.ToString(),new UTF8Encoding(true));
        }
    }
}
