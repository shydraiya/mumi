using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    // Deterministic, offline feature demonstration. Never starts a NetworkManager or Play Mode.
    public static class PresentationDemoRecorder
    {
        public const string Output="Artifacts/PresentationVideos";
        public const int Fps=24;
        public static bool Running{get;private set;}
        public static string Status{get;private set;}="Idle";
        private static Scene preview;
        private static GameObject root,camRoot;
        private static Camera camera;
        private static RenderTexture target;
        private static Texture2D pixels;
        private static RoundSettings settings;
        private static RoundSession session;
        private static JoseonRoundUI ui;
        private static DiscoveryUI journal;
        private static RoundRules rules;
        private static EvidenceLedger ledger;
        private static InspectableObject clue;
        private static InteractiveDoor door;
        private static Vector3 doorCenter,clueCenter;
        private static Text heading,prompt,status,watermark,cursor;
        private static Canvas hud;
        private static int clip,frame,stage;
        private static string highlighted;
        private static Font font;
        private static readonly string[] names={"01_walk_inspect","02_publish_evidence","03_collect_transfer"};
        private static readonly int[] seconds={10,8,10};
        public static void Start()
        {
            if(Running || Application.isPlaying)throw new InvalidOperationException("Use Edit Mode with no active recording");
            Directory.CreateDirectory(Output);
            rules=new RoundRules();ledger=new EvidenceLedger();clip=frame=stage=0;highlighted=null;
            try
            {
                preview=EditorSceneManager.OpenPreviewScene("Assets/Naganeupseong/Scene/Village.unity");
                var roots=preview.GetRootGameObjects();
                settings=AssetDatabase.LoadAssetAtPath<RoundSettings>("Assets/SampleMultiplayer/RoundFlow/RoundSettings.asset");
                var origin=settings.spawnOrigin;
                door=roots.SelectMany(g=>g.GetComponentsInChildren<InteractiveDoor>(true)).Where(d=>d.motion==InteractiveDoor.Motion.Sliding && d.GetComponentInChildren<Renderer>()!=null).OrderBy(d=>Vector3.Distance(d.transform.position,origin)).First();
                doorCenter=door.GetComponentInChildren<Renderer>().bounds.center;
                clue=roots.SelectMany(g=>g.GetComponentsInChildren<InspectableObject>(true)).First(o=>o.Item!=null && settings.evidence.Any(e=>e.item==o.Item && e.transferable));
                clueCenter=clue.GetComponentInChildren<Collider>().bounds.center;
                // Editor labels are not gameplay clues and obscure the presentation camera.
                foreach(var label in roots.SelectMany(g=>g.GetComponentsInChildren<TextMesh>(true)))label.gameObject.SetActive(false);
                root=new GameObject("Offline Presentation Demonstration"){hideFlags=HideFlags.HideAndDontSave};SceneManager.MoveGameObjectToScene(root,preview);
                session=root.AddComponent<RoundSession>();session.settings=settings;
                ui=root.AddComponent<JoseonRoundUI>();ui.Initialize(session);ui.PreviewCommand=ApplyCommand;
                camRoot=new GameObject("Offline Demo Camera",typeof(Camera));SceneManager.MoveGameObjectToScene(camRoot,preview);camera=camRoot.GetComponent<Camera>();camera.scene=preview;camera.enabled=false;camera.fieldOfView=58;camera.nearClipPlane=.05f;camera.farClipPlane=700;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.63f,.70f,.72f);
                target=new RenderTexture(1280,720,24);target.Create();camera.targetTexture=target;
                pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
                ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=.8f;
                font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Arial"},26);
                journal=Object.Instantiate(AssetDatabase.LoadAssetAtPath<DiscoveryUI>("Assets/SampleMultiplayer/Prefabs/DiscoveryUI.prefab"),root.transform);
                foreach(var text in journal.GetComponentsInChildren<Text>(true))text.font=font;
                foreach(var canvas in journal.GetComponentsInChildren<Canvas>(true)){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=.7f;canvas.sortingOrder=650;}
                journal.window.SetActive(false);journal.rowTemplate.gameObject.SetActive(false);journal.SetPrompt(null);
                var hudRoot=new GameObject("Demonstration Captions",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));hudRoot.transform.SetParent(root.transform,false);hud=hudRoot.GetComponent<Canvas>();hud.renderMode=RenderMode.ScreenSpaceCamera;hud.worldCamera=camera;hud.planeDistance=.6f;hud.sortingOrder=1000;
                var scaler=hudRoot.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
                heading=HUDText("Demo Heading",hudRoot.transform,30,new Vector2(22,-18),new Vector2(950,54));
                watermark=HUDText("Demo Disclosure",hudRoot.transform,17,new Vector2(22,-675),new Vector2(1230,34));watermark.text="싱글플레이 기능 시연 · 네트워크 접속 없음 · 상대방 수락은 자동 연출";watermark.color=new Color(.94f,.87f,.69f);
                prompt=HUDText("Interaction Prompt",hudRoot.transform,27,new Vector2(22,-575),new Vector2(1230,50));
                status=HUDText("Demo Status",hudRoot.transform,25,new Vector2(22,-625),new Vector2(1230,44));
                cursor=HUDText("Demo Click Cursor",hudRoot.transform,32,Vector2.zero,new Vector2(40,44));cursor.text="◆";cursor.color=new Color(1,.75f,.3f);cursor.gameObject.SetActive(false);
                Running=true;BeginClip();EditorApplication.update+=Tick;
            }
            catch{Clean();throw;}
        }
        private static Text HUDText(string name,Transform parent,int size,Vector2 pos,Vector2 area)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Text),typeof(Outline));go.transform.SetParent(parent,false);
            var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=pos;rect.sizeDelta=area;
            var text=go.GetComponent<Text>();text.font=font;text.fontSize=size;text.color=Color.white;text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;
            var outline=go.GetComponent<Outline>();outline.effectColor=new Color(0,0,0,.95f);outline.effectDistance=new Vector2(1.5f,-1.5f);return text;
        }
        private static void BeginClip()
        {
            frame=stage=0;Directory.CreateDirectory(Output+"/.frames/"+names[clip]);journal.window.SetActive(false);journal.SetPrompt(null);prompt.text=status.text="";cursor.gameObject.SetActive(false);
            if(clip==0){rules.Begin(RoundPhase.Investigation1);ui.Preview("None",Snapshot(),new Vector2(1280,720));heading.text="1차 조사  ·  문을 열고 단서를 살펴보기";door.PreviewOpenAmount(0);if(door.pairedDoor!=null)door.pairedDoor.PreviewOpenAmount(0);}
            if(clip==1){rules.Begin(RoundPhase.Discussion1);heading.text="1차 토론  ·  발견한 증거를 전체 공개";ShowEvidence();}
            if(clip==2){rules.Begin(RoundPhase.InvestigationDiscussion2);heading.text="2차 조사  ·  증거 회수와 양도";ui.Preview("None",Snapshot(),new Vector2(1280,720));}
        }
        private static RoundSnapshot Snapshot()
        {
            var s=new RoundSnapshot{phase=rules.Phase,slot=0,epoch=clip,deadline=600,readingTitle="시연",highlightRevision=highlighted==null?0:1,highlightedBy=0};
            for(int i=0;i<4;i++)s.players[i]=new RoundPlayerView{name=i==0?"시연자":"배역 "+(i+1)+" (자동)",role=i,connected=true,loaded=true};
            s.found=ledger.Found[0].Select(id=>Entry(id,0)).ToArray();s.published=ledger.Public.Select(id=>Entry(id,0)).ToArray();s.collected=ledger.Owners.Keys.ToArray();s.highlighted=highlighted==null?null:Entry(highlighted,0);return s;
        }
        private static RoundEvidenceView Entry(string id,int slot)
        {var definition=settings.evidence.First(e=>e.item.Id==id);return new RoundEvidenceView{id=id,name=definition.item.DisplayName,description=definition.item.Description,discovered=ledger.Found[slot].Contains(id),owned=ledger.Owners.TryGetValue(id,out int owner)&&owner==slot,incoming=ledger.Offers.TryGetValue(id,out int recipient)&&recipient==slot};}
        private static void ApplyCommand(RoundCommand command)
        {
            if(command.kind=="highlight" && rules.Phase==RoundPhase.Discussion1){ledger.Publish(0,command.id);highlighted=command.id;status.text="전체 공개 완료  ·  공용 논의판에 증거와 제시자를 표시합니다.";}
            if(command.kind=="publish")ledger.Publish(0,command.id);
            if(command.kind=="offer" && rules.CanTransfer){if(!ledger.Offer(0,command.id,command.value))throw new Exception("Demo offer rejected");status.text="양도 제안 전달  ·  남편 배역의 자동 수락을 기다립니다.";}
        }
        private static void ShowEvidence()
        {
            ui.Preview("Discussion",Snapshot(),new Vector2(1280,720));Canvas.ForceUpdateCanvases();
            foreach(var name in new[]{"Leave Discussion","Discussion Role Brief","Advance Discussion","Discussion Status"})
                foreach(var item in ui.Canvas.GetComponentsInChildren<RectTransform>())if(item.name==name)item.gameObject.SetActive(false);
            if(clip==2)
            {
                ui.Canvas.GetComponentsInChildren<Text>().Single(t=>t.name=="Discussion Title").text="2차 조사 + 토론 · 양도 기능 시연";
                ui.Canvas.GetComponentsInChildren<Text>().Single(t=>t.name=="Discussion Hint").text="발표용 연출 화면입니다. 회수한 증거를 상대에게 제안하고 자동 수락으로 소유권 변경을 보여 줍니다.";
            }
        }
        private static void Click(string name)
        {
            var button=ui.Canvas.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==name);if(button==null)throw new Exception("Missing demo button "+name);
            PointAt((RectTransform)button.transform);button.onClick.Invoke();
        }
        private static void PointAt(RectTransform rect)
        {
            Vector3 center=rect.TransformPoint(rect.rect.center);Vector2 screen=RectTransformUtility.WorldToScreenPoint(camera,center);
            cursor.rectTransform.anchoredPosition=new Vector2(screen.x,screen.y-720);cursor.gameObject.SetActive(true);
        }
        private static void Look(Vector3 pos,Vector3 at){camera.transform.position=pos;camera.transform.LookAt(at);}
        private static void Capture(float t)
        {
            cursor.gameObject.SetActive(false);
            if(clip==0)
            {
                if(t<4.2f)
                {
                    var end=doorCenter+new Vector3(.05f,.5f,-2.7f);var start=end+new Vector3(-.7f,0,-1.5f);Look(Vector3.Lerp(start,end,Mathf.SmoothStep(0,1,t/2.5f)),doorCenter+Vector3.up*.25f);
                    prompt.text=t<2.5f?"문에 가까이 다가가기":"[ E ]  미닫이문 열기";
                    float amount=Mathf.Clamp01((t-2.8f)/.75f);door.PreviewOpenAmount(amount);if(door.pairedDoor!=null)door.pairedDoor.PreviewOpenAmount(amount);
                    status.text=amount>0?"문의 형태에 맞춰 슬라이딩 동작을 적용합니다.":"WASD 이동  ·  마우스로 주변을 살펴봅니다.";
                }
                else
                {
                    Look(clueCenter+new Vector3(-.45f,1.05f,-1.6f),clueCenter);prompt.text="[ E ]  "+clue.Item.DisplayName+" · 조사하기";
                    if(t>=5.7f && stage==0){if(!rules.DiscoverEvidence(ledger,0,clue.Item.Id,true))throw new Exception("Demo discovery rejected");stage=1;status.text="발견 기록에 추가  ·  1차 조사에서는 증거가 현장에 남습니다.";}
                    if(t>=6.7f && stage==1)
                    {
                        journal.heading.text="견문록";journal.subtitle.text="1차 조사 · 발견한 증거 1건";journal.window.SetActive(true);journal.SetSection(true);journal.AddRow(clue.Item.DisplayName,()=>journal.ShowItem(clue.Item));journal.ShowItem(clue.Item);prompt.text="";stage=2;
                    }
                }
            }
            else if(clip==1)
            {
                if(t>=1.2f && stage==0){Click("Select Evidence "+clue.Item.Id);ShowEvidence();stage=1;status.text="발견 기록에서 토론할 증거를 선택합니다.";}
                if(t>=2.5f && stage==1){Click("Highlight Evidence");ShowEvidence();stage=2;}
                if(t>=4.8f && stage==2){Click("Evidence Tab 2");ShowEvidence();stage=3;status.text="공개 정보에 보관  ·  토론 중 계속 확인할 수 있습니다.";}
                if(t>2.1f && t<3.2f){var b=ui.Canvas.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="Highlight Evidence");if(b!=null)PointAt((RectTransform)b.transform);}
            }
            else
            {
                if(t<3)
                {
                    Look(clueCenter+new Vector3(-.45f,1.05f,-1.6f),clueCenter);prompt.text="[ E ]  "+clue.Item.DisplayName+" · 조사·회수하기";
                    if(t>=1.3f && stage==0){if(!rules.DiscoverEvidence(ledger,0,clue.Item.Id,true))throw new Exception("Demo collection rejected");clue.GetComponent<RoundEvidencePickup>().ApplyCollected(ledger.Owners.Keys.ToArray());stage=1;status.text="증거 회수 완료  ·  소유 증거에 추가하고 현장에서 제거합니다.";}
                }
                else
                {
                    if(stage==1){ShowEvidence();Click("Select Evidence "+clue.Item.Id);ShowEvidence();prompt.text="";stage=2;}
                    var scroll=ui.Canvas.GetComponentsInChildren<ScrollRect>().First(s=>s.name=="Evidence Detail Scroll");scroll.verticalNormalizedPosition=0;
                    if(t>=5 && stage==2){Click("Offer Evidence 1");stage=3;}
                    if(t>=6.5f && stage==3){if(!ledger.Accept(1,clue.Item.Id))throw new Exception("Demo acceptance rejected");ShowEvidence();stage=4;status.text="자동 수락 완료  ·  남편에게 소유권 이전 / 나의 발견 기록과 공개 정보는 유지";}
                }
            }
            bool showingPanel=ui.Canvas.gameObject.activeSelf || journal.window.activeSelf;
            heading.gameObject.SetActive(!showingPanel);
            if(journal.window.activeSelf)prompt.text="";
            status.fontSize=22;
            status.rectTransform.anchoredPosition=new Vector2(22,journal.window.activeSelf?-645:-625);
            Canvas.ForceUpdateCanvases();var old=RenderTexture.active;
            try{camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();File.WriteAllBytes(Output+"/.frames/"+names[clip]+"/"+frame.ToString("D5")+".png",pixels.EncodeToPNG());}
            finally{RenderTexture.active=old;}
        }
        private static void Tick()
        {
            try
            {
                Capture(frame/(float)Fps);frame++;Status=names[clip]+" "+frame+"/"+(seconds[clip]*Fps);
                if(frame>=seconds[clip]*Fps)
                {
                    clip++;if(clip>=names.Length){File.WriteAllText(Output+"/capture-report.txt","PASS: deterministic offline feature demo. 1280x720 at 24 fps. Real Village/InteractiveDoor/DiscoveryUI/JoseonRoundUI and RoundRules/EvidenceLedger. No Play Mode, no network clients. Transfer acceptance is automatic, and its demo UI reuses the discussion preview. Each clip carries a disclosure.");Status="Capture complete";Clean();return;}
                    BeginClip();
                }
            }
            catch(Exception ex){Status="FAILED: "+ex;Debug.LogError(Status);File.WriteAllText(Output+"/capture-error.txt",Status);Clean();}
        }
        public static void Stop(){Status="Stopped";Clean();}
        private static void Clean()
        {
            Running=false;EditorApplication.update-=Tick;
            if(camera!=null)camera.targetTexture=null;
            if(pixels!=null)Object.DestroyImmediate(pixels);pixels=null;
            if(target!=null){target.Release();Object.DestroyImmediate(target);}target=null;
            if(root!=null)Object.DestroyImmediate(root);root=null;
            if(camRoot!=null)Object.DestroyImmediate(camRoot);camRoot=null;
            if(preview.IsValid())EditorSceneManager.ClosePreviewScene(preview);
            if(font!=null)Object.DestroyImmediate(font);font=null;
        }
    }
}
