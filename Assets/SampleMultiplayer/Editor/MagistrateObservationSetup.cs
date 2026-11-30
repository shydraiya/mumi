using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class MagistrateObservationSetup
    {
        public const string ItemId="ST_MAGISTRATE_BLOOD";
        private const string ZoneName="Inspection_MagistrateBlood";

        public static void Configure(RoundSettings settings)
        {
            const string path=RoundFlowSetup.Root+"/StoryEvidence/MagistrateBlood.asset";
            var item=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(path);
            if(item==null)
            {
                item=ScriptableObject.CreateInstance<DiscoveryItem>();var so=new SerializedObject(item);
                so.FindProperty("itemId").stringValue=ItemId;
                so.FindProperty("displayName").stringValue="사또의 옷에 묻은 피";
                // Observation only: neither the source of blood nor guilt is inferred.
                so.FindProperty("description").stringValue="사또의 옷자락에 핏자국이 남아 있다.";
                so.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.CreateAsset(item,path);
            }
            if(!settings.evidence.Any(e=>e.item==item))
                settings.evidence=settings.evidence.Concat(new[]{new EvidenceDefinition{item=item}}).ToArray();
            string playerPath=AssetDatabase.GetAssetPath(settings.roles[0].playerPrefab);
            var root=PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                var zone=root.transform.Find(ZoneName);
                if(zone==null){zone=new GameObject(ZoneName).transform;zone.SetParent(root.transform,false);}
                zone.localPosition=new Vector3(0,.45f,0);zone.localRotation=Quaternion.identity;zone.localScale=Vector3.one;
                var collider=zone.GetComponent<BoxCollider>();
                if(collider==null)collider=zone.gameObject.AddComponent<BoxCollider>();
                collider.isTrigger=true;collider.size=new Vector3(.9f,.7f,.9f);
                var inspection=zone.GetComponent<InspectableObject>();
                if(inspection==null)inspection=zone.gameObject.AddComponent<InspectableObject>();
                var data=new SerializedObject(inspection);data.FindProperty("item").objectReferenceValue=item;
                var regions=data.FindProperty("highlightRegions");regions.arraySize=1;regions.GetArrayElementAtIndex(0).objectReferenceValue=collider;
                data.ApplyModifiedPropertiesWithoutUndo();MagistrateBloodVisualSetup.Configure(root,System.IO.Path.GetDirectoryName(playerPath).Replace('\\','/')+"/ClothingBlood");PrefabUtility.SaveAsPrefabAsset(root,playerPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        [MenuItem("Mumi/Round Flow/Verify Magistrate Observation")]
        public static void Verify()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit Mode.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            var evidence=settings.FindEvidence(ItemId,false);
            if(evidence==null || evidence.transferable || evidence.dialogueOnly)throw new Exception("Magistrate observation must be active and non-transferable.");
            var instance=UnityEngine.Object.Instantiate(settings.roles[0].playerPrefab);
            try
            {
                foreach(var camera in instance.GetComponentsInChildren<Camera>(true))camera.enabled=false;
                foreach(var listener in instance.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
                instance.transform.position=new Vector3(10000,10000,10000);Physics.SyncTransforms();
                var spot=instance.GetComponentsInChildren<InspectableObject>().Single(i=>i.Item==evidence.item);
                if(spot.HighlightRegions.Length!=1 || !spot.HighlightRegions[0].isTrigger)throw new Exception("Observation must use its own surface trigger.");
                Vector3 eye=instance.transform.position+Vector3.up*.8f+Vector3.right*2;
                if(!spot.CanInspectFrom(eye,3.5f,null))throw new Exception("Clothing observation is blocked by the player body.");
                Debug.Log("PASS: magistrate clothing observation registration, non-transferable status and actual prefab surface visibility.");
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
