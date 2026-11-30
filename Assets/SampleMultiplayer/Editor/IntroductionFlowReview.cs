using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class IntroductionFlowReview
    {
        [MenuItem("Mumi/Round Flow/Review Introductions (Edit Mode)")]
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode first");
            RoundFlowVerification.Rules();
            var root=new GameObject("Temporary Introduction Review"){hideFlags=HideFlags.HideAndDontSave};
            var cameraObject=new GameObject("Introduction Review Camera",typeof(Camera)){hideFlags=HideFlags.HideAndDontSave};
            RenderTexture target=null;Texture2D pixels=null;var previous=RenderTexture.active;
            var report=new List<string>();
            try
            {
                var session=root.AddComponent<RoundSession>();session.settings=AssetDatabase.LoadAssetAtPath<RoundSettings>("Assets/SampleMultiplayer/RoundFlow/RoundSettings.asset");
                var ui=root.AddComponent<JoseonRoundUI>();ui.Initialize(session);
                var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.nearClipPlane=.01f;camera.farClipPlane=100;
                ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=1;
                Directory.CreateDirectory("Artifacts/Introductions");
                foreach(var size in new[]{new Vector2(1280,720),new Vector2(800,600)})
                foreach(string page in new[]{"Waiting","Background","RulesBriefing"})
                {
                    bool background=page=="Background";var state=new RoundSnapshot{phase=page=="Waiting"?RoundPhase.Lobby:background?RoundPhase.Background:RoundPhase.RulesBriefing,slot=0,
                        readingTitle=background?session.settings.backgroundTitle:session.settings.rulesTitle,readingBody=background?session.settings.backgroundText:session.settings.rulesText};
                    if(page=="RulesBriefing")state.readingPages=session.settings.GetRulesPages();
                    for(int i=0;i<4;i++)state.players[i]=new RoundPlayerView{name=new[]{"나그네","도담","소율","가람"}[i],connected=true,loaded=true,ready=i<2,read=i==1 || i==3};
                    target=new RenderTexture((int)size.x,(int)size.y,24);target.Create();camera.targetTexture=target;
                    ui.Preview(page,state,size,size.x<1000?1.2f:1);Canvas.ForceUpdateCanvases();
                    if(page!="Waiting")
                    {
                        if(ui.Canvas.GetComponentsInChildren<Text>().Single(t=>t.name=="Shared Reading Body").text!=state.readingBody)throw new Exception("Shared manuscript mismatch");
                        if(!ui.Canvas.GetComponentsInChildren<Image>().Any(i=>i.name=="Full Screen Loading Blackout" && i.color==Color.black))throw new Exception("Opaque background missing");
                    }
                    var clipped=ui.Canvas.GetComponentsInChildren<Text>().Where(t=>t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text) && t.preferredHeight>t.rectTransform.rect.height+3).Select(t=>t.name).ToArray();
                    if(clipped.Length>0)throw new Exception(page+" "+size+" clipped: "+string.Join(", ",clipped));
                    camera.Render();RenderTexture.active=target;pixels=new Texture2D((int)size.x,(int)size.y,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,size.x,size.y),0,0);pixels.Apply();
                    File.WriteAllBytes("Artifacts/Introductions/"+page.ToLower()+"-"+(int)size.x+"x"+(int)size.y+".png",pixels.EncodeToPNG());
                    report.Add("PASS "+page+" "+size+": layout, text, opaque shared-reading background");
                    if(page=="RulesBriefing")
                    {
                        var complete=ui.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="Complete Shared Reading");
                        var next=ui.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="Next Rules Page");
                        var previousPage=ui.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="Previous Rules Page");
                        var body=ui.Canvas.GetComponentsInChildren<Text>().Single(t=>t.name=="Shared Reading Body");
                        var pageLabel=ui.Canvas.GetComponentsInChildren<Text>().Single(t=>t.name=="Rules Page Counter");
                        if(previousPage.interactable || complete.interactable)throw new Exception("First page must not complete all rules");
                        for(int index=1;index<state.readingPages.Length;index++)
                        {
                            if(!next.interactable)throw new Exception("Next page disabled early");next.onClick.Invoke();Canvas.ForceUpdateCanvases();
                            if(body.text!=state.readingPages[index].text || pageLabel.text!=(index+1)+" / "+state.readingPages.Length)throw new Exception("Page content/counter mismatch");
                            if(complete.interactable!=(index==state.readingPages.Length-1))throw new Exception("Confirmation not gated to final page");
                            camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,size.x,size.y),0,0);pixels.Apply();
                            File.WriteAllBytes("Artifacts/Introductions/rulesbriefing-page"+(index+1)+"-"+(int)size.x+"x"+(int)size.y+".png",pixels.EncodeToPNG());
                        }
                        if(next.interactable || !previousPage.interactable)throw new Exception("Last page navigation mismatch");
                        previousPage.onClick.Invoke();if(complete.interactable)throw new Exception("Previous page still allows final confirmation");
                        next.onClick.Invoke();
                        var copied=JsonUtility.FromJson<RoundSnapshot>(JsonUtility.ToJson(state));
                        if(copied.readingPages.Length!=state.readingPages.Length || copied.readingPages[2].text!=state.readingPages[2].text)throw new Exception("Shared pages serialization mismatch");
                        report.Add("PASS rules pagination "+size+": actual next/previous buttons, page counter, final-page-only confirmation and shared snapshot serialization");
                    }
                    UnityEngine.Object.DestroyImmediate(pixels);pixels=null;camera.targetTexture=null;RenderTexture.active=previous;target.Release();UnityEngine.Object.DestroyImmediate(target);target=null;
                    if(page!="Waiting")
                    {
                        state.players[0].read=true;state.paused=true;ui.Preview(page,state,size,size.x<1000?1.2f:1);Canvas.ForceUpdateCanvases();
                        if(ui.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="Complete Shared Reading").interactable)throw new Exception("Confirmed or paused reader can submit");
                    }
                }
                report.Add("PASS pregame state transitions, readiness/read reset, evidence phase rules. No Play Mode or virtual editor instances launched.");
                File.WriteAllLines("Artifacts/Introductions/review.txt",report);Debug.Log(string.Join("\n",report));
            }
            finally
            {
                RenderTexture.active=previous;if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
