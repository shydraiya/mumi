using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class CorpseDiscoveryVerification
    {
        [MenuItem("Mumi/Round Flow/Verify Corpse Discovery")]
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit Mode");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>("Assets/SampleMultiplayer/RoundFlow/RoundSettings.asset");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/Prefabs/MerchantRobe/SM_Marchant_Male_Corpse_Prone.prefab");
            foreach(var spot in prefab.GetComponentsInChildren<InspectableObject>(true))
            {
                var entry=settings.evidence.SingleOrDefault(e=>e.item==spot.Item);
                if(entry==null || entry.transferable)throw new Exception("Corpse observation missing or incorrectly collectible: "+spot.Item?.Id);
            }
            var origin=new Vector3(10000,10000,10000);
            var root=new GameObject("Temporary Corpse Inspection Test");root.transform.position=origin;
            try
            {
                var body=GameObject.CreatePrimitive(PrimitiveType.Cube);body.transform.SetParent(root.transform,false);
                var point=new GameObject("Surface Inspection Trigger");point.transform.SetParent(root.transform,false);point.transform.localPosition=new Vector3(0,0,-.6f);
                var inspection=point.AddComponent<InspectableObject>();var trigger=point.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(.5f,.5f,.2f);
                Vector3 eye=origin+new Vector3(0,0,-2);
                Physics.SyncTransforms();
                if(!inspection.CanInspectFrom(eye,3.5f,null))throw new Exception("Surface trigger blocked by corpse collider");
                if(inspection.CanInspectFrom(origin+new Vector3(0,0,-8),3.5f,null))throw new Exception("Long-range inspection accepted");
                var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.SetParent(root.transform,false);wall.transform.localPosition=new Vector3(0,0,-1.3f);wall.transform.localScale=new Vector3(3,3,.1f);
                Physics.SyncTransforms();if(inspection.CanInspectFrom(eye,3.5f,null))throw new Exception("Wall did not block inspection");
                Object.DestroyImmediate(wall);trigger.enabled=false;Physics.SyncTransforms();if(inspection.CanInspectFrom(eye,3.5f,null))throw new Exception("Disabled inspection region accepted");
                Debug.Log("PASS: corpse observation registration, surface trigger visibility, distance, wall and disabled-region guards.");
            }
            finally{Object.DestroyImmediate(root);}
        }
    }
}
