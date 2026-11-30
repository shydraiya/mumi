using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class CharacterSelectionSetup
    {
        private const string Characters = "Assets/SampleMultiplayer/Prefabs/StoryCharacters/";
        private const string Portraits = "Assets/SampleMultiplayer/UI/CharacterPortraits/";

        [MenuItem("Mumi/Setup Character Selection")]
        public static void Setup()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode first.");
            var magistrate = AssetDatabase.LoadAssetAtPath<GameObject>(Characters+"Nobleman_Player.prefab");
            var male = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/Prefabs/SampleNetworkPlayer.prefab"));
            male.name = "MaleB Player";
            var discovery = new SerializedObject(male.GetComponent<PlayerDiscovery>());
            discovery.FindProperty("playerDisplayName").stringValue = "남성 B"; discovery.ApplyModifiedPropertiesWithoutUndo();
            var malePrefab = PrefabUtility.SaveAsPrefabAsset(male, Characters+"MaleB_Player.prefab");
            Object.DestroyImmediate(male);
            var magistrateRoot = PrefabUtility.LoadPrefabContents(Characters+"Nobleman_Player.prefab");
            try
            {
                var info = new SerializedObject(magistrateRoot.GetComponent<PlayerDiscovery>());
                info.FindProperty("playerDisplayName").stringValue = "양반"; info.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(magistrateRoot, Characters+"Nobleman_Player.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(magistrateRoot); }
            if (!AssetDatabase.IsValidFolder("Assets/SampleMultiplayer/UI")) AssetDatabase.CreateFolder("Assets/SampleMultiplayer", "UI");
            if (!AssetDatabase.IsValidFolder(Portraits.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/SampleMultiplayer/UI", "CharacterPortraits");
            var first = Portrait(magistrate, "Magistrate"); var second = Portrait(malePrefab, "MaleB");
            var session = Object.FindFirstObjectByType<SampleNetworkSession>();
            if (session == null) throw new System.InvalidOperationException("Open SampleScene first.");
            Undo.RecordObject(session, "Configure character selection");
            var so = new SerializedObject(session);
            so.FindProperty("playerPrefab").objectReferenceValue = magistrate;
            so.FindProperty("malePlayerPrefab").objectReferenceValue = malePrefab;
            so.FindProperty("magistratePortrait").objectReferenceValue = first;
            so.FindProperty("malePortrait").objectReferenceValue = second;
            so.ApplyModifiedProperties();
            session.GetComponent<NetworkManager>().NetworkConfig.PlayerPrefab = null;
            EditorUtility.SetDirty(session.GetComponent<NetworkManager>());
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/SampleMultiplayer/Prefabs/SampleNetworkPrefabs.asset");
            var listObject = new SerializedObject(list); var entries = listObject.FindProperty("List");
            foreach (var prefab in new[] { magistrate, malePrefab })
            {
                bool found = false;
                for (int i = 0; i < entries.arraySize; i++)
                    if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("Prefab").objectReferenceValue == prefab) found = true;
                if (found) continue;
                int next = entries.arraySize; entries.InsertArrayElementAtIndex(next);
                var entry = entries.GetArrayElementAtIndex(next);
                entry.FindPropertyRelative("Override").enumValueIndex = 0;
                entry.FindPropertyRelative("Prefab").objectReferenceValue = prefab;
                entry.FindPropertyRelative("SourcePrefabToOverride").objectReferenceValue = null;
                entry.FindPropertyRelative("OverridingTargetPrefab").objectReferenceValue = null;
                entry.FindPropertyRelative("SourceHashToOverride").longValue = 0;
            }
            listObject.ApplyModifiedProperties(); AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(session.gameObject.scene); EditorSceneManager.SaveScene(session.gameObject.scene);
        }

        internal static Sprite Portrait(GameObject prefab, string name)
        {
            var model = Object.Instantiate(prefab); model.transform.position = new Vector3(60, 0, 0);
            foreach (var transform in model.GetComponentsInChildren<Transform>()) transform.gameObject.layer = 31;
            foreach (var camera in model.GetComponentsInChildren<Camera>()) camera.enabled = false;
            foreach (var listener in model.GetComponentsInChildren<AudioListener>()) listener.enabled = false;
            var animator = model.GetComponentInChildren<Animator>();
            if (name == "Nobleman" || (name == "Magistrate" && prefab.name == "Nobleman_Player"))
                AssetDatabase.LoadAssetAtPath<AnimationClip>(Characters + "Nobleman_Idle.anim").SampleAnimation(animator.gameObject, .25f);
            else if (name == "KoreanBeauty")
                AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/SampleMultiplayer/Prefabs/StoryCharacters/KoreanBeauty_Idle.anim").SampleAnimation(animator.gameObject, .25f);
            else AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/CustomPackage/Animations/Male_Idle.anim").SampleAnimation(model, .25f);
            var cameraObject = new GameObject("Portrait Camera"); var portraitCamera = cameraObject.AddComponent<Camera>();
            portraitCamera.cullingMask = 1 << 31; portraitCamera.clearFlags = CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor = new Color(.15f,.20f,.22f); portraitCamera.fieldOfView = 39;
            cameraObject.transform.position = new Vector3(60, 1.22f, 2.9f); cameraObject.transform.LookAt(new Vector3(60, .98f, 0));
            var target = new RenderTexture(600, 600, 24); var previous = RenderTexture.active;
            var image = new Texture2D(600, 600, TextureFormat.RGB24, false);
            string path = Portraits+name+".png";
            try
            {
                portraitCamera.targetTexture = target; portraitCamera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,600,600),0,0); image.Apply(); File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                portraitCamera.targetTexture = null; RenderTexture.active = previous; target.Release();
                Object.DestroyImmediate(target); Object.DestroyImmediate(image); Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(model);
            }
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
