using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    // Scene placement draft authorized by the user. Does not rewrite any role sheet.
    public static class VillageInvestigationSetup
    {
        public const string Root="Assets/SampleMultiplayer/RoundFlow/VillageInvestigation";
        public const string SceneRoot="Village Investigation";
        private static Transform stage;
        private static VillageLayout layout;
        private static RoundSettings settings;
        private static List<VillageInteractionPoint> points;
        private static List<NpcDialogueActor> actors;

        [MenuItem("Mumi/Valley Map/Place Evidence and NPCs")]
        public static void Apply()
        {
            if(Application.isPlaying || SceneManager.GetActiveScene().path!=RoundFlowSetup.VillagePath)throw new InvalidOperationException("Open Village in Edit mode first.");
            var scene=SceneManager.GetActiveScene();Directory.CreateDirectory("Artifacts/VillageInvestigation");
            if(!File.Exists("Artifacts/VillageInvestigation/Village-before-investigation.unity"))File.Copy(scene.path,"Artifacts/VillageInvestigation/Village-before-investigation.unity");
            var config=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            var before=config.roles.Select(r=>r.brief).ToArray();
            Populate(Object.FindFirstObjectByType<VillageLayout>(),config);
            if(!before.SequenceEqual(config.roles.Select(r=>r.brief)))throw new Exception("Role brief changed unexpectedly.");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }

        public static void Populate(VillageLayout map,RoundSettings config)
        {
            if(map==null || config==null)throw new InvalidOperationException("Village layout/settings missing.");
            layout=map;settings=config;Directory.CreateDirectory(Root);AssetDatabase.Refresh();
            var old=layout.transform.Find(SceneRoot);if(old!=null)Object.DestroyImmediate(old.gameObject);
            stage=new GameObject(SceneRoot).transform;stage.SetParent(layout.transform,false);
            points=new List<VillageInteractionPoint>();actors=new List<NpcDialogueActor>();

            var wrapped=Item("VL_WRAPPED_OBJECT","천에 싸인 둔기","부부의 집 뒤편 장작더미 앞에 천으로 감싼 물건이 놓여 있다.\n\n천을 들춰 보니 단단하고 뭉툭한 물체가 들어 있다. 물체의 표면과 천 안쪽에 검붉은 얼룩이 남아 있다.\n\n누가 이곳에 가져다 놓았는지, 누구의 피인지까지는 이 물건만으로 알 수 없다.",true);
            var returnTrail=Item("VL_RETURN_TRAIL","집 쪽으로 이어진 흔적","사건 현장에서 부부의 집 뒤편으로 향하는 길목에 풀이 눌리고 흙이 흐트러진 구간이 있다.\n\n흔적은 끊겨 있고 여러 발자국이 겹쳐 있어, 이것만으로 누가 언제 지나갔는지 가려낼 수는 없다.",false);
            var pursuit=Item("VL_PURSUIT_TRACES","산길의 흐트러진 수풀","산길 옆 수풀이 헤집어져 있고 낮은 가지가 부러져 있다. 흙에는 발굽처럼 갈라진 자국과 사람의 발자국이 뒤섞여 있다.\n\n사건 현장으로 이어지는 길 가까이에 있지만, 흔적만으로 지나간 사람의 신원을 알아낼 수는 없다.",false);
            var token=Item("VL_FAMILY_TOKEN","오래된 가문 유품","부부의 집에 보관된 오래된 패물이다. 안쪽에는 닳은 문양이 남아 있다.\n\n누가 처음 지녔던 물건인지, 지금의 상인과 어떤 관계가 있는지 이 패물만으로는 알 수 없다.",true);
            var record=Item("VL_FAMILY_RECORD","재상 일가에 관한 옛 기록","촌장 집에 보관된 낡은 기록이다. 역모로 처형된 재상의 일가를 다루고 있다.\n\n장남은 사망했고, 막내아들은 행방이 밝혀지지 않았다는 내용이 남아 있다.\n\n이 기록에는 현재 마을에서 살아가는 사람의 이름이나 신원을 확인할 정보까지 적혀 있지는 않다.",true);
            var reply=Item("VL_INSPECTOR_REPLY","어사의 짧은 답신","어사와의 약속을 확인하는 짧은 답신이다.\n\n“오늘 밤, 약조한 산골 마을에서 다시 만나 이야기합시다. 관아의 눈을 피해야 하니 조심하여 오시오.”\n\n약속이 있었다는 것은 알 수 있지만, 이 쪽지만으로 약속 장소에 실제로 머문 시간까지 알 수는 없다.",true);
            settings.roles[3].startingEvidence=(settings.roles[3].startingEvidence??Array.Empty<DiscoveryItem>()).Where(i=>i!=null && i.Id!=reply.Id).Concat(new[]{reply}).ToArray();

            PlaceCorpse();
            Woodpile(new Vector2(22,2));
            var bundle=Reuse("Assets/MeshyImports/StoryClues/Authored/Unity/Prefabs/BojagiBundle_Textured.prefab","Wrapped object",Ground(21.05f,1.7f)+Vector3.up*.16f,.78f);
            var cloth=Material("PlainWrapping",new Color(.4f,.34f,.24f));foreach(var r in bundle.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>cloth).ToArray();
            Bind(bundle,wrapped,true,new Vector3(20.7f,0,3.4f),new Vector3(.9f,.55f,.7f));
            Trace("Return trail",returnTrail,new Vector2(19,11),new Vector3(17.2f,0,10.4f),false);
            Trace("Mountain pursuit",pursuit,new Vector2(1,29),new Vector3(2.5f,0,28.6f),true);

            var smallTable=Reuse("Assets/Naganeupseong/Prefabs/Prop/Small_Dining_Table.prefab","Couple house keepsake table",new Vector3(17,.64f,-2.7f),.75f);
            var pendant=Reuse("Assets/MeshyImports/StoryClues/Authored/Unity/Prefabs/FamilyPendant_Textured.prefab","Family keepsake",new Vector3(17,BoundsOf(smallTable).max.y+.02f,-2.7f),.28f);
            Bind(pendant,token,true,new Vector3(15.6f,.64f,-2.7f),new Vector3(.45f,.18f,.4f));
            Paper(record,Ground(-10.8f,8.2f),new Vector3(-10,0,6));

            var chiefVisit=Item("VL_CHIEF_VISIT","촌장: 상인의 방문","“그날 밤 상인이 우리 집에 찾아와 나와 이야기를 나누었소. 내가 직접 만난 것은 분명하오.\n\n하지만 그 무렵 마을 바깥에서 무슨 일이 벌어졌는지까지 아는 것은 아니오.”\n\n촌장은 만남의 사실을 말했지만, 사건의 정확한 시각이나 상인의 밤 전체 행적까지 보증하지는 않았다.",false,true);
            var childhood=Item("VL_CHIEF_CHILDHOOD","촌장: 마을에 온 소년","“상인은 어릴 적 이 마을에 왔소. 지금의 아내가 숲에서 쓰러진 아이를 발견했고, 마을 사람들이 함께 보살폈지.\n\n나도 그 아이가 여기서 살아갈 수 있도록 도왔소.”",false,true);
            var oldFriend=Item("VL_CHIEF_OLD_FRIEND","촌장: 옛 재상과의 인연","“나는 그 옛 재상과 벗으로 지냈소. 그 아이가 이 마을에서 살 수 있도록 신분 문제를 도운 것도 나요.\n\n그때 일을 상인 부부에게 낱낱이 이야기하지는 않았소.”\n\n촌장의 말은 옛 기록과 유품을 함께 살펴볼 실마리가 되지만, 살인 사건 당일의 행적과는 구분해야 한다.",false,true);
            var witness=Item("VL_RESIDENT_LAST_SEEN","주민: 마지막 대화 목격","“그날 밤 마을 가장자리에서 상인댁 아낙이 그 사내와 이야기하는 걸 봤어요. 나중에 죽었다고 들은 그분 말이에요.\n\n그때는 사내가 서서 말을 하고 있었어요. 무슨 이야기를 했는지는 듣지 못했어요.”\n\n주민은 두 사람이 대화하는 것을 보았으며, 살해 장면을 목격했다고 말하지는 않았다.",false,true);
            var returning=Item("VL_RESIDENT_RETURN","주민: 집으로 향한 아내","“그 뒤에 상인댁 아낙이 집 쪽으로 돌아가는 모습을 봤어요. 천에 감싼 듯한 길쭉한 짐을 품고 있었지요.\n\n무엇을 감쌌는지는 못 봤어요. 저도 줄곧 길을 지켜보고 있던 건 아니고요.”",false,true);
            var boarWitness=Item("VL_WOODCUTTER_PURSUIT","나무꾼: 산길의 소동","“어두운 산길에서 짐승이 수풀을 헤집으며 달리는 걸 봤소. 조금 뒤에는 갓 쓴 사내 하나가 길을 벗어나 허둥지둥 지나갔지.\n\n멀고 어두워 얼굴은 똑똑히 못 봤소. 그 사내가 그 뒤에 어디서 누구를 만났는지는 모르오.”",false,true);
            AddNpc("Chief","촌장",new Vector2(-8,6.6f),new Vector3(-6,0,6.6f),"그날의 일이라면, 내가 직접 아는 것부터 이야기해 보겠소.",new[]{Topic("그날 밤 상인을 만났습니까?",chiefVisit),Topic("상인은 어떻게 이 마을에 오게 되었습니까?",childhood),Topic("이 유품과 옛 재상에 관해 아는 것이 있습니까?",oldFriend,new EvidenceAccess{phaseMask=1<<(int)RoundPhase.InvestigationDiscussion2,requiredDiscoveries=new[]{token.Id}})});
            AddNpc("ResidentWoman","주민",new Vector2(-6,-9),new Vector3(-4.5f,0,-7.5f),"그날 밤 길에서 본 것이 있어요. 제가 직접 본 만큼만 말씀드릴게요.",new[]{Topic("그날 밤 어사를 보았습니까?",witness),Topic("그 뒤 아내는 어디로 갔습니까?",returning)});
            AddNpc("Woodcutter","나무꾼",new Vector2(7,10),new Vector3(5.2f,0,9),"산길에서 소란이 있었소. 무슨 일이 궁금하오?",new[]{Topic("산길에서 무슨 소동이 있었습니까?",boarWitness)});

            var index=stage.gameObject.AddComponent<VillageInvestigationLayout>();index.actors=actors.ToArray();index.points=points.ToArray();
            GoalScoringSetup.Place(layout,settings);
            if(!settings.ValidateEvidence(out string error))throw new Exception(error);
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssetIfDirty(settings);Physics.SyncTransforms();
        }
        private static NpcTopic Topic(string question,DiscoveryItem item,EvidenceAccess access=null)=>new NpcTopic{question=question,testimony=item,access=access??new EvidenceAccess()};
        private static DiscoveryItem Item(string id,string title,string description,bool transferable,bool dialogueOnly=false)
        {
            string path=Root+"/"+id+".asset";var item=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
            if(item==null){item=ScriptableObject.CreateInstance<DiscoveryItem>();AssetDatabase.CreateAsset(item,path);}
            var so=new SerializedObject(item);so.FindProperty("itemId").stringValue=id;so.FindProperty("displayName").stringValue=title;so.FindProperty("description").stringValue=description;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(item);
            var entry=settings.evidence.FirstOrDefault(e=>e.item==item);if(entry==null){entry=new EvidenceDefinition{item=item};settings.evidence=settings.evidence.Concat(new[]{entry}).ToArray();}
            entry.transferable=transferable;entry.dialogueOnly=dialogueOnly;entry.provisional=false;entry.access=new EvidenceAccess();return item;
        }
        private static Vector3 Ground(float x,float z)=>new Vector3(x,layout.terrain.SampleHeight(new Vector3(x,0,z))+layout.terrain.transform.position.y,z);
        private static Material Material(string name,Color color)
        {string path=Root+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}mat.color=color;mat.SetFloat("_Smoothness",.12f);EditorUtility.SetDirty(mat);return mat;}
        private static Bounds BoundsOf(GameObject go)
        {var renderers=go.GetComponentsInChildren<Renderer>();var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);return b;}
        private static GameObject Reuse(string path,string name,Vector3 ground,float width)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(asset==null)throw new FileNotFoundException(path);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset);go.name=name;go.transform.SetParent(stage,false);
            foreach(var p in go.GetComponentsInChildren<RoundEvidencePickup>(true))Object.DestroyImmediate(p);
            foreach(var p in go.GetComponentsInChildren<InspectableObject>(true))Object.DestroyImmediate(p);
            var b=BoundsOf(go);go.transform.localScale*=width/Mathf.Max(b.size.x,b.size.z);b=BoundsOf(go);go.transform.position+=new Vector3(ground.x-b.center.x,ground.y-b.min.y,ground.z-b.center.z);return go;
        }
        private static InspectableObject Bind(GameObject go,DiscoveryItem item,bool pickup,Vector3 approach,Vector3 size)
        {
            var inspection=go.AddComponent<InspectableObject>();var so=new SerializedObject(inspection);so.FindProperty("item").objectReferenceValue=item;so.ApplyModifiedPropertiesWithoutUndo();
            var box=go.AddComponent<BoxCollider>();box.isTrigger=true;var scale=go.transform.lossyScale;box.size=new Vector3(size.x/scale.x,size.y/scale.y,size.z/scale.z);var b=BoundsOf(go);box.center=go.transform.InverseTransformPoint(b.center);
            if(pickup)go.AddComponent<RoundEvidencePickup>().itemId=item.Id;
            var point=Ground(approach.x,approach.z);point.y=Mathf.Max(point.y,approach.y)+.06f;
            points.Add(new VillageInteractionPoint{key=item.Id,target=inspection,approach=point});return inspection;
        }
        private static void PlaceCorpse()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/Prefabs/MerchantRobe/SM_Marchant_Male_Corpse_Prone.prefab");
            var corpse=(GameObject)PrefabUtility.InstantiatePrefab(prefab);corpse.name="Inspector at crime scene";corpse.transform.SetParent(stage,false);
            var terrain=layout.terrain;var terrainPoint=Ground(10,21)-terrain.transform.position;
            var normal=terrain.terrainData.GetInterpolatedNormal(terrainPoint.x/terrain.terrainData.size.x,terrainPoint.z/terrain.terrainData.size.z);
            corpse.transform.rotation=Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,25,0)*prefab.transform.rotation;
            // A skinned renderer's stored bounds can still describe its upright pose.
            // Position the actually deformed body, rather than that oversized box.
            var body=VillageNpcSetup.SkinnedBounds(corpse);corpse.transform.position+=new Vector3(10-body.center.x,0,21-body.center.z);
            float clearance=float.PositiveInfinity;
            foreach(var skin in corpse.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=new Mesh();skin.BakeMesh(mesh);
                foreach(var vertex in mesh.vertices){var p=skin.transform.TransformPoint(vertex);clearance=Mathf.Min(clearance,p.y-Ground(p.x,p.z).y);}
                Object.DestroyImmediate(mesh);
            }
            corpse.transform.position+=Vector3.up*(.02f-clearance);
            foreach(var spot in corpse.GetComponentsInChildren<InspectableObject>())points.Add(new VillageInteractionPoint{key=spot.Item.Id,target=spot,approach=(spot.Item.Id=="corpse-head-blood"?Ground(11.7f,21.6f):Ground(8.5f,20))+Vector3.up*.06f});
        }
        private static GameObject Shape(string name,PrimitiveType type,Vector3 position,Vector3 scale,Material mat,Transform parent=null)
        {var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent==null?stage:parent,false);go.transform.position=position;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;Object.DestroyImmediate(go.GetComponent<Collider>());return go;}
        private static void Woodpile(Vector2 at)
        {
            var root=new GameObject("Small firewood stack");root.transform.SetParent(stage,false);var mat=Material("OldWood",new Color(.22f,.15f,.09f));
            for(int i=0;i<7;i++){var p=Ground(at.x+(i%3)*.23f,at.y+(i/3)*.12f)+Vector3.up*(.14f+(i/3)*.18f);var log=Shape("Stacked firewood",PrimitiveType.Cylinder,p,new Vector3(.22f,.72f,.22f),mat,root.transform);log.transform.rotation=Quaternion.Euler(90,i%2*5,0);}
            var collider=root.AddComponent<BoxCollider>();collider.center=Ground(at.x+.2f,at.y)+Vector3.up*.38f;collider.size=new Vector3(.9f,.76f,1.7f);
        }
        private static void Trace(string name,DiscoveryItem item,Vector2 at,Vector3 approach,bool branches)
        {
            var root=new GameObject(name);root.transform.SetParent(stage,false);root.transform.position=Ground(at.x,at.y);
            var mat=Material("DisturbedEarth",new Color(.2f,.18f,.11f));
            for(int i=0;i<4;i++){var p=Ground(at.x+(i%2)*.24f-.12f,at.y+(i/2)*.38f)+Vector3.up*.035f;var mark=Shape("Pressed ground",PrimitiveType.Cube,p,new Vector3(.18f,.025f,.34f),mat,root.transform);mark.transform.rotation=Quaternion.Euler(0,i*27,0);}
            if(branches)for(int i=0;i<2;i++){var branch=Shape("Broken low branch",PrimitiveType.Cylinder,Ground(at.x+.4f,at.y+i*.45f)+Vector3.up*.1f,new Vector3(.045f,.38f,.045f),Material("OldWood",new Color(.22f,.15f,.09f)),root.transform);branch.transform.rotation=Quaternion.Euler(77,45+i*45,0);}
            Bind(root,item,false,approach,new Vector3(1.2f,.22f,1.3f));
        }
        private static void Paper(DiscoveryItem item,Vector3 position,Vector3 approach)
        {
            var table=Reuse("Assets/Naganeupseong/Prefabs/Prop/Small_Dining_Table.prefab","Chief's record table",position,.7f);position.y=BoundsOf(table).max.y+.02f;
            var paper=Shape("Old household record",PrimitiveType.Cube,position,new Vector3(.42f,.012f,.32f),Material("OldPaper",new Color(.64f,.57f,.4f)));
            Bind(paper,item,true,approach,new Vector3(.6f,.12f,.5f));
        }
        private static void AddNpc(string key,string name,Vector2 at,Vector3 approach,string greeting,NpcTopic[] topics)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(VillageNpcSetup.Output+"/"+key+"/VillageNPC_"+key+".prefab");var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);go.name=name;go.transform.SetParent(stage,false);go.transform.position=Ground(at.x,at.y);var forward=approach-go.transform.position;forward.y=0;go.transform.rotation=Quaternion.LookRotation(forward);
            string path=Root+"/NPC_"+key+".asset";var dialogue=AssetDatabase.LoadAssetAtPath<NpcDialogue>(path);if(dialogue==null){dialogue=ScriptableObject.CreateInstance<NpcDialogue>();AssetDatabase.CreateAsset(dialogue,path);}dialogue.npcId="VL_NPC_"+key;dialogue.displayName=name;dialogue.greeting=greeting;dialogue.topics=topics;EditorUtility.SetDirty(dialogue);
            var actor=go.AddComponent<NpcDialogueActor>();actor.dialogue=dialogue;actors.Add(actor);points.Add(new VillageInteractionPoint{key=dialogue.npcId,target=go.GetComponent<InspectableObject>(),approach=Ground(approach.x,approach.z)+Vector3.up*.06f});
        }
    }
}
