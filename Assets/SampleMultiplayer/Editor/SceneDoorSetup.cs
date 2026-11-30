using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class SceneDoorSetup
    {
        [MenuItem("Mumi/Doors/Configure Current Scene")]
        public static void Configure()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var scene = SceneManager.GetActiveScene();
            var filters = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true))
                .Where(f=>f.name.StartsWith("SM_Door") && f.sharedMesh != null && !f.name.Contains("01i_03")).ToArray();
            var doors = new List<InteractiveDoor>();
            foreach (var f in filters)
            {
                if (f.GetComponent<InteractiveDoor>() != null) { var existing=f.GetComponent<InteractiveDoor>(); AddCollider(f.gameObject,f.sharedMesh,existing); doors.Add(existing); continue; }
                if (f.name == "SM_Door01k" || f.name == "SM_Door01j")
                {
                    SplitDoor(f, doors, f.name == "SM_Door01j");
                    continue;
                }
                var door = Undo.AddComponent<InteractiveDoor>(f.gameObject);
                door.hingePoint = Vector3.zero;
                door.openAngle = f.sharedMesh.bounds.center.z >= 0 ? -95 : 95;
                AddCollider(f.gameObject, f.sharedMesh, door);
                doors.Add(door);
                GameObjectUtility.SetStaticEditorFlags(f.gameObject, 0);
                EditorUtility.SetDirty(door);
            }
            // Include previously generated split leaves when rerunning this authoring command.
            doors = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<InteractiveDoor>(true))
                .OrderBy(d=>Path(d.transform), StringComparer.Ordinal).ToList();
            var manager = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NetworkManager>(true)).FirstOrDefault();
            if (manager == null) throw new InvalidOperationException("Scene needs a NetworkManager.");
            var network = manager.GetComponent<SceneDoorNetwork>();
            if (network == null) network = Undo.AddComponent<SceneDoorNetwork>(manager.gameObject);
            Undo.RecordObject(network,"Configure doors"); network.doors = doors.ToArray(); EditorUtility.SetDirty(network);
            ConfigureSession(manager, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Configured {doors.Count} moving door leaves in {scene.path}");
        }
        private static string Path(Transform t) => t.parent == null ? t.GetSiblingIndex()+":"+t.name : Path(t.parent)+"/"+t.GetSiblingIndex()+":"+t.name;
        private static void AddCollider(GameObject go, Mesh mesh, InteractiveDoor door)
        {
            foreach (var old in go.GetComponents<MeshCollider>()) Undo.DestroyObjectImmediate(old);
            var col = go.GetComponent<BoxCollider>();
            if (col == null) col = Undo.AddComponent<BoxCollider>(go);
            col.center = mesh.bounds.center;
            var size = mesh.bounds.size; size.x = Mathf.Max(.08f,size.x);
            col.size = size; door.interactionCollider = col;
            // Remove static proxy colliders on a wrapper so they cannot block the opened doorway.
            if (go.transform.parent != null && go.transform.parent.name.StartsWith("Door01"))
                foreach(var proxy in go.transform.parent.GetComponents<Collider>()) Undo.DestroyObjectImmediate(proxy);
        }
        private static void SplitDoor(MeshFilter source, List<InteractiveDoor> doors, bool sliding)
        {
            foreach (string name in new[]{"Moving Left","Moving Right","Fixed Posts"})
            { var old=source.transform.Find(name); if(old!=null) Undo.DestroyObjectImmediate(old.gameObject); }
            var mesh = source.sharedMesh;
            var vertices = mesh.vertices;
            float center = mesh.bounds.center.z;
            float half = mesh.bounds.extents.z;
            var render = source.GetComponent<MeshRenderer>();
            var leaves = new InteractiveDoor[2];
            const string folder = "Assets/SampleMultiplayer/DoorMeshes";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/SampleMultiplayer", "DoorMeshes");
            for (int part=0;part<3;part++)
            {
                var copy = UnityEngine.Object.Instantiate(mesh);
                copy.name = source.name + (part==0 ? "_Left" : part==1 ? "_Right" : "_Posts");
                int count=0;
                for (int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    var tris=mesh.GetTriangles(sub); var selected=new List<int>();
                    for(int i=0;i<tris.Length;i+=3)
                    {
                        float z=(vertices[tris[i]].z+vertices[tris[i+1]].z+vertices[tris[i+2]].z)/3;
                        bool post=!sliding && Mathf.Abs(z-center)>half*.91f;
                        int bucket=post?2:z<center?0:1;
                        if(bucket==part) { selected.Add(tris[i]);selected.Add(tris[i+1]);selected.Add(tris[i+2]); }
                    }
                    copy.SetTriangles(selected,sub);count+=selected.Count;
                }
                if(count==0) { UnityEngine.Object.DestroyImmediate(copy);continue; }
                // Compact each leaf: unused vertices would give both halves the full gate bounds.
                var remap=new Dictionary<int,int>(); var positions=new List<Vector3>();
                var normals=new List<Vector3>(); var uv=new List<Vector2>(); var tangents=new List<Vector4>();
                var sourceNormals=mesh.normals;var sourceUv=mesh.uv;var sourceTangents=mesh.tangents;
                var submeshes=new List<int[]>();
                for(int sub=0;sub<copy.subMeshCount;sub++)
                {
                    var triangles=copy.GetTriangles(sub);
                    for(int i=0;i<triangles.Length;i++)
                    {
                        int old=triangles[i];
                        if(!remap.TryGetValue(old,out int index))
                        {
                            index=positions.Count;remap.Add(old,index);positions.Add(vertices[old]);
                            if(sourceNormals.Length==vertices.Length)normals.Add(sourceNormals[old]);
                            if(sourceUv.Length==vertices.Length)uv.Add(sourceUv[old]);
                            if(sourceTangents.Length==vertices.Length)tangents.Add(sourceTangents[old]);
                        }
                        triangles[i]=index;
                    }
                    submeshes.Add(triangles);
                }
                copy.Clear();copy.SetVertices(positions);if(normals.Count>0)copy.SetNormals(normals);
                if(uv.Count>0)copy.SetUVs(0,uv);if(tangents.Count>0)copy.SetTangents(tangents);
                copy.subMeshCount=submeshes.Count;
                for(int sub=0;sub<submeshes.Count;sub++)copy.SetTriangles(submeshes[sub],sub);
                copy.RecalculateBounds();
                string path=folder+"/"+copy.name+".asset";
                var asset=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(asset==null) { AssetDatabase.CreateAsset(copy,path); asset=copy; }
                else { EditorUtility.CopySerialized(copy,asset);EditorUtility.SetDirty(asset);UnityEngine.Object.DestroyImmediate(copy); }
                var go=new GameObject(part==0?"Moving Left":part==1?"Moving Right":"Fixed Posts");
                Undo.RegisterCreatedObjectUndo(go,"Create door leaf");go.transform.SetParent(source.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=asset;go.AddComponent<MeshRenderer>().sharedMaterials=render.sharedMaterials;
                if(part==2) { go.AddComponent<MeshCollider>().sharedMesh=asset; continue; }
                var d=go.AddComponent<InteractiveDoor>();
                d.motion=sliding?InteractiveDoor.Motion.Sliding:InteractiveDoor.Motion.Hinged;
                d.slideOffset=Vector3.forward*(part==0?-half:half)*.95f;
                d.hingePoint=new Vector3(0,0,center+(part==0?-half:half)*.91f);
                d.openAngle=part==0?95:-95;
                AddCollider(go,asset,d); leaves[part]=d;doors.Add(d);
            }
            if(leaves[0]!=null && leaves[1]!=null) {leaves[0].pairedDoor=leaves[1];leaves[1].pairedDoor=leaves[0];}
            Undo.RecordObject(render,"Hide unsplit door");render.enabled=false;
            foreach(var col in source.GetComponents<Collider>()) Undo.DestroyObjectImmediate(col);
            if(source.transform.parent != null && source.transform.parent.name.StartsWith("Door01"))
                foreach(var col in source.transform.parent.GetComponents<Collider>()) Undo.DestroyObjectImmediate(col);
        }
        private static void ConfigureSession(NetworkManager target, Scene scene)
        {
            if(target.GetComponent<SampleNetworkSession>() != null)
            {
                var existing=new SerializedObject(target.GetComponent<SampleNetworkSession>());
                existing.FindProperty("previewCamera").objectReferenceValue=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
                existing.ApplyModifiedProperties();
                return;
            }
            var camera=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            var sample=EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity",OpenSceneMode.Additive);
            try
            {
                var original=sample.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SampleNetworkSession>(true)).First();
                Undo.RecordObject(target,"Configure network session");
                EditorUtility.CopySerialized(original.GetComponent<NetworkManager>(),target);
                var session=Undo.AddComponent<SampleNetworkSession>(target.gameObject);
                EditorUtility.CopySerialized(original,session);
                var so=new SerializedObject(session);
                so.FindProperty("previewCamera").objectReferenceValue=camera;
                so.FindProperty("spawnOrigin").vector3Value=camera!=null?camera.transform.position-Vector3.up*1.5f:Vector3.zero;
                so.FindProperty("spawnRotation").quaternionValue=Quaternion.Euler(0,camera!=null?camera.transform.eulerAngles.y:0,0);
                so.ApplyModifiedProperties();
                target.NetworkConfig.NetworkTransport=target.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>();
                EditorUtility.SetDirty(target);
            }
            finally {EditorSceneManager.CloseScene(sample,true);SceneManager.SetActiveScene(scene);}
            // Reacquire scene references after unloading the source scene.
            var configured=new SerializedObject(target.GetComponent<SampleNetworkSession>());
            configured.FindProperty("previewCamera").objectReferenceValue=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            configured.ApplyModifiedProperties();
        }
    }
}
