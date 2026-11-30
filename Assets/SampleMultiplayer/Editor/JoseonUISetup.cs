using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class JoseonUISetup
    {
        [MenuItem("Mumi/Joseon UI/Apply Theme and Portraits")]
        public static void Apply()=>ApplyTheme(false);
        [MenuItem("Mumi/Joseon UI/Rebuild Portraits")]
        public static void Rebuild()=>ApplyTheme(true);
        private static void ApplyTheme(bool rebuild)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first");
            const string folder="Assets/SampleMultiplayer/RoundFlow/";
            var theme=AssetDatabase.LoadAssetAtPath<JoseonUITheme>(folder+"JoseonUITheme.asset");
            if(theme==null){theme=ScriptableObject.CreateInstance<JoseonUITheme>();AssetDatabase.CreateAsset(theme,folder+"JoseonUITheme.asset");}
            string[] names={"Magistrate","MaleB","Wife","Gisaeng"};
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(folder+"RoundSettings.asset");
            if(!AssetDatabase.IsValidFolder(folder+"Portraits"))AssetDatabase.CreateFolder(folder.TrimEnd('/'),"Portraits");
            theme.portraits=new Sprite[4];
            for(int i=0;i<4;i++)
            {
                string path=folder+"Portraits/"+names[i]+".png";
                theme.portraits[i]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if(theme.portraits[i]==null || rebuild)theme.portraits[i]=Portrait(settings.roles[i].playerPrefab,path);
            }
            EditorUtility.SetDirty(theme);AssetDatabase.SaveAssetIfDirty(theme);
            settings.uiTheme=theme;
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssetIfDirty(settings);
            Debug.Log("Joseon theme connected; 4 portraits, responsive Canvas UI, safe area and adjustable UI scale.");
        }
        private static Sprite Portrait(GameObject source,string path)
        {
            var model=UnityEngine.Object.Instantiate(source);model.hideFlags=HideFlags.HideAndDontSave;model.transform.position=new Vector3(60,0,0);
            foreach(var c in model.GetComponentsInChildren<Camera>(true))c.enabled=false;
            foreach(var a in model.GetComponentsInChildren<AudioListener>(true))a.enabled=false;
            var animator=model.GetComponentInChildren<Animator>();
            if(animator!=null && animator.runtimeAnimatorController!=null)
            {var idle=animator.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name.ToLowerInvariant().Contains("idle"));if(idle!=null)idle.SampleAnimation(animator.gameObject,.25f);}
            foreach(var t in model.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
            var renderers=model.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            var cameraObject=new GameObject("Portrait Camera",typeof(Camera));cameraObject.hideFlags=HideFlags.HideAndDontSave;
            var camera=cameraObject.GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.19f,.20f);
            camera.cullingMask=1<<31;camera.orthographic=true;camera.orthographicSize=bounds.size.y*.34f;camera.nearClipPlane=.01f;camera.farClipPlane=100;
            var focus=new Vector3(bounds.center.x,bounds.max.y-bounds.size.y*.30f,bounds.center.z);
            camera.transform.position=focus+Vector3.forward*bounds.size.y*2.5f;camera.transform.LookAt(focus);
            var lights=new GameObject[2];
            for(int i=0;i<2;i++)
            {
                var lightObject=new GameObject("Portrait Light "+i,typeof(Light));lights[i]=lightObject;lightObject.hideFlags=HideFlags.HideAndDontSave;
                var light=lightObject.GetComponent<Light>();light.type=LightType.Directional;light.intensity=i==0?1.7f:.9f;light.cullingMask=1<<31;
                lightObject.transform.rotation=Quaternion.Euler(i==0?25:5,i==0?155:225,0);
            }
            var target=new RenderTexture(800,600,24);var old=RenderTexture.active;var texture=new Texture2D(800,600,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,800,600),0,0);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(model);UnityEngine.Object.DestroyImmediate(cameraObject);foreach(var l in lights)UnityEngine.Object.DestroyImmediate(l);}
            AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
