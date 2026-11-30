using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    // New assets only: the previous playable prefabs and Meshy sources remain available.
    public static class PlayerModelsV2Setup
    {
        public const string Output="Assets/SampleMultiplayer/PlayerModelsV2";
        public const string Source="Assets/MeshyImports/PlayerModelsV2";
        public static readonly string[] Keys={"Magistrate","Husband"};
        public static readonly string[] Motions={"Idle","Walk","Run","Jump","Fall","Land"};
        public static AnimationClip Clip(string key,string motion)=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Output+"/"+key+"/"+motion+".anim");

        [MenuItem("Mumi/Player Models V2/Build and Connect")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play Mode.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            for(int i=0;i<Keys.Length;i++)BuildCharacter(Keys[i],i,settings);
            MagistrateObservationSetup.Configure(settings);
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();
            ReviewScene();RenderPoses();
        }

        [MenuItem("Mumi/Player Models V2/Import Meshy Jeonrip Magistrate")]
        public static void BuildJeonripMagistrate()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play Mode.");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            BuildCharacter("Magistrate",0,settings,"Assets/MeshyImports/MagistrateJeonripV3","Assets/SampleMultiplayer/PlayerModelsV3",false);
            MagistrateObservationSetup.Configure(settings);EditorUtility.SetDirty(settings);AssetDatabase.SaveAssets();ReviewScene();RenderPoses();
        }
        private static void BuildCharacter(string key,int index,RoundSettings settings,string sourceRoot=Source,string outputRoot=Output,bool correctHat=true)
        {
            string dir=outputRoot+"/"+key;Directory.CreateDirectory(dir);AssetDatabase.Refresh();
            AnimationClip Read(string file,string name=null)=>SourceClip(key,file,name,sourceRoot);
            AnimationClip Copy(string name,AnimationClip source,float start,float end,float duration,bool loop,Vector3 hips,bool air)=>CopyMotion(key,name,source,start,end,duration,loop,hips,air,outputRoot);
            var material=MaterialFor(key,dir,sourceRoot);
            foreach(var file in new[]{"Rig","Walking","Running","Motions"})
            {
                string path=sourceRoot+"/"+key+"/"+file+".fbx";
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=true;
                importer.optimizeGameObjects=false;importer.isReadable=true;
                foreach(var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded),material);
                importer.SaveAndReimport();
            }
            var visual=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(sourceRoot+"/"+key+"/Rig.fbx"));
            GameObject root=null;
            try
            {
                var idleSource=Read("Motions","Idle");
                idleSource.SampleAnimation(visual,0);
                var hips=visual.GetComponentsInChildren<Transform>().Single(t=>t.name=="Hips");
                var neutral=hips.localPosition;
                if(index==0&&correctHat)CorrectOfficialHat(visual,dir);
                var clips=new[]{Copy("Idle",idleSource,0,4,4,true,neutral,false),
                    Copy("Walk",Read("Walking"),0,1.033333f,1.033333f,true,neutral,false),
                    Copy("Run",Read("Running"),0,.633333f,.633333f,true,neutral,false),
                    Copy("Jump",Read("Motions","Regular_Jump"),.53f,.82f,.30f,false,neutral,true),
                    Copy("Fall",Read("Motions","Regular_Jump"),.84f,1.02f,.30f,false,neutral,true),
                    Copy("Land",Read("Motions","Regular_Jump"),1.10f,1.866666f,.36f,false,neutral,false)};
                clips[0].SampleAnimation(visual,0);
                visual.name="Visual";
                foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>()){skin.updateWhenOffscreen=true;skin.sharedMaterials=skin.sharedMaterials.Select(_=>material).ToArray();}
                var bounds=ModelBounds(visual);visual.transform.localScale*= (index==0?1.75f:1.80f)/bounds.size.y;
                bounds=ModelBounds(visual);visual.transform.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                // Meshy armature's local Z is world up. Keep horizontal motion in place;
                // ground clips retain their authored crouch/bob, corrected to the floor.
                foreach(int n in new[]{0,1,2,5})GroundClip(clips[n],visual);
                clips[0].SampleAnimation(visual,0);
                var animator=visual.GetComponent<Animator>();if(animator==null)animator=visual.AddComponent<Animator>();
                animator.runtimeAnimatorController=Controller(key,clips,false,outputRoot);animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                string basePath="Assets/SampleMultiplayer/Prefabs/StoryCharacters/"+(index==0?"Nobleman_Player":"MaleB_Player")+".prefab";
                root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(basePath));
                if(PrefabUtility.IsPartOfPrefabInstance(root))PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                root.name=key+"_Player";
                foreach(var child in root.transform.Cast<Transform>().ToArray())if(child.GetComponentInChildren<Camera>(true)==null)Object.DestroyImmediate(child.gameObject);
                foreach(var old in root.GetComponents<Animator>())Object.DestroyImmediate(old);
                visual.transform.SetParent(root.transform,false);
                SetReference(root.GetComponent<SampleNetworkPlayer>(),"animator",animator);
                var drive=root.GetComponent<NoblemanAnimation>();if(drive==null)drive=root.AddComponent<NoblemanAnimation>();
                SetReference(drive,"animator",animator);
                var data=new SerializedObject(root.GetComponent<PlayerDiscovery>());data.FindProperty("playerDisplayName").stringValue=index==0?"사또":"남편";data.ApplyModifiedPropertiesWithoutUndo();
                var prefab=PrefabUtility.SaveAsPrefabAsset(root,dir+"/"+key+"_Player.prefab");
                settings.roles[index].playerPrefab=prefab;
                var list=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(RoundFlowSetup.Root+"/RoundNetworkPrefabs.asset");
                if(!list.PrefabList.Any(p=>p.Prefab==prefab))list.Add(new NetworkPrefab{Prefab=prefab});EditorUtility.SetDirty(list);
                Controller(key,clips,true,outputRoot);
                Debug.Log(key+": "+visual.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(r=>r.sharedMesh.triangles.Length/3)+" triangles; "+hips.GetComponentsInChildren<Transform>().Length+" bones; six motions connected.");
            }
            finally {if(root!=null)Object.DestroyImmediate(root);if(visual!=null)Object.DestroyImmediate(visual);}
        }

        private static void SetReference(Object target,string property,Object value){var so=new SerializedObject(target);so.FindProperty(property).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
        public static Bounds ModelBounds(GameObject visual){var bounds=VillageNpcSetup.SkinnedBounds(visual);foreach(var r in visual.GetComponentsInChildren<MeshRenderer>())bounds.Encapsulate(r.bounds);return bounds;}
        private static AnimationClip SourceClip(string key,string file,string name=null,string sourceRoot=Source)=>AssetDatabase.LoadAllAssetsAtPath(sourceRoot+"/"+key+"/"+file+".fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__")&&(name==null||c.name==name));
        private static AnimationClip CopyMotion(string key,string name,AnimationClip source,float start,float end,float duration,bool loop,Vector3 hips,bool air,string outputRoot=Output)
        {
            var clip=new AnimationClip{name=name,frameRate=30};
            foreach(var b in AnimationUtility.GetCurveBindings(source))
            {
                var original=AnimationUtility.GetEditorCurve(source,b);var curve=new AnimationCurve();
                int frames=Mathf.CeilToInt(duration*30);
                for(int i=0;i<=frames;i++)
                {
                    float t=duration*i/frames;float value=original.Evaluate(Mathf.Lerp(start,end,t/duration));
                    if(b.path=="Armature"&&b.propertyName.StartsWith("m_LocalPosition."))value=0;
                    if(b.path=="Armature/Hips"&&b.propertyName.StartsWith("m_LocalPosition."))
                    {
                        int axis="xyz".IndexOf(b.propertyName.Last());
                        if(axis<2||air)value=hips[axis];
                    }
                    curve.AddKey(t,value);
                }
                AnimationUtility.SetEditorCurve(clip,b,curve);
            }
            clip.EnsureQuaternionContinuity();var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=loop;settings.loopBlend=loop;AnimationUtility.SetAnimationClipSettings(clip,settings);
            return Save(clip,outputRoot+"/"+key+"/"+name+".anim");
        }
        private static void GroundClip(AnimationClip clip,GameObject visual)
        {
            var b=EditorCurveBinding.FloatCurve("Armature/Hips",typeof(Transform),"m_LocalPosition.z");
            var original=AnimationUtility.GetEditorCurve(clip,b);var curve=new AnimationCurve();
            int frames=Mathf.CeilToInt(clip.length*30);
            // Work on an immutable copy; editing the clip while sampling would feed corrections back in.
            for(int i=0;i<=frames;i++){float t=clip.length*i/frames;clip.SampleAnimation(visual,t);float min=VillageNpcSetup.SkinnedBounds(visual).min.y;curve.AddKey(t,original.Evaluate(t)-min/visual.transform.localScale.x);}
            AnimationUtility.SetEditorCurve(clip,b,curve);EditorUtility.SetDirty(clip);
        }
        private static Material MaterialFor(string key,string folder,string sourceRoot=Source)
        {
            string textures=sourceRoot+"/"+key+"/Source_textures/";
            if(!File.Exists(textures+"base_color.png"))
            {
                Directory.CreateDirectory(textures);File.Copy(sourceRoot+"/"+key+"/Source_base_color.png",textures+"base_color.png",true);AssetDatabase.Refresh();
            }
            foreach(string name in new[]{"base_color","normal","roughness","metallic"}){var im=AssetImporter.GetAtPath(textures+name+".png") as TextureImporter;if(im==null)continue;im.textureType=name=="normal"?TextureImporterType.NormalMap:TextureImporterType.Default;im.sRGBTexture=name=="base_color";im.maxTextureSize=2048;im.SaveAndReimport();}
            var mat=AssetDatabase.LoadAssetAtPath<Material>(folder+"/"+key+".mat");if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,folder+"/"+key+".mat");}
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(textures+"base_color.png"));mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Smoothness",key=="Magistrate"?.22f:.12f);mat.SetFloat("_Metallic",0);
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(textures+"normal.png");mat.SetTexture("_BumpMap",normal);mat.SetFloat("_BumpScale",.65f);if(normal!=null)mat.EnableKeyword("_NORMALMAP");else mat.DisableKeyword("_NORMALMAP");EditorUtility.SetDirty(mat);return mat;
        }
        private static void CorrectOfficialHat(GameObject visual,string folder)
        {
            // The generated hat was conical. Replace only that region with a short-winged
            // black samo, attached to the same animated head; source FBX is untouched.
            var head=visual.GetComponentsInChildren<Transform>().Single(t=>t.name=="Head");
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked=new Mesh();skin.BakeMesh(baked);var posed=baked.vertices;var mesh=Object.Instantiate(skin.sharedMesh);
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    var triangles=mesh.GetTriangles(sub);var keep=new System.Collections.Generic.List<int>();
                    for(int i=0;i<triangles.Length;i+=3)
                    {
                        var a=head.InverseTransformPoint(skin.transform.TransformPoint(posed[triangles[i]]));var b=head.InverseTransformPoint(skin.transform.TransformPoint(posed[triangles[i+1]]));var c=head.InverseTransformPoint(skin.transform.TransformPoint(posed[triangles[i+2]]));
                        if(Mathf.Max(a.y,b.y,c.y)>.165f)continue;
                        keep.Add(triangles[i]);keep.Add(triangles[i+1]);keep.Add(triangles[i+2]);
                    }
                    mesh.SetTriangles(keep,sub);
                }
                mesh.name="OfficialBody";mesh.RecalculateBounds();skin.sharedMesh=Save(mesh,folder+"/OfficialBody.asset");Object.DestroyImmediate(baked);
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Samo.mat");if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,folder+"/Samo.mat");}mat.color=new Color(.035f,.038f,.042f);mat.SetFloat("_Smoothness",.18f);EditorUtility.SetDirty(mat);
            HatPart(head,"Samo front",new Vector3(0,.255f,-.025f),new Vector3(.29f,.15f,.24f),Vector3.zero,mat,folder);
            HatPart(head,"Samo crown",new Vector3(0,.33f,-.07f),new Vector3(.25f,.24f,.16f),Vector3.zero,mat,folder);
            HatPart(head,"Samo left wing",new Vector3(-.25f,.29f,-.11f),new Vector3(.30f,.105f,.022f),new Vector3(0,-12,-8),mat,folder);
            HatPart(head,"Samo right wing",new Vector3(.25f,.29f,-.11f),new Vector3(.30f,.105f,.022f),new Vector3(0,12,8),mat,folder);
        }
        private static void HatPart(Transform parent,string name,Vector3 position,Vector3 scale,Vector3 angles,Material material,string folder)
        {
            var verts=new System.Collections.Generic.List<Vector3>();var tris=new System.Collections.Generic.List<int>();
            var ring=new[]{new Vector2(-.38f,-.5f),new Vector2(.38f,-.5f),new Vector2(.5f,-.38f),new Vector2(.5f,.38f),new Vector2(.38f,.5f),new Vector2(-.38f,.5f),new Vector2(-.5f,.38f),new Vector2(-.5f,-.38f)};
            for(int j=0;j<4;j++)for(int i=0;i<8;i++){float inset=j==0||j==3?.92f:1;float y=new[]{-.5f,-.40f,.40f,.5f}[j];verts.Add(new Vector3(ring[i].x*inset,y,ring[i].y*inset));}
            for(int j=0;j<3;j++)for(int i=0;i<8;i++){int a=j*8+i,b=j*8+(i+1)%8,c=b+8,d=a+8;tris.AddRange(new[]{a,d,b,b,d,c});}
            for(int i=1;i<7;i++){tris.AddRange(new[]{0,i,i+1,24,24+i+1,24+i});}
            var mesh=new Mesh{name=name};mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();mesh=Save(mesh,folder+"/"+name.Replace(' ','_')+".asset");
            var part=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));part.GetComponent<MeshFilter>().sharedMesh=mesh;part.transform.SetParent(parent,false);part.transform.localPosition=position;part.transform.localScale=scale;part.transform.localRotation=Quaternion.Euler(angles);part.GetComponent<Renderer>().sharedMaterial=material;
        }
        private static AnimatorController Controller(string key,AnimationClip[] clips,bool review,string outputRoot=Output)
        {
            string path=outputRoot+"/"+key+"/"+(review?"MotionReview":"Locomotion")+".controller";
            var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);if(c==null)c=AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm=c.layers[0].stateMachine;foreach(var state in sm.states)sm.RemoveState(state.state);foreach(var tree in AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>())Object.DestroyImmediate(tree,true);
            c.parameters=new[]{new AnimatorControllerParameter{name="Speed",type=AnimatorControllerParameterType.Float},new AnimatorControllerParameter{name="Grounded",type=AnimatorControllerParameterType.Bool,defaultBool=true},new AnimatorControllerParameter{name="VerticalSpeed",type=AnimatorControllerParameterType.Float}};
            if(review){foreach(int i in Enumerable.Range(0,6)){var state=sm.AddState(Motions[i]);state.motion=clips[i];if(i==0)sm.defaultState=state;}EditorUtility.SetDirty(c);return c;}
            var move=sm.AddState("Locomotion");sm.defaultState=move;var movement=new BlendTree{name="Idle Walk Run",blendParameter="Speed",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(movement,c);
            movement.children=new[]{new ChildMotion{motion=clips[0],threshold=0,timeScale=1},new ChildMotion{motion=clips[1],threshold=4f/7,timeScale=1},new ChildMotion{motion=clips[2],threshold=1,timeScale=1}};move.motion=movement;
            var air=sm.AddState("Airborne");var treeAir=new BlendTree{name="Fall Jump",blendParameter="VerticalSpeed",useAutomaticThresholds=false};AssetDatabase.AddObjectToAsset(treeAir,c);treeAir.children=new[]{new ChildMotion{motion=clips[4],threshold=-1,timeScale=1},new ChildMotion{motion=clips[3],threshold=1,timeScale=1}};air.motion=treeAir;
            var land=sm.AddState("Landing");land.motion=clips[5];
            var t=move.AddTransition(air);t.hasExitTime=false;t.duration=.08f;t.AddCondition(AnimatorConditionMode.IfNot,0,"Grounded");
            t=air.AddTransition(land);t.hasExitTime=false;t.duration=.06f;t.AddCondition(AnimatorConditionMode.If,0,"Grounded");
            t=land.AddTransition(move);t.hasExitTime=true;t.exitTime=.85f;t.duration=.08f;
            t=land.AddTransition(air);t.hasExitTime=false;t.duration=.05f;t.AddCondition(AnimatorConditionMode.IfNot,0,"Grounded");
            EditorUtility.SetDirty(c);return c;
        }
        private static T Save<T>(T value,string path) where T:Object{var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old==null){AssetDatabase.CreateAsset(value,path);return value;}EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);Object.DestroyImmediate(value);return old;}

        [MenuItem("Mumi/Player Models V2/Create Motion Review Scene")]
        public static void ReviewScene()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play Mode.");
            var previous=SceneManager.GetActiveScene();bool replaceOpenReview=previous.path==Output+"/PlayerMotionReview.unity";var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            if(replaceOpenReview)EditorSceneManager.CloseScene(previous,true);
            try
            {
                SceneManager.SetActiveScene(scene);
                for(int i=0;i<2;i++)
                {
                    var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
                    var player=Object.Instantiate(settings.roles[i].playerPrefab);
                    var visual=player.transform.Find("Visual").gameObject;visual.transform.SetParent(null,true);visual.name=Keys[i];
                    // Keep the blood skin with its rig, without networking or investigation triggers in this review scene.
                    foreach(var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>())if(skin.name==MagistrateBloodVisualSetup.VisualName)skin.transform.SetParent(visual.transform,true);
                    Object.DestroyImmediate(player);visual.transform.position+=Vector3.right*(i==0?-1.05f:1.05f);
                    string folder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(settings.roles[i].playerPrefab)).Replace('\\','/');
                    var animator=visual.GetComponent<Animator>();animator.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<AnimatorController>(folder+"/MotionReview.controller");
                    visual.AddComponent<PlayerModelMotionReview>();
                }
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Review floor";floor.transform.position=new Vector3(0,-.1f,0);floor.transform.localScale=new Vector3(12,.2f,8);
                var mat=AssetDatabase.LoadAssetAtPath<Material>(Output+"/ReviewFloor.mat");if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.color=new Color(.19f,.18f,.16f);AssetDatabase.CreateAsset(mat,Output+"/ReviewFloor.mat");}floor.GetComponent<Renderer>().sharedMaterial=mat;
                var light=new GameObject("Key",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.8f;light.transform.rotation=Quaternion.Euler(35,155,0);light.shadows=LightShadows.Soft;
                var camera=new GameObject("Review Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();camera.tag="MainCamera";camera.transform.position=new Vector3(0,1.35f,6.2f);camera.transform.LookAt(new Vector3(0,.95f,0));camera.fieldOfView=32;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.14f,.15f);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);RenderSettings.fog=false;RenderSettings.skybox=null;
                EditorSceneManager.SaveScene(scene,Output+"/PlayerMotionReview.unity");
            }
            finally{if(!replaceOpenReview){SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}}
        }

        [MenuItem("Mumi/Player Models V2/Render Poses and Portraits")]
        public static void RenderPoses()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play Mode.");
            Directory.CreateDirectory("Artifacts/PlayerModelsV2");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            for(int i=0;i<2;i++)
            {
                string key=Keys[i];var root=Object.Instantiate(settings.roles[i].playerPrefab);
                var preview=new PreviewRenderUtility();
                try
                {
                    foreach(var cam in root.GetComponentsInChildren<Camera>())cam.enabled=false;
                    foreach(var listener in root.GetComponentsInChildren<AudioListener>())listener.enabled=false;
                    preview.AddSingleGO(root);preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.13f,.15f,.16f);preview.camera.fieldOfView=32;
                    preview.lights[0].intensity=1.5f;preview.lights[0].transform.rotation=Quaternion.Euler(35,150,0);preview.lights[1].intensity=.8f;preview.lights[1].transform.rotation=Quaternion.Euler(330,30,0);preview.ambientColor=new Color(.5f,.5f,.5f);
                    var visual=root.transform.Find("Visual").gameObject;
                    AnimationClip Pose(string name)=>visual.GetComponent<Animator>().runtimeAnimatorController.animationClips.Single(c=>c.name==name);
                    visual.GetComponent<Animator>().enabled=false;
                    for(int m=0;m<6;m++)
                    {
                        Pose(Motions[m]).SampleAnimation(visual,m==3||m==4?.18f:m==5?.16f:.25f);
                        preview.camera.transform.position=new Vector3(2.0f,1.25f,3.6f);preview.camera.transform.LookAt(new Vector3(0,.94f,0));
                        var image=RenderBaked(preview,root,800,900);File.WriteAllBytes("Artifacts/PlayerModelsV2/"+key+"_"+Motions[m]+".png",image.EncodeToPNG());Object.DestroyImmediate(image);
                    }
                    Pose("Idle").SampleAnimation(visual,.25f);preview.camera.transform.position=new Vector3(.1f,1.18f,3.25f);preview.camera.transform.LookAt(new Vector3(0,.95f,0));var portrait=RenderBaked(preview,root,600,600);string path=Path.GetDirectoryName(AssetDatabase.GetAssetPath(settings.roles[i].playerPrefab)).Replace('\\','/')+"/Portrait.png";File.WriteAllBytes(path,portrait.EncodeToPNG());Object.DestroyImmediate(portrait);
                    AssetDatabase.ImportAsset(path);var im=(TextureImporter)AssetImporter.GetAtPath(path);im.textureType=TextureImporterType.Sprite;im.spriteImportMode=SpriteImportMode.Single;im.mipmapEnabled=false;im.SaveAndReimport();settings.uiTheme.portraits[i]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }
                finally {preview.Cleanup();if(root!=null)Object.DestroyImmediate(root);}
            }
            EditorUtility.SetDirty(settings.uiTheme);AssetDatabase.SaveAssets();
        }
        private static Texture2D RenderBaked(PreviewRenderUtility preview,GameObject root,int width,int height)
        {
            var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>();var proxies=new System.Collections.Generic.List<GameObject>();
            try
            {
                foreach(var skin in skins){var mesh=new Mesh();skin.BakeMesh(mesh,true);var proxy=new GameObject("Preview pose",typeof(MeshFilter),typeof(MeshRenderer));proxy.transform.SetParent(skin.transform,false);proxy.GetComponent<MeshFilter>().sharedMesh=mesh;proxy.GetComponent<Renderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;proxies.Add(proxy);}
                preview.BeginStaticPreview(new Rect(0,0,width,height));preview.Render(true);return preview.EndStaticPreview();
            }
            finally{foreach(var proxy in proxies){Object.DestroyImmediate(proxy.GetComponent<MeshFilter>().sharedMesh);Object.DestroyImmediate(proxy);}foreach(var skin in skins)skin.enabled=true;}
        }
    }
}
