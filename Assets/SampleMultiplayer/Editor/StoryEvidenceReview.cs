using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class StoryEvidenceReview
    {
        [MenuItem("Mumi/Round Flow/Separate Provisional Village Evidence")]
        public static void ConfigureCurrentScene()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=RoundFlowSetup.VillagePath || scene.isDirty)
                throw new InvalidOperationException("Open a saved, clean Village scene first.");
            var group=scene.GetRootGameObjects().Single(g=>g.name=="Round Evidence · provisional placement");
            if(group.GetComponent<ProvisionalEvidenceGroup>()==null)
            {
                Undo.AddComponent<ProvisionalEvidenceGroup>(group);
                EditorSceneManager.SaveScene(scene);
            }
            WriteReport();
        }

        [MenuItem("Mumi/Round Flow/Review Story Evidence")]
        public static void WriteReport()
        {
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            if(!settings.ValidateEvidence(out string error))throw new InvalidOperationException(error);
            var csv=new StringBuilder("id,name,status,acquisition,configured_world_points,starting_roles,player_role_sources\n");
            var points=UnityEngine.Object.FindObjectsByType<InspectableObject>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            foreach(var entry in settings.evidence.OrderBy(e=>e.item.Id))
            {
                string owners=string.Join(";",Enumerable.Range(0,4).Where(r=>(settings.roles[r].startingEvidence??Array.Empty<DiscoveryItem>()).Contains(entry.item)).Select(r=>settings.roles[r].name));
                string playerSources=string.Join(";",settings.roles.Where(r=>r.playerPrefab!=null && r.playerPrefab.GetComponentsInChildren<InspectableObject>(true).Any(p=>p.Item==entry.item)).Select(r=>r.name));
                csv.AppendLine(string.Join(",",new[]{entry.item.Id,entry.item.DisplayName,entry.provisional?"provisional":"confirmed",entry.dialogueOnly?"dialogue":entry.transferable?"physical":"observation",points.Count(p=>p.Item==entry.item).ToString(),owners,playerSources}.Select(Quote)));
            }
            Directory.CreateDirectory("Artifacts/StoryAudit");
            File.WriteAllText("Artifacts/StoryAudit/evidence-readiness.csv",csv.ToString(),new UTF8Encoding(true));
            Debug.Log("Story evidence review: "+settings.evidence.Count(e=>!e.provisional)+" confirmed / "+settings.evidence.Count(e=>e.provisional)+" provisional. Confirmed facts are not proof of a complete or solvable scenario.");
        }
        private static string Quote(string value)=>"\""+(value??"").Replace("\"","\"\"")+"\"";
    }
}
