using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    // Author-confirmed facts only. Weapon subtype, exact times and hiding locations
    // deliberately remain absent until the author resolves them. Follow-up facts are recorded in Docs/Story.
    public static class StoryContentV03
    {
        public const string LettersDescription="암행어사가 품속에 지니고 있던 서신들이다.\n\n역적으로 몰린 옛 재상 일가의 누명을 벗기고 명예를 회복하는 복권에 관한 내용이 담겨 있다. 이 일가는 현재 마을에서 상인으로 살아가는 남편의 가문이다.";
        public const string SourceVersion="murder_mystery_story_v0.3+2026-12-01";
        public const string Background="호랑이가 담배를 피우던 시절, 한 나라는 폭정과 굶주림에 신음하고 있었다. 백성을 구하고자 일어섰던 재상의 거사는 밀고로 좌절되었고, 재상과 그의 일가는 역적으로 몰려 처형되었다.\n\n세월이 흘러 새 임금이 나라를 다스리며 백성들의 삶은 나아졌으나, 죽은 이들의 이름은 여전히 역적으로 남아 있었다.\n\n그러던 어느 날, 왕명을 받은 암행어사가 고을을 찾아왔다. 그리고 사흘째 되던 날 밤, 산골 마을에서 그의 목숨이 끊어졌다.\n\n여러분은 사또, 상인인 남편, 그의 아내, 기생 가운데 한 사람을 맡는다. 각자의 사연을 간직한 채 단서와 진술을 비교하고 사건의 진상을 밝혀야 한다.";

        public static readonly string[] RoleNames={"사또","남편 · 상인","아내","기생"};
        public static string[] Briefs=>new[]{"Magistrate","Husband","Wife","Gisaeng"}.Select(LoadRoleBrief).ToArray();

        public const string MagistrateBriefPath="Assets/SampleMultiplayer/RoundFlow/RoleBriefs/Magistrate.txt";
        private static string LoadRoleBrief(string role)
        {
            var path="Assets/SampleMultiplayer/RoundFlow/RoleBriefs/"+role+".txt";
            var asset=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if(asset==null)throw new InvalidOperationException("Missing role manuscript: "+path);
            return asset.text.Trim();
        }

        public const string Revelation="암행어사를 살해한 사람은 아내다.\n\n아내는 남편이 평범한 출신이 아님을 짐작했지만, 그가 재상의 막내아들이라는 사실은 몰랐다. 어사가 남편을 찾아온 뒤 불안해하던 그녀는 가정을 잃을까 두려워했다. 사건 당일 밤 어사와 대화하던 중, 떠나려는 그를 붙잡고 싶은 충동에 혹시 모를 일에 대비해 가져온 둔기로 머리를 내리쳐 우발적으로 살해했다. 놀란 아내는 증거를 숨기고 도망쳤다. 아내는 시신의 품속에서 서신들을 꺼내 마을 주변에 숨겼다.\n\n남편은 재상의 막내아들이다. 어사는 그 정체를 확신하고 있었으며, 아버지 임 판서의 밀고로 죽은 재상 일가의 명예를 회복하고자 했다.\n\n사또는 자신의 죄가 드러날까 두려워 어사를 미행했다. 옷에 묻은 피는 산길에서 멧돼지를 피하다 입은 상처에서 난 것이다. 멧돼지에게 쫓겨 다른 길로 빠진 사또는 어사의 시체를 발견했다. 자기 비리에 관한 증거가 있을까 두려워 시신의 품속을 뒤졌다.\n\n기생은 사또에게 살해당한 여인의 동생이다. 언니의 복수를 위해 사또에게 접근했고, 사흘째 어사에게 죄상을 고발했다. 그날 밤 다시 만나기로 했으나 기다리던 어사는 나타나지 않았다.\n\n촌장은 전 재상의 친우로, 어린 남편이 마을에서 살아갈 수 있도록 신분 문제를 해결해 주었다. 부부는 촌장의 과거와 구체적인 해결 경위를 알지 못한다.\n\n사또와 남편, 기생은 이 살인 사건의 진범이 아니다.";

        public static void Apply(RoundSettings settings)
        {
            if(settings==null || settings.roles==null || settings.roles.Length!=4 || Array.Exists(settings.roles,r=>r==null))
                throw new InvalidOperationException("Four existing role definitions are required.");
            settings.storyVersion=SourceVersion;
            settings.backgroundText=Background;
            settings.culpritRole=2;
            settings.revelation=Revelation;
            var briefs=Briefs;
            for(int i=0;i<4;i++){settings.roles[i].name=RoleNames[i];settings.roles[i].brief=briefs[i];}
        }

        public static void ConfigureEvidence(RoundSettings settings)
        {
            if(settings.evidenceReviewVersion<1)
            {
                foreach(var entry in settings.evidence)
                    if(entry.item!=null && entry.item.Id.StartsWith("CL",StringComparison.Ordinal) &&
                        int.TryParse(entry.item.Id.Substring(2),out int number) && number>=1 && number<=24)entry.provisional=true;
                settings.evidenceReviewVersion=1;
            }
            const string directory=RoundFlowSetup.Root+"/StoryEvidence";
            if(!AssetDatabase.IsValidFolder(directory))AssetDatabase.CreateFolder(RoundFlowSetup.Root,"StoryEvidence");
            const string path=directory+"/MagistrateLetters.asset";
            var letters=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
            if(letters==null)
            {
                letters=ScriptableObject.CreateInstance<DiscoveryItem>();
                var serialized=new SerializedObject(letters);
                serialized.FindProperty("itemId").stringValue="ST_MAGISTRATE_LETTERS";
                serialized.FindProperty("displayName").stringValue="서신들";
                // The author confirmed the subject; the final hiding place remains undecided.
                serialized.FindProperty("description").stringValue=LettersDescription;
                serialized.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.CreateAsset(letters,path);
            }
            var letterData=new SerializedObject(letters);
            letterData.FindProperty("description").stringValue=LettersDescription;
            letterData.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(letters);AssetDatabase.SaveAssetIfDirty(letters);
            if(!settings.evidence.Any(e=>e.item==letters))
                settings.evidence=settings.evidence.Concat(new[]{new EvidenceDefinition{item=letters,transferable=true}}).ToArray();
            // The wife took and hid these letters. They are no longer a starting item.
            // Keep the existing item ID; do not invent a world position before approval.
            foreach(var role in settings.roles)
                role.startingEvidence=(role.startingEvidence??Array.Empty<DiscoveryItem>()).Where(i=>i!=letters && (i==null || i.Id!="ST_MAGISTRATE_LETTERS")).ToArray();
            MagistrateObservationSetup.Configure(settings);
            GoalScoringSetup.Configure(settings);
        }

        [MenuItem("Mumi/Round Flow/Apply Confirmed Story v0.3")]
        public static void ApplyToAsset()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            Undo.RecordObject(settings,"Apply confirmed story v0.3");
            Apply(settings);ConfigureEvidence(settings);EditorUtility.SetDirty(settings);AssetDatabase.SaveAssetIfDirty(settings);
            Debug.Log("Applied confirmed v0.3 story and author follow-up. Letters concern the merchant family's restoration; weapon subtype and final hiding locations remain undecided.");
        }
    }
}
