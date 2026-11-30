using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class CharacterShowcaseSetup
    {
        private const string Folder = "Assets/SampleMultiplayer/Prefabs/StoryCharacters/";

        [MenuItem("Mumi/Loop Placed Character Animations")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            var animators = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Animator>(true))
                .Where(a => a.enabled && a.GetComponentInParent<SampleNetworkPlayer>() == null && a.runtimeAnimatorController != null &&
                    (a.name.ToLowerInvariant().Contains("nobleman") || a.name.ToLowerInvariant().Contains("korean_beauty"))).ToArray();
            if (animators.Length == 0) throw new InvalidOperationException("No placed Meshy characters found.");
            foreach (var animator in animators)
            {
                bool female = animator.name.ToLowerInvariant().Contains("korean_beauty");
                string prefix = female ? "KoreanBeauty" : "Nobleman";
                var idle = Clip(prefix + "_Idle");
                AnimationClip jump, fall, land;
                if (female)
                {
                    var model = Object.Instantiate(animator.gameObject);
                    try
                    {
                        jump = NoblemanSetup.AirPose(idle, model, "KoreanBeauty_Jump", false);
                        fall = NoblemanSetup.AirPose(idle, model, "KoreanBeauty_Fall", true);
                        land = NoblemanSetup.Landing(idle, model, "KoreanBeauty_Land");
                    }
                    finally { Object.DestroyImmediate(model); }
                }
                else { jump = Clip("Nobleman_Jump"); fall = Clip("Nobleman_Fall"); land = Clip("Nobleman_Land"); }
                var controller = MakeController(prefix, new[] { idle, Clip(prefix + "_Walk"), Clip(female ? "KoreanBeauty_Walk" : "Nobleman_Run"), jump, fall, land }, female);
                Undo.RecordObject(animator, "Loop placed character animation");
                animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                if (animator.GetComponent<CharacterAnimationShowcase>() == null) Undo.AddComponent<CharacterAnimationShowcase>(animator.gameObject);
                EditorUtility.SetDirty(animator);
                Debug.Log("Animation showcase configured: " + animator.name);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        private static AnimationClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + name + ".anim");
            if (clip == null) throw new InvalidOperationException("Missing clip " + name);
            return clip;
        }

        private static AnimatorController MakeController(string prefix, AnimationClip[] clips, bool female)
        {
            string path = Folder + prefix + "Showcase.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = controller.layers[0].stateMachine;
            foreach (var state in sm.states) sm.RemoveState(state.state);
            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            var names = new[] { "Idle", "Walk", "Run", "Jump", "Fall", "Land" };
            var durations = new[] { 4f, 3f, 3f, .35f, .35f, .3f };
            var states = new AnimatorState[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                states[i] = sm.AddState(names[i], new Vector3(220 + i * 190, 100)); states[i].motion = clips[i];
                states[i].speed = i >= 3 ? clips[i].length / durations[i] : i == 2 && female ? 1.65f : 1;
            }
            for (int i = 0; i < states.Length; i++)
            {
                var transition = states[i].AddTransition(states[(i + 1) % states.Length]);
                transition.hasExitTime = true;
                transition.exitTime = durations[i] * states[i].speed / Mathf.Max(.001f, clips[i].length);
                transition.hasFixedDuration = true; transition.duration = i >= 3 ? .06f : .18f;
            }
            sm.defaultState = states[0]; EditorUtility.SetDirty(controller);
            return controller;
        }
    }
}
