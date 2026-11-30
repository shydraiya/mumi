using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class JoseonUIReview
    {
        [MenuItem("Mumi/Joseon UI/Render Resolution Review (Play Mode)")]
        public static void RenderAll()=>RenderPages(new[]{"Main","Lobby","Reveal"});
        [MenuItem("Mumi/Joseon UI/Render Loading Review (Play Mode)")]
        public static void RenderLoading()=>RenderPages(new[]{"Loading"});
        [MenuItem("Mumi/Joseon UI/Render Role Reading Review (Play Mode)")]
        public static void RenderRoleReading()=>RenderPages(new[]{"RoleReading"});
        public static void RenderRoleReadingLarge()=>RenderPages(new[]{"RoleReading"},1.2f);
        public static void RenderDiscussion()=>RenderPages(new[]{"Discussion"});
        public static void RenderDiscussionLarge()=>RenderPages(new[]{"Discussion"},1.2f);
        [MenuItem("Mumi/Joseon UI/Render Unified Notebook Review (Play Mode)")]
        public static void RenderNotebook()=>RenderPages(new[]{"Notebook","Settings"});
        public static void RenderNotebookLarge()=>RenderPages(new[]{"Notebook","Settings"},1.2f);
        [MenuItem("Mumi/Joseon UI/Render NPC Dialogue Review (Play Mode)")]
        public static void RenderDialogue()=>RenderPages(new[]{"Dialogue"});
        public static void RenderDialogueLarge()=>RenderPages(new[]{"Dialogue"},1.2f);
        private static void RenderPages(string[] pages,float menuScale=1f)
        {
            if(!Application.isPlaying || RoundSession.Instance==null)throw new InvalidOperationException("Play MainMenu first");
            var session=RoundSession.Instance;var ui=session.GetComponent<JoseonRoundUI>();
            var originalMode=ui.Canvas.renderMode;var originalCamera=ui.Canvas.worldCamera;
            var cameraObject=new GameObject("UI Review Camera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.nearClipPlane=.01f;camera.farClipPlane=100;camera.enabled=false;
            ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=1;
            const string output="Artifacts/JoseonUI";Directory.CreateDirectory(output);
            var report=new List<string>();
            try
            {
                foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1920,1200),new Vector2Int(1024,768),new Vector2Int(2560,1080),new Vector2Int(800,600),new Vector2Int(960,540),new Vector2Int(3840,2160)})
                foreach(string page in pages)
                {
                    var state=new RoundSnapshot{slot=0,phase=page=="Reveal"?RoundPhase.Reveal:page=="Lobby"?RoundPhase.CharacterSelection:RoundPhase.Lobby,accused=2,culprit=2,penalty=0,
                        revelation=session.settings.revelation,tallies=new[]{1,0,3,1}};
                    for(int i=0;i<4;i++)state.players[i]=new RoundPlayerView{name=new[]{"나그네","도담","소율","가람"}[i],role=i==3?-1:i,connected=true,loaded=true,ready=i<2};
                    if(page=="Loading"){state.players[0].loaded=false;state.players[1].loaded=false;}
                    if(page=="Dialogue")
                    {
                        state.phase=RoundPhase.Investigation1;
                        state.dialogue=new DialogueView{npcId="preview",name="대화 화면 검수",questions=new[]{
                            new DialogueQuestionView{id="preview-short",question="기억하는 일이 있습니까?"},
                            new DialogueQuestionView{id="preview-long",question="그날의 상황에 관하여 지금 이야기할 수 있는 내용을 자세히 들려주시겠습니까?"}}};
                        var testimony=AssetDatabase.LoadAssetAtPath<DiscoveryItem>(VillageInvestigationSetup.Root+"/VL_CHIEF_VISIT.asset");
                        if(testimony!=null){state.dialogue.name="촌장";state.dialogue.answerId=testimony.Id;state.dialogue.answerTitle=testimony.DisplayName;state.dialogue.answer=testimony.Description;}
                    }
                    if(page=="RoleReading")
                    {
                        state.phase=RoundPhase.RoleReading;state.brief=session.settings.roles[0].brief;state.deadline=300;
                        for(int i=0;i<4;i++){state.players[i].role=i;state.players[i].read=i==1 || i==3;}
                    }
                    if(page=="Discussion" || page=="Notebook")
                    {
                        state.phase=page=="Notebook"?RoundPhase.InvestigationDiscussion2:RoundPhase.Discussion1;state.deadline=300;
                        state.found=session.settings.evidence.Where(e=>session.settings.IsEvidenceAvailable(e,session.settings.includeProvisionalEvidence)).Take(8).Select((e,i)=>new RoundEvidenceView{id=e.item.Id,name=e.item.DisplayName,description=e.item.Description,discovered=true,owned=i<3}).ToArray();
                        state.published=state.found.Take(2).ToArray();state.highlighted=state.published[0];state.highlightedBy=1;state.highlightRevision=3;
                        for(int i=0;i<4;i++)state.players[i].role=i;
                    }
                    var target=new RenderTexture(size.x,size.y,24);var previous=RenderTexture.active;var image=new Texture2D(size.x,size.y,TextureFormat.RGB24,false);
                    try
                    {
                        camera.targetTexture=target;target.Create();
                        Canvas.ForceUpdateCanvases();ui.Preview(page,state,new Vector2(size.x,size.y),menuScale);Canvas.ForceUpdateCanvases();
                        if(page=="Discussion" || page=="Notebook")
                        {
                            ui.Canvas.GetComponentsInChildren<Button>().First(b=>b.name=="Select Evidence "+state.found[0].id).onClick.Invoke();
                            ui.Preview(page,state,new Vector2(size.x,size.y),menuScale);Canvas.ForceUpdateCanvases();
                        }
                        camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();
                        string scaleTag=menuScale==1f?"":"-"+Mathf.RoundToInt(menuScale*100)+"pct";
                        File.WriteAllBytes(output+"/"+page.ToLower()+"-"+size.x+"x"+size.y+scaleTag+".png",image.EncodeToPNG());
                        var clipped=ui.Canvas.GetComponentsInChildren<Text>().Where(t=>t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text) && t.preferredHeight>t.rectTransform.rect.height+3).Select(t=>t.name+" "+t.preferredHeight+">"+t.rectTransform.rect.height).ToArray();
                        report.Add(page+" "+size+" logical="+ui.SafeRoot.rect.size+" text clipping="+(clipped.Length==0?"none":string.Join("; ",clipped)));
                    }
                    finally{camera.targetTexture=null;RenderTexture.active=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(image);}
                }
                string reportPath=pages.Length==1?(pages[0]=="RoleReading"?"/role-reading-review.txt":pages[0]=="Discussion"?"/discussion-review.txt":"/loading-review.txt"):"/resolution-review.txt";
                if(pages.Contains("Notebook"))reportPath="/notebook-review.txt";
                if(pages.Contains("Dialogue"))reportPath="/dialogue-review.txt";
                if(menuScale!=1f)reportPath=reportPath.Replace(".txt","-"+Mathf.RoundToInt(menuScale*100)+"pct.txt");
                File.WriteAllLines(output+reportPath,report);Debug.Log(string.Join("\n",report));
            }
            finally
            {
                ui.Canvas.renderMode=originalMode;ui.Canvas.worldCamera=originalCamera;ui.EndPreview();UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
