using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class KoreanBeautySetup
    {
        private const string Folder = "Assets/SampleMultiplayer/Prefabs/StoryCharacters/";

        [MenuItem("Mumi/Setup Korean Beauty Character")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var session = Object.FindFirstObjectByType<SampleNetworkSession>();
            if (session == null) throw new InvalidOperationException("Open SampleScene first.");
            var paths = AssetDatabase.FindAssets("", new[] { "Assets/MeshyImports" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx") && p.ToLowerInvariant().Contains("korean_beauty")).ToArray();
            string modelPath = paths.First(p => p.Contains("Character_output"));
            string walkingPath = paths.First(p => p.Contains("Animation_Walking"));
            // Keep the Meshy skeleton and its native animation bindings intact.
            foreach (string path in new[] { modelPath, walkingPath })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = true;
                var bakedMaterial = AssetDatabase.LoadAssetAtPath<Material>(System.IO.Path.GetDirectoryName(path).Replace('\\', '/') + "/BakedMaterial.mat");
                if (bakedMaterial != null)
                    foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), bakedMaterial);
                importer.SaveAndReimport();
            }
            var sourceClip = AssetDatabase.LoadAllAssetsAtPath(walkingPath).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var walk = Object.Instantiate(sourceClip); walk.name = "KoreanBeauty_Walk";
            var settings = AnimationUtility.GetAnimationClipSettings(walk);
            settings.loopTime = true; settings.loopBlend = true;
            AnimationUtility.SetAnimationClipSettings(walk, settings);
            // Movement belongs to the network CharacterController, so remove forward drift.
            foreach (var binding in AnimationUtility.GetCurveBindings(walk))
                if ((binding.path == "" || binding.path == "Armature" || binding.path == "Armature/Hips") &&
                    (binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.z"))
                {
                    float value = AnimationUtility.GetEditorCurve(walk, binding).Evaluate(0);
                    AnimationUtility.SetEditorCurve(walk, binding, AnimationCurve.Constant(0, walk.length, value));
                }
            walk = Save(walk, Folder + "KoreanBeauty_Walk.anim");

            var visual = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            try
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(System.IO.Path.GetDirectoryName(modelPath).Replace('\\', '/') + "/BakedMaterial.mat");
                if (material != null)
                    foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                var bones = visual.GetComponentsInChildren<Transform>().Where(t => t != visual.transform).ToArray();
                walk.SampleAnimation(visual, 0);
                var first = bones.Select(t => t.localRotation).ToArray();
                var positions = bones.Select(t => t.localPosition).ToArray();
                walk.SampleAnimation(visual, walk.length * .5f);
                var idle = new AnimationClip { name = "KoreanBeauty_Idle", frameRate = 30 };
                for (int i = 0; i < bones.Length; i++)
                {
                    // Opposite walk phases average to a relaxed standing pose.
                    var rotation = Quaternion.Slerp(first[i], bones[i].localRotation, .5f);
                    string path = AnimationUtility.CalculateTransformPath(bones[i], visual.transform);
                    for (int axis = 0; axis < 4; axis++)
                        idle.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[axis], AnimationCurve.Constant(0, 2, rotation[axis]));
                    for (int axis = 0; axis < 3; axis++)
                    {
                        float value = (positions[i][axis] + bones[i].localPosition[axis]) * .5f;
                        idle.SetCurve(path, typeof(Transform), "localPosition." + "xyz"[axis], AnimationCurve.Constant(0, 2, value));
                    }
                }
                AddIdleBreathing(idle);
                idle.EnsureQuaternionContinuity();
                var idleSettings = AnimationUtility.GetAnimationClipSettings(idle); idleSettings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(idle, idleSettings);
                idle = Save(idle, Folder + "KoreanBeauty_Idle.anim");
                idle.SampleAnimation(visual, 0);

                string controllerPath = Folder + "KoreanBeautyLocomotion.controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                foreach (var state in controller.layers[0].stateMachine.states) controller.layers[0].stateMachine.RemoveState(state.state);
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(controllerPath).OfType<BlendTree>()) Object.DestroyImmediate(asset, true);
                controller.parameters = new[] { new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float } };
                var locomotion = controller.layers[0].stateMachine.AddState("Locomotion");
                var tree = new BlendTree { name = "Idle Walk Fast Walk", blendParameter = "Speed", useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, controller);
                tree.children = new[] { new ChildMotion { motion = idle, threshold = 0, timeScale = 1 },
                    new ChildMotion { motion = walk, threshold = .57f, timeScale = 1 },
                    new ChildMotion { motion = walk, threshold = 1, timeScale = 1.65f } };
                locomotion.motion = tree; controller.layers[0].stateMachine.defaultState = locomotion;
                EditorUtility.SetDirty(controller);

                var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "MaleB_Player.prefab"));
                try
                {
                    root.name = "KoreanBeauty_Player";
                    foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                        if (child.GetComponentInChildren<Camera>(true) == null) Object.DestroyImmediate(child.gameObject);
                    foreach (var old in root.GetComponents<Animator>()) Object.DestroyImmediate(old);
                    visual.name = "Korean Beauty"; visual.transform.SetParent(root.transform, false);
                    visual.transform.localPosition = Vector3.zero; visual.transform.localRotation = Quaternion.identity;
                    var bounds = new Bounds(); bool found = false;
                    foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                    { if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds); }
                    if (!found || bounds.size.y < .001f) throw new InvalidOperationException("Character has no visible geometry.");
                    visual.transform.localScale *= 1.7f / bounds.size.y;
                    var skins = visual.GetComponentsInChildren<Renderer>(); bounds = skins[0].bounds;
                    foreach (var skin in skins.Skip(1)) bounds.Encapsulate(skin.bounds);
                    visual.transform.position -= new Vector3(bounds.center.x - root.transform.position.x, bounds.min.y - root.transform.position.y, bounds.center.z - root.transform.position.z);
                    var animator = visual.GetComponent<Animator>();
                    if (animator == null) animator = visual.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var player = new SerializedObject(root.GetComponent<SampleNetworkPlayer>());
                    player.FindProperty("animator").objectReferenceValue = animator; player.ApplyModifiedPropertiesWithoutUndo();
                    var discovery = new SerializedObject(root.GetComponent<PlayerDiscovery>());
                    discovery.FindProperty("playerDisplayName").stringValue = "여성 A"; discovery.ApplyModifiedPropertiesWithoutUndo();
                    var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "KoreanBeauty_Player.prefab");
                    var portrait = CharacterSelectionSetup.Portrait(prefab, "KoreanBeauty");
                    Undo.RecordObject(session, "Add Korean Beauty selection");
                    var so = new SerializedObject(session);
                    so.FindProperty("femalePlayerPrefab").objectReferenceValue = prefab;
                    so.FindProperty("femalePortrait").objectReferenceValue = portrait; so.ApplyModifiedProperties();
                    var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/SampleMultiplayer/Prefabs/SampleNetworkPrefabs.asset");
                    if (!list.PrefabList.Any(p => p.Prefab == prefab)) list.Add(new NetworkPrefab { Prefab = prefab });
                    EditorUtility.SetDirty(list);
                    AssetDatabase.SaveAssets();
                }
                finally { Object.DestroyImmediate(root); }
            }
            finally { if (visual != null) Object.DestroyImmediate(visual); }
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
        }

        public static void AddIdleBreathing(AnimationClip clip)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            foreach (var path in bindings.Where(b => b.propertyName == "m_LocalRotation.x" || b.propertyName == "localRotation.x").Select(b => b.path).Distinct())
            {
                string bone = path.Split('/').Last();
                float amplitude = bone == "Spine" ? 2f : bone == "Spine01" ? 1f : bone == "neck" ? -1.2f : bone == "LeftArm" || bone == "RightArm" ? .9f : 0f;
                if (amplitude == 0) continue;
                var rotation = new Quaternion();
                for (int axis = 0; axis < 4; axis++)
                {
                    var binding = bindings.First(b => b.path == path && (b.propertyName == "m_LocalRotation." + "xyzw"[axis] || b.propertyName == "localRotation." + "xyzw"[axis]));
                    rotation[axis] = AnimationUtility.GetEditorCurve(clip, binding).Evaluate(0);
                }
                for (int axis = 0; axis < 4; axis++)
                {
                    var curve = new AnimationCurve();
                    for (int frame = 0; frame <= 120; frame++)
                    {
                        float time = frame / 30f;
                        float breath = (1f - Mathf.Cos(time * Mathf.PI * .5f)) * .5f;
                        var pose = rotation * Quaternion.Euler(amplitude * breath, 0, 0);
                        curve.AddKey(time, pose[axis]);
                    }
                    clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[axis], curve);
                }
            }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        private static T Save<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null) { AssetDatabase.CreateAsset(asset, path); return asset; }
            EditorUtility.CopySerialized(asset, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(asset); return existing;
        }
    }
}

