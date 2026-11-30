using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class MumiWindowsBuild
    {
        public static readonly string[] Scenes={"Assets/Scenes/MainMenu.unity","Assets/Scenes/Lobby.unity",RoundFlowSetup.VillagePath,"Assets/Scenes/Resolution.unity"};
        public const string Output="Builds/Windows64/Mumi.exe";
        private const string Reports="Artifacts/Build";
        [Serializable] private sealed class Status
        {public string state,message,output;public long bytes;public int warnings,errors;public double seconds;}
        private static void WriteStatus(string state,string message,BuildReport report=null)
        {
            Directory.CreateDirectory(Reports);
            var status=new Status{state=state,message=message,output=Path.GetFullPath(Output)};
            if(report!=null){status.bytes=(long)report.summary.totalSize;status.warnings=(int)report.summary.totalWarnings;status.errors=(int)report.summary.totalErrors;status.seconds=report.summary.totalTime.TotalSeconds;}
            File.WriteAllText(Reports+"/status.json",JsonUtility.ToJson(status,true));
        }
        [MenuItem("Mumi/Build/Validate Windows Build")]
        public static void Validate()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode before building.");
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64))throw new Exception("Windows build support is not installed.");
            for(int i=0;i<EditorSceneManager.sceneCount;i++)if(EditorSceneManager.GetSceneAt(i).isDirty)throw new Exception("Save the open scene before building.");
            foreach(var scene in Scenes)if(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene)==null)throw new Exception("Missing scene: "+scene);
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            if(settings==null || settings.roles.Length!=4)throw new Exception("Missing round settings or four roles.");
            if(!settings.ValidateEvidence(out string evidenceError))throw new Exception("Invalid round evidence: "+evidenceError);
            if(!settings.ValidateScoring(out string scoreError))throw new Exception(scoreError);
            var dependencies=AssetDatabase.GetDependencies(Scenes,true);var text=new StringBuilder();
            void Require(UnityEngine.Object asset,string label)
            {
                if(asset==null)throw new Exception("Missing build reference: "+label);
                string path=AssetDatabase.GetAssetPath(asset);
                if(!dependencies.Contains(path))throw new Exception("Unreachable build asset: "+label+" "+path);
                text.AppendLine("PASS "+label+" -> "+path);
            }
            Require(settings,"RoundSettings");Require(settings.uiTheme,"UI theme");
            foreach(var role in settings.roles){Require(role.playerPrefab,role.name+" model");if(string.IsNullOrWhiteSpace(role.brief))throw new Exception("Missing role brief: "+role.name);}
            if(settings.investigationMusic.Length!=2 || settings.soloRoleDialogues.Length!=3)throw new Exception("Incomplete music/NPC configuration.");
            foreach(var clip in settings.investigationMusic)Require(clip,"Investigation music");Require(settings.votingMusic,"Voting music");Require(settings.epilogueMusic,"Epilogue music");
            foreach(var clip in new[]{settings.doorOpenSound,settings.doorCloseSound,settings.paperInspectSound,settings.objectInspectSound,settings.clothInspectSound,settings.traceInspectSound,settings.evidencePickupSound})Require(clip,"Interaction sound");
            Require(settings.soloReplyPrefab,"Solo reply model");
            foreach(var npc in settings.soloRoleDialogues){Require(npc,"Solo NPC "+npc.displayName);foreach(var topic in npc.topics){Require(topic.testimony,"Initial testimony");Require(topic.truth,"Proof testimony");}}
            var names=new[]{settings.mainScene,settings.lobbyScene,settings.villageScene,settings.resolutionScene};
            if(!Scenes.Select(Path.GetFileNameWithoutExtension).SequenceEqual(names))throw new Exception("Scene names do not match RoundSettings.");
            text.AppendLine("PASS four scene routes, four embedded role briefs and scoring/evidence validation");
            text.AppendLine("Dependency assets: "+dependencies.Length);
            Directory.CreateDirectory(Reports);File.WriteAllText(Reports+"/preflight.txt",text.ToString());File.WriteAllLines(Reports+"/dependencies.txt",dependencies);
        }
        [MenuItem("Mumi/Build/Prepare Windows Settings")]
        public static void Prepare()
        {
            Validate();
            EditorBuildSettings.scenes=Scenes.Select(p=>new EditorBuildSettingsScene(p,true)).Concat(EditorBuildSettings.scenes.Where(s=>!Scenes.Contains(s.path)).Select(s=>new EditorBuildSettingsScene(s.path,false))).ToArray();
            // Unity 6.3 already renders with Render Graph when the compatibility define is absent.
            // Clear the hidden legacy serialized flag that would otherwise fail URP's build validator.
            var global=AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/Settings/UniversalRenderPipelineGlobalSettings.asset");
            if(global!=null)
            {
                var so=new SerializedObject(global);var iterator=so.GetIterator();
                while(iterator.Next(true))if(iterator.name=="m_EnableRenderCompatibilityMode" && iterator.propertyType==SerializedPropertyType.Boolean)iterator.boolValue=false;
                so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(global);AssetDatabase.SaveAssetIfDirty(global);
            }
        }
        [MenuItem("Mumi/Build/Build Windows x64")]
        public static void Build()
        {
            try
            {
                WriteStatus("preflight","Checking scene and resource references");Prepare();
                Directory.CreateDirectory(Path.GetDirectoryName(Output));WriteStatus("building","Building Windows x64 player");
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=Scenes,locationPathName=Output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.CompressWithLz4HC|BuildOptions.DetailedBuildReport});
                var messages=new StringBuilder();foreach(var step in report.steps)foreach(var message in step.messages)if(message.type==LogType.Error || message.type==LogType.Exception || message.type==LogType.Warning)messages.AppendLine(message.type+": "+message.content);
                File.WriteAllText(Reports+"/messages.txt",messages.ToString());
                WriteStatus(report.summary.result==BuildResult.Succeeded?"succeeded":"failed",report.summary.result.ToString(),report);
                if(report.summary.result!=BuildResult.Succeeded)Debug.LogError("Windows build failed. See Artifacts/Build.");else Debug.Log("Windows build succeeded: "+Path.GetFullPath(Output));
            }
            catch(Exception ex){WriteStatus("failed",ex.ToString());Debug.LogException(ex);}
        }
    }
}
