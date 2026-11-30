using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class WifeRigSetup
    {
        public const string Folder="Assets/SampleMultiplayer/Prefabs/StoryCharacters/WifeRig";
        public const string PlayerPath="Assets/SampleMultiplayer/Prefabs/StoryCharacters/Gisaeng_Player.prefab";
        public const string Source="Assets/CustomPackage/Prefabs/SM_Peddler_Female_2 1.prefab";

        [MenuItem("Mumi/Wife/Use Default Female Peddler")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first");
            EnsureFolder(Folder);EnsureFolder(Folder+"/Motion");
            var root=PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                // Keep the network/player root GUID and camera. Use the default model as a nested prefab.
                foreach(Transform child in root.transform.Cast<Transform>().ToArray())
                    if(child.GetComponentInChildren<Camera>(true)==null)Object.DestroyImmediate(child.gameObject);
                foreach(var old in root.GetComponents<Animator>())Object.DestroyImmediate(old);
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
                if(source==null)throw new InvalidOperationException("Default female peddler prefab missing");
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(source,root.scene);
                visual.name="Wife Visual";visual.transform.SetParent(root.transform,false);
                visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.identity;visual.transform.localScale=Vector3.one;
                var animator=visual.GetComponent<Animator>();
                animator.runtimeAnimatorController=Controller();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>())skin.updateWhenOffscreen=true;
                var player=new SerializedObject(root.GetComponent<SampleNetworkPlayer>());player.FindProperty("animator").objectReferenceValue=animator;player.ApplyModifiedPropertiesWithoutUndo();
                var presentation=root.GetComponent<NoblemanAnimation>();if(presentation==null)presentation=root.AddComponent<NoblemanAnimation>();
                var driver=new SerializedObject(presentation);driver.FindProperty("animator").objectReferenceValue=animator;driver.ApplyModifiedPropertiesWithoutUndo();
                var discovery=new SerializedObject(root.GetComponent<PlayerDiscovery>());discovery.FindProperty("playerDisplayName").stringValue="아내 · 선영";discovery.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"/Motion/Wife_Idle.anim").SampleAnimation(visual,0);
                PrefabUtility.SaveAsPrefabAsset(root,PlayerPath);AssetDatabase.SaveAssets();
                Debug.Log("Wife now uses the unmodified default female peddler meshes, materials and skeleton, with networked locomotion.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        private static AnimatorController Controller()
        {
            var idle=Motion("Woman_Idle","Idle",true);var walk=Motion("woman_walking","Walk",true);
            var run=Motion("Woman_run","Run",true);var jump=Motion("woman_Jump","Jump",false);
            string path=Folder+"/WifeLocomotion.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(controller!=null)return controller;
            controller=AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed",AnimatorControllerParameterType.Float);controller.AddParameter("Grounded",AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalSpeed",AnimatorControllerParameterType.Float);
            controller.parameters=controller.parameters.Select(p=>{if(p.name=="Grounded")p.defaultBool=true;return p;}).ToArray();
            var machine=controller.layers[0].stateMachine;var locomotion=machine.AddState("Locomotion");
            var blend=new BlendTree{name="Wife Idle Walk Run",blendParameter="Speed",useAutomaticThresholds=false};
            AssetDatabase.AddObjectToAsset(blend,controller);blend.children=new[]{new ChildMotion{motion=idle,threshold=0,timeScale=1},new ChildMotion{motion=walk,threshold=4f/7f,timeScale=1},new ChildMotion{motion=run,threshold=1,timeScale=1}};
            locomotion.motion=blend;machine.defaultState=locomotion;
            var air=machine.AddState("Airborne");air.motion=jump;air.speed=1.7f;
            var enter=machine.AddAnyStateTransition(air);enter.hasExitTime=false;enter.duration=.08f;enter.canTransitionToSelf=false;enter.AddCondition(AnimatorConditionMode.IfNot,0,"Grounded");
            var land=air.AddTransition(locomotion);land.hasExitTime=false;land.duration=.12f;land.AddCondition(AnimatorConditionMode.If,0,"Grounded");
            EditorUtility.SetDirty(controller);return controller;
        }
        private static AnimationClip Motion(string source,string name,bool loop)
        {
            var clip=Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/CustomPackage/Animations/"+source+".anim"));clip.name="Wife_"+name;
            var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/CustomPackage/Animations/Woman_Idle.anim");
            foreach(var binding in AnimationUtility.GetCurveBindings(clip))
                if(binding.path=="b_Bip_001" && binding.propertyName.StartsWith("m_LocalPosition."))
                {
                    bool horizontal=binding.propertyName.EndsWith(".x") || binding.propertyName.EndsWith(".z");
                    if(horizontal || name=="Jump")
                    {
                        var reference=AnimationUtility.GetEditorCurve(idle,binding);
                        float value=reference!=null?reference.Evaluate(0):AnimationUtility.GetEditorCurve(clip,binding).Evaluate(0);
                        AnimationUtility.SetEditorCurve(clip,binding,AnimationCurve.Constant(0,clip.length,value));
                    }
                }
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=loop;settings.loopBlend=loop;AnimationUtility.SetAnimationClipSettings(clip,settings);
            clip.EnsureQuaternionContinuity();return Save(clip,Folder+"/Motion/"+clip.name+".anim");
        }
        private static T Save<T>(T value,string path)where T:Object
        {var old=AssetDatabase.LoadAssetAtPath<T>(path);if(old==null){AssetDatabase.CreateAsset(value,path);return value;}EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);Object.DestroyImmediate(value);return old;}
        private static void EnsureFolder(string path)
        {if(AssetDatabase.IsValidFolder(path))return;string parent=path.Substring(0,path.LastIndexOf('/'));EnsureFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1));}
    }
}
