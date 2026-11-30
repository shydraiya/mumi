using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class MagistrateBloodVisualSetup
    {
        public const string VisualName="Magistrate Clothing Blood";
        private const string DirectoryPath="Assets/SampleMultiplayer/RoundFlow/StoryEvidence";
        private const string MeshPath=DirectoryPath+"/MagistrateBloodDecal.asset";
        private const string MaterialPath=DirectoryPath+"/MagistrateBloodDecal.mat";

        [MenuItem("Mumi/Round Flow/Apply Magistrate Blood Visual")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            string path=AssetDatabase.GetAssetPath(settings.roles[0].playerPrefab);
            var root=PrefabUtility.LoadPrefabContents(path);
            try{Configure(root,Path.GetDirectoryName(path).Replace('\\','/')+"/ClothingBlood");PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }

        public static void Configure(GameObject root,string assetDirectory=null)
        {
            string materialPath=MaterialPath,meshPath=MeshPath;
            if(!string.IsNullOrEmpty(assetDirectory))
            {
                Directory.CreateDirectory(assetDirectory);AssetDatabase.Refresh();
                materialPath=assetDirectory+"/MagistrateBloodDecal.mat";meshPath=assetDirectory+"/MagistrateBloodDecal.asset";
            }
            var old=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r=>r.name==VisualName);
            if(old!=null)Object.DestroyImmediate(old.gameObject);
            var skin=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(r=>r.sharedMesh.vertexCount).First();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MeshyImports/StoryClues/Authored/Textures/BloodSmear.png");
            var shader=Shader.Find("Mumi/Clothing Blood");
            if(texture==null || shader==null)throw new InvalidOperationException("Existing blood texture or clothing shader is missing.");
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(material==null){material=new Material(shader);AssetDatabase.CreateAsset(material,materialPath);}
            material.shader=shader;material.SetTexture("_BaseMap",texture);
            material.SetColor("_BaseColor",new Color(1.3f,1.1f,1.0f,.94f));EditorUtility.SetDirty(material);
            bool newRobe=assetDirectory!=null && (assetDirectory.Contains("PlayerModelsV2")||assetDirectory.Contains("PlayerModelsV3"));
            if(newRobe)material.SetColor("_BaseColor",new Color(.65f,.45f,.40f,.88f));
            var baked=new Mesh();
            try
            {
                skin.BakeMesh(baked);
                var original=skin.sharedMesh;var baseVertices=original.vertices;var baseNormals=original.normals;var baseWeights=original.boneWeights;
                var posed=baked.vertices;var rootPoints=posed.Select(v=>root.transform.InverseTransformPoint(skin.transform.TransformPoint(v))).ToArray();
                var vertices=new List<Vector3>();var normals=new List<Vector3>();var weights=new List<BoneWeight>();var uvs=new List<Vector2>();
                var indices=new List<int>();var remap=new Dictionary<int,int>();var sourceIndices=original.triangles;
                for(int i=0;i<sourceIndices.Length;i+=3)
                {
                    int a=sourceIndices[i],b=sourceIndices[i+1],c=sourceIndices[i+2];var pa=rootPoints[a];var pb=rootPoints[b];var pc=rootPoints[c];
                    if(Mathf.Max(pa.x,pb.x,pc.x)<-.03f || Mathf.Min(pa.x,pb.x,pc.x)>.27f || Mathf.Max(pa.y,pb.y,pc.y)<.28f || Mathf.Min(pa.y,pb.y,pc.y)>(newRobe?.72f:.66f))continue;
                    if((pa.z+pb.z+pc.z)/3<.02f || Vector3.Cross(pb-pa,pc-pa).normalized.z<.05f)continue;
                    foreach(int source in new[]{a,b,c})
                    {
                        if(!remap.TryGetValue(source,out int index))
                        {
                            index=vertices.Count;remap[source]=index;var normal=baseNormals[source];
                            float scale=skin.transform.TransformVector(normal).magnitude;
                            vertices.Add(baseVertices[source]+normal*(.0015f/Mathf.Max(.0001f,scale)));normals.Add(normal);weights.Add(baseWeights[source]);
                            var point=rootPoints[source];uvs.Add(new Vector2((point.x-.12f)/(newRobe?.22f:.30f)+.5f,(point.y-(newRobe?.50f:.47f))/(newRobe?.24f:.38f)+.5f));
                        }
                        indices.Add(index);
                    }
                }
                if(indices.Count<3)throw new InvalidOperationException("No front clothing triangles found for blood decal.");
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,meshPath);}else mesh.Clear();
                mesh.name="MagistrateBloodDecal";mesh.vertices=vertices.ToArray();mesh.normals=normals.ToArray();mesh.uv=uvs.ToArray();
                mesh.boneWeights=weights.ToArray();mesh.bindposes=original.bindposes;mesh.triangles=indices.ToArray();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                var visual=new GameObject(VisualName);visual.transform.SetParent(skin.transform,false);
                var renderer=visual.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=mesh;renderer.sharedMaterial=material;renderer.bones=skin.bones;renderer.rootBone=skin.rootBone;
                renderer.localBounds=skin.localBounds;renderer.quality=skin.quality;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                Debug.Log("Blood decal fitted: "+indices.Count/3+" triangles; existing blood texture reused with exact clothing triangles and skin weights.");
            }
            finally{Object.DestroyImmediate(baked);}
        }

        [MenuItem("Mumi/Round Flow/Render Magistrate Blood Review")]
        public static void RenderReview()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit Mode.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            var root=Object.Instantiate(settings.roles[0].playerPrefab);root.transform.position=new Vector3(10000,10000,10000);
            try
            {
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))camera.enabled=false;
                foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
                var preview=new PreviewRenderUtility();
                try
                {
                    preview.AddSingleGO(root);preview.camera.orthographic=true;preview.camera.orthographicSize=1.0f;
                    preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=20;preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.11f,.13f,.14f);
                    preview.ambientColor=new Color(.55f,.55f,.55f);preview.lights[0].intensity=1.4f;preview.lights[0].transform.rotation=Quaternion.Euler(35,155,0);preview.lights[1].intensity=.7f;
                    var animator=root.GetComponentInChildren<Animator>();
                    var clips=animator.runtimeAnimatorController.animationClips;
                    foreach(var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())renderer.updateWhenOffscreen=true;
                    Directory.CreateDirectory("Artifacts/MagistrateBlood");
                    foreach(string pose in new[]{"Idle","Walk","Run"})
                    {
                        var clip=clips.First(c=>c.name.IndexOf(pose,StringComparison.OrdinalIgnoreCase)>=0);clip.SampleAnimation(animator.gameObject,clip.length*.3f);
                        foreach(bool close in new[]{false,true})
                        {
                            var center=root.transform.position+Vector3.up*(close?.48f:.95f);
                            preview.camera.orthographicSize=close?.37f:1.0f;preview.camera.transform.position=center+new Vector3(.45f,.05f,3);preview.camera.transform.LookAt(center);
                            preview.BeginStaticPreview(new Rect(0,0,close?900:800,close?900:1000));preview.Render(true);var warm=preview.EndStaticPreview();Object.DestroyImmediate(warm);
                            preview.BeginStaticPreview(new Rect(0,0,close?900:800,close?900:1000));preview.Render(true);var image=preview.EndStaticPreview();
                            File.WriteAllBytes("Artifacts/MagistrateBlood/"+pose.ToLowerInvariant()+(close?"-detail":"-full")+".png",image.EncodeToPNG());Object.DestroyImmediate(image);
                        }
                    }
                }
                finally{preview.Cleanup();}
            }
            finally{if(root!=null)Object.DestroyImmediate(root);}
        }
    }
}
