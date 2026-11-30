using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class RoundFlowSetup
    {
        public const string Root="Assets/SampleMultiplayer/RoundFlow";
        public const string VillagePath="Assets/Naganeupseong/Scene/Village.unity";
        [MenuItem("Mumi/Round Flow/Create Scenes and Settings")]
        public static void Create()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!AssetDatabase.IsValidFolder(Root))AssetDatabase.CreateFolder("Assets/SampleMultiplayer","RoundFlow");
            var config=AssetDatabase.LoadAssetAtPath<RoundSettings>(Root+"/RoundSettings.asset");
            if(config==null)
            {
                config=ScriptableObject.CreateInstance<RoundSettings>();
                const string chars="Assets/SampleMultiplayer/Prefabs/StoryCharacters/";
                var fourth=CreateGisaeng();
                config.roles=new[]{
                    new RoleDefinition{name=StoryContentV03.RoleNames[0],playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(chars+"Nobleman_Player.prefab"),brief=StoryContentV03.Briefs[0]},
                    new RoleDefinition{name=StoryContentV03.RoleNames[1],playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(chars+"MaleB_Player.prefab"),brief=StoryContentV03.Briefs[1]},
                    new RoleDefinition{name=StoryContentV03.RoleNames[2],playerPrefab=fourth,brief=StoryContentV03.Briefs[2]},
                    new RoleDefinition{name=StoryContentV03.RoleNames[3],playerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(chars+"KoreanBeauty_Player.prefab"),brief=StoryContentV03.Briefs[3]}
                };
                string[] physical={"CL001","CL002","CL003","CL004","CL006","CL007","CL009","CL010","CL011","CL012","CL013","CL014","CL015","CL016","CL018","CL021","CL023","CL024"};
                config.evidence=AssetDatabase.FindAssets("t:DiscoveryItem",new[]{"Assets/MeshyImports/StoryClues/Authored/Unity/Items"})
                    .Select(g=>AssetDatabase.LoadAssetAtPath<DiscoveryItem>(AssetDatabase.GUIDToAssetPath(g)))
                    .Concat(new[]{"CorpseHeadBlood","CorpseClothing"}.Select(name=>AssetDatabase.LoadAssetAtPath<DiscoveryItem>("Assets/SampleMultiplayer/ObservationTexts/"+name+".asset")).Where(i=>i!=null))
                    .GroupBy(i=>i.Id).Select(group=>group.First()).OrderBy(i=>i.Id)
                    .Select(i=>new EvidenceDefinition{item=i,transferable=physical.Contains(i.Id)}).ToArray();
                StoryContentV03.Apply(config);
                StoryContentV03.ConfigureEvidence(config);
                AssetDatabase.CreateAsset(config,Root+"/RoundSettings.asset");
            }
            var list=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(Root+"/RoundNetworkPrefabs.asset");
            if(list==null){list=ScriptableObject.CreateInstance<NetworkPrefabsList>();AssetDatabase.CreateAsset(list,Root+"/RoundNetworkPrefabs.asset");}
            foreach(var r in config.roles)if(!list.PrefabList.Any(p=>p.Prefab==r.playerPrefab))list.Add(new NetworkPrefab{Prefab=r.playerPrefab});
            EditorUtility.SetDirty(list);
            var sessionObject=new GameObject("Round Session");
            var manager=sessionObject.AddComponent<NetworkManager>();var transport=sessionObject.AddComponent<UnityTransport>();
            manager.NetworkConfig.NetworkTransport=transport;manager.NetworkConfig.PlayerPrefab=null;manager.NetworkConfig.EnableSceneManagement=false;
            manager.NetworkConfig.ConnectionApproval=true;manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            sessionObject.AddComponent<RoundSession>().settings=config;
            var prefab=PrefabUtility.SaveAsPrefabAsset(sessionObject,Root+"/RoundSession.prefab");UnityEngine.Object.DestroyImmediate(sessionObject);
            CreateVillage(prefab,config);
            foreach(string name in new[]{"MainMenu","Lobby","Resolution"})
            {
                string path="Assets/Scenes/"+name+".unity";
                if(File.Exists(path))continue;
                var shell=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var camera=new GameObject("Presentation Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.04f,.055f);camera.tag="MainCamera";
                var entry=new GameObject("Round Scene Entry").AddComponent<RoundSceneEntry>();entry.sessionPrefab=prefab;entry.preview=camera;
                EditorSceneManager.SaveScene(shell,path);
            }
            var paths=new[]{"Assets/Scenes/MainMenu.unity","Assets/Scenes/Lobby.unity",VillagePath,"Assets/Scenes/Resolution.unity"};
            EditorBuildSettings.scenes=paths.Select(p=>new EditorBuildSettingsScene(p,true)).Concat(EditorBuildSettings.scenes.Where(s=>!paths.Contains(s.path))).ToArray();
            AssetDatabase.SaveAssets();EditorSceneManager.OpenScene(paths[0]);
            Debug.Log("Round flow ready: MainMenu / Lobby / Village / Resolution. Settings: "+Root+"/RoundSettings.asset");
        }
        private static GameObject CreateGisaeng()
        {
            const string chars="Assets/SampleMultiplayer/Prefabs/StoryCharacters/";
            string path=chars+"Gisaeng_Player.prefab";var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing!=null)return existing;
            var root=PrefabUtility.LoadPrefabContents(chars+"KoreanBeauty_Player.prefab");
            try
            {
                root.name="Gisaeng Player";
                var visual=root.GetComponentInChildren<Animator>();if(visual!=null)UnityEngine.Object.DestroyImmediate(visual.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            WifeRigSetup.Build();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        private static void CreateVillage(GameObject prefab,RoundSettings settings)
        {
            if(File.Exists(VillagePath))return;
            var demo=EditorSceneManager.OpenScene("Assets/Naganeupseong/Scene/Demo.unity");
            EditorSceneManager.SaveScene(demo,VillagePath,true);
            var scene=EditorSceneManager.OpenScene(VillagePath);
            foreach(var n in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(n.gameObject);
            foreach(var standalone in UnityEngine.Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include,FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(standalone.gameObject);
            var cam=UnityEngine.Object.FindFirstObjectByType<Camera>();
            if(cam==null)cam=new GameObject("Village Preview",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            var entry=new GameObject("Round Scene Entry").AddComponent<RoundSceneEntry>();entry.sessionPrefab=prefab;entry.preview=cam;
            var clues=new GameObject("Round Evidence · provisional placement");
            clues.AddComponent<ProvisionalEvidenceGroup>();
            const string authored="Assets/MeshyImports/StoryClues/Authored/Unity/Prefabs/";
            for(int i=0;i<settings.evidence.Length;i++)
            {
                var definition=settings.evidence[i];
                string guid=AssetDatabase.FindAssets(definition.item.Id+" t:Prefab",new[]{authored.TrimEnd('/')}).FirstOrDefault();
                if(guid==null)continue;
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);go.transform.SetParent(clues.transform);
                // Accessible outdoor investigation stations; final narrative staging remains editable.
                int group=i/6,index=i%6;
                var origins=new[]{new Vector3(103,-50,4),new Vector3(110,-50,4),new Vector3(103,-50,11),new Vector3(110,-50,11)};
                Vector3 pos=origins[group]+new Vector3((index%3)*1.8f,0,(index/3)*1.8f);
                var hits=Physics.RaycastAll(new Vector3(pos.x,100,pos.z),Vector3.down,300,~0,QueryTriggerInteraction.Ignore);
                var ground=hits.Where(h=>h.collider is TerrainCollider).OrderBy(h=>h.distance).FirstOrDefault();
                if(ground.collider!=null)pos.y=ground.point.y;
                else {var near=hits.Where(h=>h.point.y < -48).OrderByDescending(h=>h.point.y).FirstOrDefault();if(near.collider!=null)pos.y=near.point.y;else pos.y=-50.8f;}
                go.transform.position=pos+Vector3.up*.8f;
                if(definition.transferable)go.AddComponent<RoundEvidencePickup>().itemId=definition.item.Id;
                var stand=GameObject.CreatePrimitive(PrimitiveType.Cube);stand.name="Evidence Stand "+definition.item.Id;stand.transform.SetParent(clues.transform);
                stand.transform.position=pos+Vector3.up*.35f;stand.transform.localScale=new Vector3(.8f,.7f,.8f);
                var label=new GameObject("Evidence Label").AddComponent<TextMesh>();label.transform.SetParent(stand.transform,false);
                label.transform.localPosition=new Vector3(0,1,0);label.transform.localScale=Vector3.one*.12f;label.text=definition.item.Id;label.fontSize=40;label.anchor=TextAnchor.MiddleCenter;
            }
            EditorSceneManager.SaveScene(scene);
        }
    }
}
