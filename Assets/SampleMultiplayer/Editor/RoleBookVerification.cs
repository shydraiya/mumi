using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class RoleBookVerification
    {
        [MenuItem("Mumi/Joseon UI/Verify Role Book (Play Mode)")]
        public static void Run()
        {
            var session=RoundSession.Instance;if(!Application.isPlaying || session==null)throw new InvalidOperationException("Play MainMenu first.");
            var ui=session.GetComponent<JoseonRoundUI>();var report=new StringBuilder();
            var originalMode=ui.Canvas.renderMode;var originalCamera=ui.Canvas.worldCamera;
            var cameraObject=new GameObject("Role book verification camera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;
            ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=1;
            RenderTexture target=null;
            try
            {
                foreach(var size in new[]{new Vector2(1920,1080),new Vector2(1280,720),new Vector2(1024,768),new Vector2(2560,1080),new Vector2(800,600)})
                foreach(float scale in new[]{1f,1.2f})
                for(int role=0;role<4;role++)
                {
                    var state=new RoundSnapshot{slot=0,phase=RoundPhase.RoleReading,brief=session.settings.roles[role].brief,deadline=300};
                    if(target!=null){camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(target);}
                    target=new RenderTexture((int)size.x,(int)size.y,24);target.Create();camera.targetTexture=target;
                    for(int i=0;i<4;i++)state.players[i]=new RoundPlayerView{name="참가자 "+i,role=(i+role)%4,connected=true,loaded=true};
                    ui.Preview("RoleReading",state,size,scale);Canvas.ForceUpdateCanvases();
                    var buttons=ui.Canvas.GetComponentsInChildren<Button>();
                    var previous=buttons.Single(b=>b.name=="Previous Role Pages");var next=buttons.Single(b=>b.name=="Next Role Pages");
                    while(previous.interactable)previous.onClick.Invoke();
                    Check(!previous.interactable,"First spread clamps previous");
                    var actual=new StringBuilder();int steps=0;
                    while(true)
                    {
                        Canvas.ForceUpdateCanvases();
                        foreach(var name in new[]{"Role Brief Body","Role Brief Body Right"})
                        {
                            var body=ui.Canvas.GetComponentsInChildren<Text>().Single(t=>t.name==name);
                            actual.Append(RoleManuscriptPagination.PlainText(body.text));
                            Check(body.preferredHeight<=body.rectTransform.rect.height+1,"Page text fits: "+size+" role="+role+" page="+ui.RoleReadingSpreadIndex);
                        }
                        Check(ui.Canvas.GetComponentsInChildren<Text>().Where(t=>t.isActiveAndEnabled && t.name=="Label").All(t=>t.preferredHeight<=t.rectTransform.rect.height+1),"All button captions fit");
                        if(!next.interactable)break;next.onClick.Invoke();if(++steps>100)throw new Exception("Page navigation did not terminate.");
                    }
                    Check(actual.ToString()==RoleManuscriptPagination.PlainText(JoseonRoundUI.ReadingText(state.brief)),"No missing, duplicate or reordered text");
                    int last=ui.RoleReadingSpreadIndex;next.onClick.Invoke();Check(ui.RoleReadingSpreadIndex==last,"Last spread clamps next");
                    if(previous.interactable){previous.onClick.Invoke();Check(ui.RoleReadingSpreadIndex==last-1,"Previous button moves back");}
                    Check(ui.RoleReadingPageCount<40,"Pagination uses the requested canvas size");
                    report.AppendLine("PASS "+size+" scale="+scale+" role="+role+" pages="+ui.RoleReadingPageCount+": full text, fit, next/previous and bounds");
                }
                foreach(string source in new[]{"", "<b>짧은 글</b>","<b>"+new string('가',500)+"</b>","<color=#332211><b>중첩 강조 😀 테스트</b></color>"})
                {
                    var leaves=RoleManuscriptPagination.Paginate(source,s=>RoleManuscriptPagination.PlainText(s).Length<40);
                    Check(string.Concat(leaves.Select(p=>RoleManuscriptPagination.PlainText(p.text)))==RoleManuscriptPagination.PlainText(source),"Empty, rich and surrogate text preserved");
                    Check(leaves.All(p=>!p.text.Any(char.IsSurrogate) || !p.text.EndsWith("\ud83d")),"No split surrogate");
                }
                report.AppendLine("PASS empty/short/long bold/nested rich text and supplementary character inputs");
            }
            catch(Exception error){report.AppendLine("FAIL "+error.Message);throw;}
            finally {Directory.CreateDirectory("Artifacts/RoleBook");File.WriteAllText("Artifacts/RoleBook/verification.txt",report.ToString());camera.targetTexture=null;if(target!=null)UnityEngine.Object.DestroyImmediate(target);ui.Canvas.renderMode=originalMode;ui.Canvas.worldCamera=originalCamera;ui.EndPreview();UnityEngine.Object.DestroyImmediate(cameraObject);}
            Debug.Log("Role book: 40 role/resolution/scale combinations passed.");
        }
        private static void Check(bool value,string message){if(!value)throw new Exception(message);}
    }
}
