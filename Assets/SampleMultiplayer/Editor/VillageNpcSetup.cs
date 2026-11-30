using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    // Local model authoring only; this does not create testimony or change the Village scene.
    public static class VillageNpcSetup
    {
        public const string Output="Assets/SampleMultiplayer/VillageNpcs";
        private const string Source="Assets/MeshyImports/VillageNpcs";
        public static readonly string[] Keys={"Chief","ResidentWoman","Woodcutter"};
        private static readonly float[] Heights={1.65f,1.58f,1.72f};

        [MenuItem("Mumi/Village NPCs/Build Prefabs and Idle")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            for(int i=0;i<Keys.Length;i++)BuildCharacter(Keys[i],Heights[i],i);
            AssetDatabase.SaveAssets();
            Debug.Log("Three generated NPC prefabs and looping breathing idle clips saved. Village and testimony are unchanged.");
        }

        private static void BuildCharacter(string key,float height,int index)
        {
            string folder=Output+"/"+key;Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var material=MaterialFor(key,folder);
            foreach(string file in new[]{"Rig","Walking","Running"})
            {
                string path=Source+"/"+key+"/"+file+".fbx";
                var importer=AssetImporter.GetAtPath(path) as ModelImporter;
                if(importer==null)throw new FileNotFoundException(path);
                importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=true;
                importer.optimizeGameObjects=false;importer.isReadable=true;
                foreach(var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded),material);
                importer.SaveAndReimport();
            }
            var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source+"/"+key+"/Rig.fbx"));
            var root=new GameObject("VillageNPC_"+key);
            try
            {
                if(key=="ResidentWoman")TrimHairSlivers(model,folder);
                var walk=AssetDatabase.LoadAllAssetsAtPath(Source+"/"+key+"/Walking.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__"));
                var bones=model.GetComponentsInChildren<Transform>().Where(t=>t!=model.transform).ToArray();
                walk.SampleAnimation(model,0);
                var rotations=bones.Select(t=>t.localRotation).ToArray();
                var positions=bones.Select(t=>t.localPosition).ToArray();
                walk.SampleAnimation(model,walk.length*.5f);
                var idle=new AnimationClip{name=key+"_Idle",frameRate=30};
                for(int j=0;j<bones.Length;j++)
                {
                    var rotation=Quaternion.Slerp(rotations[j],bones[j].localRotation,.5f);
                    var position=(positions[j]+bones[j].localPosition)*.5f;
                    var path=AnimationUtility.CalculateTransformPath(bones[j],model.transform);
                    for(int a=0;a<4;a++)idle.SetCurve(path,typeof(Transform),"localRotation."+"xyzw"[a],AnimationCurve.Constant(0,4,rotation[a]));
                    for(int a=0;a<3;a++)idle.SetCurve(path,typeof(Transform),"localPosition."+"xyz"[a],AnimationCurve.Constant(0,4,position[a]));
                }
                KoreanBeautySetup.AddIdleBreathing(idle);
                idle.EnsureQuaternionContinuity();
                var settings=AnimationUtility.GetAnimationClipSettings(idle);settings.loopTime=true;settings.loopBlend=true;
                AnimationUtility.SetAnimationClipSettings(idle,settings);
                idle=Save(idle,folder+"/"+key+"_Idle.anim");
                idle.SampleAnimation(model,0);
                model.name="Visual";model.transform.SetParent(root.transform,false);
                foreach(var renderer in model.GetComponentsInChildren<Renderer>())renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>material).ToArray();
                var bounds=SkinnedBounds(root);model.transform.localScale*=height/bounds.size.y;
                bounds=SkinnedBounds(root);model.transform.localPosition-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                var animator=model.GetComponent<Animator>();if(animator==null)animator=model.AddComponent<Animator>();
                animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(folder+"/"+key+"_Idle.controller");
                if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(folder+"/"+key+"_Idle.controller");
                var machine=controller.layers[0].stateMachine;
                var state=machine.states.FirstOrDefault(s=>s.state.name=="Idle").state??machine.AddState("Idle");
                state.motion=idle;state.speed=index==0?.86f:index==1?.96f:1.04f;machine.defaultState=state;
                animator.runtimeAnimatorController=controller;EditorUtility.SetDirty(controller);
                var collider=root.AddComponent<CapsuleCollider>();collider.height=height;collider.center=Vector3.up*height*.5f;collider.radius=.25f;
                PrefabUtility.SaveAsPrefabAsset(root,folder+"/VillageNPC_"+key+".prefab");
            }
            finally {Object.DestroyImmediate(root);if(model!=null)Object.DestroyImmediate(model);}
        }

        private static Material MaterialFor(string key,string output)
        {
            string textures=Source+"/"+key+"/Source_textures/";
            foreach(var name in new[]{"base_color","normal","roughness","metallic"})
            {
                var importer=AssetImporter.GetAtPath(textures+name+".png") as TextureImporter;
                if(importer==null)throw new FileNotFoundException(textures+name+".png");
                importer.textureType=name=="normal"?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.sRGBTexture=name=="base_color";importer.maxTextureSize=2048;importer.SaveAndReimport();
            }
            var material=AssetDatabase.LoadAssetAtPath<Material>(output+"/"+key+".mat");
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,output+"/"+key+".mat");}
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(textures+"base_color.png"));
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_Metallic",0);material.SetFloat("_Smoothness",.14f);
            material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(textures+"normal.png"));
            material.SetFloat("_BumpScale",.65f);material.EnableKeyword("_NORMALMAP");EditorUtility.SetDirty(material);return material;
        }
        private static void TrimHairSlivers(GameObject model,string folder)
        {
            var bounds=SkinnedBounds(model);float height=bounds.size.y;
            foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=Object.Instantiate(skin.sharedMesh);var vertices=mesh.vertices;int removed=0;
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    var triangles=mesh.GetTriangles(sub);var keep=new System.Collections.Generic.List<int>();
                    for(int i=0;i<triangles.Length;i+=3)
                    {
                        var a=skin.transform.TransformPoint(vertices[triangles[i]]);var b=skin.transform.TransformPoint(vertices[triangles[i+1]]);var c=skin.transform.TransformPoint(vertices[triangles[i+2]]);
                        float longest=Mathf.Max((a-b).sqrMagnitude,(a-c).sqrMagnitude,(b-c).sqrMagnitude);
                        bool high=(a.y+b.y+c.y)/3>bounds.min.y+height*.77f;
                        bool sliver=longest>height*height*.035f*.035f && longest/Mathf.Max(.00000001f,Vector3.Cross(b-a,c-a).magnitude)>25;
                        if(high && sliver){removed++;continue;}
                        keep.Add(triangles[i]);keep.Add(triangles[i+1]);keep.Add(triangles[i+2]);
                    }
                    mesh.SetTriangles(keep,sub);
                }
                mesh.RecalculateBounds();skin.sharedMesh=Save(mesh,folder+"/ResidentWoman_Cleaned.asset");
                Debug.Log("Trimmed "+removed+" long thin head-region triangles; original Rig.fbx preserved.");
            }
        }
        private static T Save<T>(T value,string path) where T:Object
        {
            var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old==null){AssetDatabase.CreateAsset(value,path);return value;}
            EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);Object.DestroyImmediate(value);return old;
        }
        public static Bounds SkinnedBounds(GameObject root)
        {
            var bounds=new Bounds();bool first=true;
            foreach(var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=new Mesh();renderer.BakeMesh(mesh);
                foreach(var v in mesh.vertices){var p=renderer.transform.TransformPoint(v);if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}
                Object.DestroyImmediate(mesh);
            }
            if(first)throw new InvalidOperationException("No skinned geometry.");return bounds;
        }

        [MenuItem("Mumi/Village NPCs/Create Appearance Review Scene")]
        public static void Review()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                for(int i=0;i<Keys.Length;i++)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Output+"/"+Keys[i]+"/VillageNPC_"+Keys[i]+".prefab");
                    var npc=(GameObject)PrefabUtility.InstantiatePrefab(prefab);npc.transform.position=new Vector3((i-1)*1.75f,0,0);
                }
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Review floor";floor.transform.position=new Vector3(0,-.1f,0);floor.transform.localScale=new Vector3(12,.2f,8);
                var floorMat=AssetDatabase.LoadAssetAtPath<Material>(Output+"/ReviewFloor.mat");if(floorMat==null){floorMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));floorMat.color=new Color(.2f,.22f,.23f);AssetDatabase.CreateAsset(floorMat,Output+"/ReviewFloor.mat");}floor.GetComponent<Renderer>().sharedMaterial=floorMat;
                var light=new GameObject("Review key",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.8f;light.transform.rotation=Quaternion.Euler(35,145,0);light.shadows=LightShadows.Soft;
                var camera=new GameObject("Review camera",typeof(Camera)).GetComponent<Camera>();camera.tag="MainCamera";camera.transform.position=new Vector3(0,1.05f,4.8f);camera.transform.LookAt(new Vector3(0,.9f,0));camera.fieldOfView=32;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.16f,.18f);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);RenderSettings.fog=false;RenderSettings.skybox=null;
                EditorSceneManager.SaveScene(scene,Output+"/NpcAppearanceReview.unity");
            }
            finally {SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
        }
    }
}
