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
    public static class NoblemanSetup
    {
        private const string Folder = "Assets/SampleMultiplayer/Prefabs/StoryCharacters/";

        [MenuItem("Mumi/Setup Nobleman Character")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var session = Object.FindFirstObjectByType<SampleNetworkSession>();
            if (session == null) throw new InvalidOperationException("Open SampleScene first.");
            var paths = AssetDatabase.FindAssets("", new[] { "Assets/MeshyImports" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx") && p.ToLowerInvariant().Contains("nobl")).ToArray();
            string modelPath = paths.First(p => p.Contains("Character_output"));
            foreach (string path in paths)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Generic; importer.importAnimation = true;
                var material = MaterialFor(path);
                if (material == null || material.mainTexture == null) throw new InvalidOperationException("Missing nobleman texture: " + path);
                foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), material);
                importer.SaveAndReimport();
            }
            var walk = ImportMotion(paths.First(p => p.Contains("Animation_Walking")), "Nobleman_Walk");
            var run = ImportMotion(paths.First(p => p.Contains("Animation_Running")), "Nobleman_Run");
            var visual = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            try
            {
                var bones = visual.GetComponentsInChildren<Transform>().Where(t => t != visual.transform).ToArray();
                walk.SampleAnimation(visual, 0);
                var rotations = bones.Select(t => t.localRotation).ToArray();
                var positions = bones.Select(t => t.localPosition).ToArray();
                walk.SampleAnimation(visual, walk.length * .5f);
                var idle = new AnimationClip { name = "Nobleman_Idle", frameRate = 30 };
                for (int i = 0; i < bones.Length; i++)
                {
                    var rotation = Quaternion.Slerp(rotations[i], bones[i].localRotation, .5f);
                    var position = (positions[i] + bones[i].localPosition) * .5f;
                    string path = AnimationUtility.CalculateTransformPath(bones[i], visual.transform);
                    SetPose(idle, path, rotation, position, 4);
                }
                KoreanBeautySetup.AddIdleBreathing(idle);
                idle = Save(idle, "Nobleman_Idle.anim");
                var rise = AirPose(idle, visual, "Nobleman_Jump", false);
                var fall = AirPose(idle, visual, "Nobleman_Fall", true);
                var land = Landing(idle, visual);
                var controller = Controller(idle, walk, run, rise, fall, land);
                idle.SampleAnimation(visual, 0);
                visual.name = "Nobleman Visual";
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => MaterialFor(modelPath)).ToArray();
                var animator = visual.GetComponent<Animator>();
                if (animator == null) animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Fit(visual, 1.85f);

                var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "MaleB_Player.prefab"));
                try
                {
                    root.name = "Nobleman_Player";
                    foreach (var child in root.transform.Cast<Transform>().ToArray())
                        if (child.GetComponentInChildren<Camera>(true) == null) Object.DestroyImmediate(child.gameObject);
                    foreach (var old in root.GetComponents<Animator>()) Object.DestroyImmediate(old);
                    visual.transform.SetParent(root.transform, false);
                    var player = new SerializedObject(root.GetComponent<SampleNetworkPlayer>());
                    player.FindProperty("animator").objectReferenceValue = animator; player.ApplyModifiedPropertiesWithoutUndo();
                    var animation = root.AddComponent<NoblemanAnimation>();
                    var animationSettings = new SerializedObject(animation);
                    animationSettings.FindProperty("animator").objectReferenceValue = animator; animationSettings.ApplyModifiedPropertiesWithoutUndo();
                    var discovery = new SerializedObject(root.GetComponent<PlayerDiscovery>());
                    discovery.FindProperty("playerDisplayName").stringValue = "양반"; discovery.ApplyModifiedPropertiesWithoutUndo();
                    var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "Nobleman_Player.prefab");
                    var portrait = CharacterSelectionSetup.Portrait(prefab, "Nobleman");
                    var so = new SerializedObject(session); Undo.RecordObject(session, "Replace playable nobleman");
                    so.FindProperty("playerPrefab").objectReferenceValue = prefab;
                    so.FindProperty("magistratePortrait").objectReferenceValue = portrait; so.ApplyModifiedProperties();
                    var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/SampleMultiplayer/Prefabs/SampleNetworkPrefabs.asset");
                    if (!list.PrefabList.Any(p => p.Prefab == prefab)) list.Add(new NetworkPrefab { Prefab = prefab });
                    EditorUtility.SetDirty(list);

                    var npc = Object.Instantiate(visual); npc.name = "Nobleman_Incognito";
                    try
                    {
                        var collider = npc.AddComponent<CapsuleCollider>(); collider.height = 1.8f; collider.center = Vector3.up * .9f; collider.radius = .28f;
                        var npcPrefab = PrefabUtility.SaveAsPrefabAsset(npc, Folder + "Nobleman_Incognito.prefab");
                        ReplaceSceneNobleman(npcPrefab, controller);
                    }
                    finally { Object.DestroyImmediate(npc); }
                    AssetDatabase.SaveAssets();
                }
                finally { Object.DestroyImmediate(root); }
            }
            finally { if (visual != null) Object.DestroyImmediate(visual); }
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene);
            EditorSceneManager.SaveScene(session.gameObject.scene);
        }

        private static Material MaterialFor(string path) => AssetDatabase.LoadAssetAtPath<Material>(System.IO.Path.GetDirectoryName(path).Replace('\\', '/') + "/BakedMaterial.mat");

        private static AnimationClip ImportMotion(string path, string name)
        {
            var clip = Object.Instantiate(AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__")));
            clip.name = name;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                if ((binding.path == "" || binding.path == "Armature" || binding.path == "Armature/Hips") &&
                    (binding.propertyName == "m_LocalPosition.x" || binding.propertyName == "m_LocalPosition.z"))
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, clip.length, AnimationUtility.GetEditorCurve(clip, binding).Evaluate(0)));
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true; settings.loopBlend = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return Save(clip, name + ".anim");
        }

        private static void SetPose(AnimationClip clip, string path, Quaternion rotation, Vector3 position, float duration)
        {
            for (int axis = 0; axis < 4; axis++) clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[axis], AnimationCurve.Constant(0, duration, rotation[axis]));
            for (int axis = 0; axis < 3; axis++) clip.SetCurve(path, typeof(Transform), "localPosition." + "xyz"[axis], AnimationCurve.Constant(0, duration, position[axis]));
        }

        private static Quaternion JumpOffset(string bone, bool falling)
        {
            float flex = falling ? .55f : 1f;
            if (bone == "LeftUpLeg" || bone == "RightUpLeg") return Quaternion.Euler(-24f * flex, 0, 0);
            if (bone == "LeftLeg" || bone == "RightLeg") return Quaternion.Euler(44f * flex, 0, 0);
            if (bone == "LeftFoot" || bone == "RightFoot") return Quaternion.Euler(-14f * flex, 0, 0);
            if (bone == "LeftArm") return Quaternion.Euler(-12, 0, falling ? -18 : -10);
            if (bone == "RightArm") return Quaternion.Euler(-12, 0, falling ? 18 : 10);
            if (bone == "Spine") return Quaternion.Euler(falling ? -3 : 6, 0, 0);
            return Quaternion.identity;
        }

        internal static AnimationClip AirPose(AnimationClip idle, GameObject visual, string name, bool falling)
        {
            idle.SampleAnimation(visual, 0);
            var clip = new AnimationClip { name = name, frameRate = 30 };
            foreach (var bone in visual.GetComponentsInChildren<Transform>().Where(t => t != visual.transform))
                SetPose(clip, AnimationUtility.CalculateTransformPath(bone, visual.transform), bone.localRotation * JumpOffset(bone.name, falling), bone.localPosition, 1);
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings); clip.EnsureQuaternionContinuity();
            return Save(clip, name + ".anim");
        }

        internal static AnimationClip Landing(AnimationClip idle, GameObject visual, string name = "Nobleman_Land")
        {
            idle.SampleAnimation(visual, 0);
            var clip = new AnimationClip { name = name, frameRate = 30 };
            foreach (var bone in visual.GetComponentsInChildren<Transform>().Where(t => t != visual.transform))
            {
                string path = AnimationUtility.CalculateTransformPath(bone, visual.transform);
                Quaternion start = bone.localRotation;
                for (int axis = 0; axis < 4; axis++)
                {
                    var curve = new AnimationCurve();
                    for (int frame = 0; frame <= 9; frame++)
                    {
                        float t = frame / 9f;
                        var pose = start * Quaternion.Slerp(Quaternion.identity, JumpOffset(bone.name, true), Mathf.Sin(t * Mathf.PI) * .65f);
                        curve.AddKey(t * .3f, pose[axis]);
                    }
                    clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[axis], curve);
                }
                for (int axis = 0; axis < 3; axis++)
                {
                    float value = bone.localPosition[axis];
                    clip.SetCurve(path, typeof(Transform), "localPosition." + "xyz"[axis], bone.name == "Hips" && axis == 1
                        ? new AnimationCurve(new Keyframe(0, value), new Keyframe(.12f, value - .035f), new Keyframe(.3f, value))
                        : AnimationCurve.Constant(0, .3f, value));
                }
            }
            clip.EnsureQuaternionContinuity();
            return Save(clip, name + ".anim");
        }

        private static AnimatorController Controller(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip rise, AnimationClip fall, AnimationClip land)
        {
            string path = Folder + "NoblemanLocomotion.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = controller.layers[0].stateMachine;
            foreach (var state in sm.states) sm.RemoveState(state.state);
            foreach (var tree in AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>()) Object.DestroyImmediate(tree, true);
            controller.parameters = new[] {
                new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float },
                new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true },
                new AnimatorControllerParameter { name = "VerticalSpeed", type = AnimatorControllerParameterType.Float } };
            var locomotion = sm.AddState("Locomotion");
            var movement = new BlendTree { name = "Idle Walk Run", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(movement, controller);
            movement.children = new[] { new ChildMotion { motion = idle, threshold = 0, timeScale = 1 },
                new ChildMotion { motion = walk, threshold = 4f / 7f, timeScale = 1 }, new ChildMotion { motion = run, threshold = 1, timeScale = 1 } };
            locomotion.motion = movement; sm.defaultState = locomotion;
            var airborne = sm.AddState("Airborne");
            var air = new BlendTree { name = "Fall Jump", blendParameter = "VerticalSpeed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(air, controller);
            air.children = new[] { new ChildMotion { motion = fall, threshold = -1, timeScale = 1 }, new ChildMotion { motion = rise, threshold = 1, timeScale = 1 } };
            airborne.motion = air;
            var landing = sm.AddState("Landing"); landing.motion = land;
            var jump = locomotion.AddTransition(airborne); jump.hasExitTime = false; jump.duration = .10f;
            jump.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            var touch = airborne.AddTransition(landing); touch.hasExitTime = false; touch.duration = .08f;
            touch.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            var recover = landing.AddTransition(locomotion); recover.hasExitTime = true; recover.exitTime = .8f; recover.duration = .08f;
            var repeatJump = landing.AddTransition(airborne); repeatJump.hasExitTime = false; repeatJump.duration = .05f;
            repeatJump.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
            EditorUtility.SetDirty(controller); return controller;
        }

        private static void Fit(GameObject visual, float height)
        {
            visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds; foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            visual.transform.localScale *= height / bounds.size.y;
            bounds = renderers[0].bounds; foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            visual.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        private static void ReplaceSceneNobleman(GameObject prefab, RuntimeAnimatorController controller)
        {
            var transforms = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            foreach (var t in transforms)
            {
                if (t == null) continue;
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == Folder + "Magistrate_Incognito.prefab" &&
                    PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                {
                    var replacement = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    Undo.RegisterCreatedObjectUndo(replacement, "Replace scene nobleman");
                    replacement.transform.SetParent(t.parent, false);
                    replacement.transform.SetPositionAndRotation(t.position, t.rotation);
                    replacement.name = "Nobleman - Incognito";
                    PrefabUtility.RecordPrefabInstancePropertyModifications(replacement.transform);
                    Undo.DestroyObjectImmediate(t.gameObject);
                }
                else if (t.name.ToLowerInvariant().StartsWith("rigged_incognito_nobleman"))
                {
                    var animator = t.GetComponent<Animator>(); if (animator == null) animator = Undo.AddComponent<Animator>(t.gameObject);
                    Undo.RecordObject(animator, "Connect placed nobleman idle");
                    animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                }
            }
        }

        private static T Save<T>(T asset, string file) where T : Object
        {
            string path = Folder + file; var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null) { AssetDatabase.CreateAsset(asset, path); return asset; }
            EditorUtility.CopySerialized(asset, existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(asset); return existing;
        }
    }
}
