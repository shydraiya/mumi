using System;
using System.Linq;
using UnityEditor;
using Unity.Netcode;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class RoundRoleVisualSetup
    {
        [MenuItem("Mumi/Round Flow/Apply Corrected Role Models")]
        public static void Apply()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first");
            const string root="Assets/SampleMultiplayer/";
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(root+"RoundFlow/RoundSettings.asset");
            var paths=new[]{"Nobleman_Player","MaleB_Player","Gisaeng_Player","KoreanBeauty_Player"};
            var prefabs=paths.Select(p=>AssetDatabase.LoadAssetAtPath<GameObject>(root+"Prefabs/StoryCharacters/"+p+".prefab")).ToArray();
            if(settings==null || settings.roles.Length!=4 || prefabs.Any(p=>p==null || p.GetComponent<NetworkObject>()==null))
                throw new InvalidOperationException("Four playable role prefabs are required");
            Undo.RecordObject(settings,"Correct role models");
            for(int i=0;i<4;i++)settings.roles[i].playerPrefab=prefabs[i];
            EditorUtility.SetDirty(settings);AssetDatabase.SaveAssetIfDirty(settings);
            var list=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(root+"RoundFlow/RoundNetworkPrefabs.asset");
            Undo.RecordObject(list,"Register corrected role models");
            foreach(var entry in list.PrefabList.ToArray())list.Remove(entry);
            foreach(var prefab in prefabs)list.Add(new NetworkPrefab{Prefab=prefab});
            EditorUtility.SetDirty(list);AssetDatabase.SaveAssetIfDirty(list);
            JoseonUISetup.Rebuild();
            for(int i=0;i<4;i++)Debug.Log(settings.roles[i].name+" -> "+AssetDatabase.GetAssetPath(prefabs[i]));
        }
    }
}
