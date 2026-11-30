using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI : MonoBehaviour
    {
        private enum Page { None, Main, Lobby, Reveal, Loading, RoleReading, Discussion, Waiting, Background, RulesBriefing, Notebook, Settings, Dialogue, Prologue, Epilogue, Vote }
        private RoundSession session;
        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform safe,screen,paperPane,heroPane;
        private Font titleFont,bodyFont;
        private JoseonUITheme theme;
        private Page page;
        private bool settingsOpen;
        private Vector2 lastSize;
        private Rect lastSafe;
        private float lastScale=-1;
        private Vector2 lastPixels;
        private Text stateText,counterText,noticeText,mainTitle;
        private Image blackout,loadFill;
        private Text loadPercent,loadStage;
        private InputField nameInput,ipInput,portInput;
        private Button hostButton,joinButton,readyButton,startButton,loadingLeaveButton;
        private RoleCard[] cards;
        private Text[] seats;
        private bool initialized;
        private RoundSnapshot State=>previewState??session.View;
        private RoundSnapshot previewState;
        private string previewPage;
        private Vector2 previewSize;
        public bool HandlesCurrentScreen=>initialized && DesiredPage()!=Page.None;
        public Canvas Canvas=>canvas;
        public RectTransform SafeRoot=>safe;

        public void Initialize(RoundSession owner)
        {
            session=owner;theme=owner.settings.uiTheme;
            if(theme==null)theme=ScriptableObject.CreateInstance<JoseonUITheme>();
            titleFont=Font.CreateDynamicFontFromOSFont(new[]{"Batang","BatangChe","Malgun Gothic"},32);
            bodyFont=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Arial"},24);
            var root=new GameObject("Joseon Interface",typeof(RectTransform),typeof(Canvas),typeof(JoseonCanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false);canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=600;
            scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.5f;
            blackout=Panel("Full Screen Loading Blackout",root.transform,Color.black);Stretch(blackout.rectTransform);blackout.gameObject.SetActive(false);
            safe=Rect("Safe Area",root.transform);Stretch(safe);
            EnsureEvents();initialized=true;Refresh(true);
        }
        private void EnsureEvents()
        {
            if(FindFirstObjectByType<EventSystem>()!=null)return;
            var events=new GameObject("Persistent UI Input",typeof(EventSystem));events.transform.SetParent(transform,false);
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }
        private Page DesiredPage()
        {
            if(!string.IsNullOrEmpty(previewPage))return (Page)Enum.Parse(typeof(Page),previewPage);
            if(session.IsSceneLoading)return Page.Loading;
            if(session.Manager==null || !session.Manager.IsConnectedClient || session.View==null)return Page.Main;
            if(session.View.loading)return Page.Loading;
            if(session.View.phase==RoundPhase.Lobby)return Page.Waiting;
            if(session.View.phase==RoundPhase.Background)return Page.Background;
            if(session.View.phase==RoundPhase.RulesBriefing)return Page.RulesBriefing;
            if(session.View.phase==RoundPhase.Prologue)return Page.Prologue;
            if(session.View.phase==RoundPhase.Epilogue)return Page.Epilogue;
            if(session.View.phase==RoundPhase.SuspicionVote || session.View.phase==RoundPhase.FinalVote)return Page.Vote;
            if(session.View.phase==RoundPhase.RoleReading || session.RoleBriefOpen)return Page.RoleReading;
            if(session.View.dialogue!=null)return Page.Dialogue;
            if(session.SettingsPanelOpen && session.PanelOpen)return Page.Settings;
            if(session.View.phase==RoundPhase.Discussion1)return Page.Discussion;
            if(session.PanelOpen && (session.View.phase==RoundPhase.Investigation1 || session.View.phase==RoundPhase.InvestigationDiscussion2))return Page.Notebook;
            return session.View.phase==RoundPhase.CharacterSelection?Page.Lobby:session.View.phase==RoundPhase.Reveal?Page.Reveal:Page.None;
        }
        private void Update(){if(initialized)Refresh(false);}
        private void Refresh(bool force)
        {
            UpdatePhaseConfirmation();
            var wanted=DesiredPage();canvas.gameObject.SetActive(wanted!=Page.None);
            if(wanted!=Page.Vote && page==Page.Vote){pendingVote=RoundRules.Uncast;voteEpoch=-1;}
            blackout.gameObject.SetActive(wanted==Page.Loading || wanted==Page.RoleReading || wanted==Page.Discussion || wanted==Page.Background || wanted==Page.RulesBriefing);
            if(wanted==Page.None){page=wanted;return;}
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            float uiScale=PlayerPrefs.GetFloat("Mumi.UIScale",1f);
            if(previewSize==Vector2.zero)
            {
                scaler.enabled=true;scaler.referenceResolution=new Vector2(1600,900)/uiScale;
                var area=Screen.safeArea;
                safe.anchorMin=new Vector2(area.xMin/Screen.width,area.yMin/Screen.height);
                safe.anchorMax=new Vector2(area.xMax/Screen.width,area.yMax/Screen.height);safe.offsetMin=safe.offsetMax=Vector2.zero;
            }
            var pixels=new Vector2(Screen.width,Screen.height);
            if(force || pixels!=lastPixels || Mathf.Abs(uiScale-lastScale)>.001f)Canvas.ForceUpdateCanvases();
            lastPixels=pixels;var size=safe.rect.size;
            string dialogueKey=wanted==Page.Dialogue?JsonUtility.ToJson(State.dialogue):null;
            if(wanted==Page.Prologue)dialogueKey="prologue:"+State.prologueStep;
            if(wanted==Page.Epilogue)dialogueKey="epilogue:"+State.epilogueStep;
            bool changed=force || wanted!=page || dialogueKey!=lastDialogueKey || Vector2.Distance(size,lastSize)>.5f || Screen.safeArea!=lastSafe || Mathf.Abs(uiScale-lastScale)>.001f;
            lastDialogueKey=dialogueKey;
            if(changed)
            {
                if(page!=wanted)confirmingLeave=false;
                page=wanted;lastSize=size;lastSafe=Screen.safeArea;lastScale=uiScale;
                if(screen!=null){screen.gameObject.SetActive(false);if(Application.isPlaying)Destroy(screen.gameObject);else DestroyImmediate(screen.gameObject);}
                screen=Rect("Screen "+page,safe);Stretch(screen);
                BuildBackdrop();
                switch(page){case Page.Vote:BuildVote(size);break;case Page.Epilogue:case Page.Prologue:BuildPrologue(size);break;case Page.Dialogue:BuildDialogue(size);break;case Page.Notebook:BuildDiscussion(size);break;case Page.Settings:BuildGameSettings(size);break;case Page.Main:BuildMain(size);break;case Page.Lobby:BuildLobby(size);break;case Page.Reveal:BuildReveal(size);break;case Page.Loading:BuildLoading(size);break;case Page.RoleReading:BuildRoleReading(size);break;case Page.Discussion:BuildDiscussion(size);break;case Page.Waiting:BuildWaiting(size);break;case Page.Background:case Page.RulesBriefing:BuildSharedReading(size);break;}
                Canvas.ForceUpdateCanvases();
            }
            if(page==Page.Main)UpdateMain();
            if(page==Page.Lobby)UpdateLobby();
            if(page==Page.Loading)UpdateLoading();
            if(page==Page.RoleReading)UpdateRoleReading();
            if(page==Page.Discussion || page==Page.Notebook)UpdateDiscussion();
            if(page==Page.Waiting)UpdateWaiting();
            if(page==Page.Background || page==Page.RulesBriefing)UpdateSharedReading();
            if(page==Page.Prologue || page==Page.Epilogue)UpdatePrologue();
            if(page==Page.Vote)UpdateVote();
            if(phaseConfirmation!=null)phaseConfirmation.SetAsLastSibling();
        }
        public void PresentLoadingScreen(){if(initialized){Refresh(true);Canvas.ForceUpdateCanvases();}}
        private void BuildBackdrop()
        {
            if(page==Page.Prologue || page==Page.Epilogue)return;
            if(page==Page.Loading || page==Page.RoleReading || page==Page.Discussion || page==Page.Background || page==Page.RulesBriefing){var black=Panel("Opaque Black Background",screen,Color.black);Stretch(black.rectTransform);return;}
            // Background extends to screen edges; interactive content stays inside the safe area.
            var bg=Panel("Night Ink",screen,theme.ink);Stretch(bg.rectTransform);
            var landscape=new GameObject("Mountain and Moon",typeof(RectTransform),typeof(JoseonBackdrop));landscape.transform.SetParent(screen,false);
            Stretch((RectTransform)landscape.transform);landscape.GetComponent<JoseonBackdrop>().raycastTarget=false;
            var rule=Panel("Upper Gold Rule",screen,new Color(theme.gold.r,theme.gold.g,theme.gold.b,.5f));Top(rule.rectTransform,36,25,lastSize.x-72,1);
        }
        private RectTransform Frame(string name,Vector2 size,float maxWidth=1560,float maxHeight=980)
        {
            var root=Rect(name,screen);float w=Mathf.Min(maxWidth,size.x-80),h=Mathf.Min(maxHeight,size.y-72);
            root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);root.sizeDelta=new Vector2(w,h);return root;
        }
        private void Seal(Transform parent,string text,float x,float y,float size)
        {
            var bg=Panel("Vermilion Seal",parent,theme.vermilion);Top(bg.rectTransform,x,y,size,size);
            var rim=bg.gameObject.AddComponent<Outline>();rim.effectColor=new Color(theme.gold.r,theme.gold.g,theme.gold.b,.6f);rim.effectDistance=new Vector2(1,-1);
            var label=Label("Seal Text",bg.transform,text,Mathf.RoundToInt(size*.43f),theme.paperLight,true,TextAnchor.MiddleCenter);Stretch(label.rectTransform,3);
        }
        private Image Paper(string name,Transform parent)
        {
            var p=Panel(name,parent,theme.paper);var shadow=p.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.3f);shadow.effectDistance=new Vector2(0,-8);
            var grain=new GameObject("Paper Fibres",typeof(RectTransform),typeof(JoseonBackdrop));grain.transform.SetParent(p.transform,false);Stretch((RectTransform)grain.transform,2);
            var graphic=grain.GetComponent<JoseonBackdrop>();graphic.paper=true;graphic.raycastTarget=false;
            var edge=Panel("Paper Top Rule",p.transform,theme.gold);edge.rectTransform.anchorMin=new Vector2(0,1);edge.rectTransform.anchorMax=new Vector2(1,1);edge.rectTransform.pivot=new Vector2(.5f,1);edge.rectTransform.sizeDelta=new Vector2(-24,2);edge.rectTransform.anchoredPosition=new Vector2(0,-12);
            return p;
        }
        private Text Label(string name,Transform parent,string text,int size,Color color,bool serif=false,TextAnchor alignment=TextAnchor.UpperLeft)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var t=go.GetComponent<Text>();t.font=serif?titleFont:bodyFont;t.fontSize=size;t.color=color;t.text=text;t.alignment=alignment;t.raycastTarget=false;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;t.lineSpacing=1.2f;return t;
        }
        private Image Panel(string name,Transform parent,Color color)
        {var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var p=go.GetComponent<Image>();p.color=color;return p;}
        private Button MakeButton(string name,Transform parent,string title,Action action,bool primary=false,bool dark=false)
        {
            Color normal=primary?theme.vermilion:dark?theme.ink:theme.paperLight;
            var image=Panel(name,parent,normal);var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
            var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1.12f,1.10f,1.05f);colors.pressedColor=new Color(.78f,.76f,.7f);colors.selectedColor=new Color(1.1f,1.08f,1.02f);colors.disabledColor=new Color(.6f,.6f,.58f,.65f);colors.fadeDuration=.12f;b.colors=colors;
            b.onClick.AddListener(()=>action());
            var label=Label("Label",b.transform,title,21,primary||dark?theme.paperLight:theme.ink,false,TextAnchor.MiddleCenter);Stretch(label.rectTransform,8);
            var outline=b.gameObject.AddComponent<Outline>();outline.effectColor=new Color(theme.gold.r,theme.gold.g,theme.gold.b,.35f);outline.effectDistance=new Vector2(1,-1);
            return b;
        }
        private static void SetButtonText(Button button,string text)=>button.GetComponentInChildren<Text>().text=text;
        private static RectTransform Rect(string name,Transform parent)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return (RectTransform)go.transform;}
        private static void Stretch(RectTransform rect,float inset=0)
        {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=Vector2.one*inset;rect.offsetMax=Vector2.one*-inset;}
        private static void Top(RectTransform rect,float x,float y,float w,float h)
        {rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);}
        private ScrollRect Scroll(string name,Transform parent,out RectTransform content)
        {
            var root=Rect(name,parent);var scroll=root.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=35;
            var viewport=Rect("Viewport",root);Stretch(viewport);viewport.gameObject.AddComponent<RectMask2D>();
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            content=Rect("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(0,1);content.sizeDelta=Vector2.zero;
            scroll.viewport=viewport;scroll.content=content;
            var rail=Panel("Scrollbar Track",root,new Color(theme.ink.r,theme.ink.g,theme.ink.b,.09f));
            rail.rectTransform.anchorMin=new Vector2(1,0);rail.rectTransform.anchorMax=Vector2.one;rail.rectTransform.pivot=new Vector2(1,.5f);rail.rectTransform.sizeDelta=new Vector2(4,0);
            var handle=Panel("Scrollbar Handle",rail.transform,theme.gold);Stretch(handle.rectTransform);
            var bar=rail.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.targetGraphic=handle;bar.handleRect=handle.rectTransform;
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;scroll.verticalScrollbarSpacing=8;
            return scroll;
        }
        private string Role(int role)=>role>=0 && role<session.settings.roles.Length?session.settings.roles[role].name:"미선택";
        private string RoleTitle(int role)=>Role(role).Split('·')[0].Trim();
        private string RoleAlias(int role)=>Role(role).Contains("·")?Role(role).Split('·')[1].Trim():"";
        private void Command(string kind,int value=0)
        {
            if(NeedsPhaseConfirmation(kind,value)){ShowPhaseConfirmation(kind,value);return;}
            DispatchCommand(kind,value);
        }
        private void DispatchCommand(string kind,int value=0)
        {
#if UNITY_EDITOR
            if(previewState!=null){PreviewCommand?.Invoke(new RoundCommand{kind=kind,value=value});return;}
#endif
            session.Send(new RoundCommand{kind=kind,value=value});
        }
        private void OnDestroy(){if(canvas!=null){if(Application.isPlaying)Destroy(canvas.gameObject);else DestroyImmediate(canvas.gameObject);}}

#if UNITY_EDITOR
        public Action<RoundCommand> PreviewCommand;
        public void Preview(string pageName,RoundSnapshot snapshot,Vector2 pixelSize,float menuScale=1f)
        {
            previewPage=pageName;previewState=snapshot;previewSize=pixelSize;
            scaler.enabled=false;
            canvas.scaleFactor=JoseonCanvasScaler.CalculateScale(pixelSize,new Vector2(1600,900)/menuScale);
            safe.anchorMin=Vector2.zero;safe.anchorMax=Vector2.one;safe.offsetMin=safe.offsetMax=Vector2.zero;
            Refresh(true);
        }
        public void EndPreview(){previewState=null;previewPage=null;previewSize=Vector2.zero;Refresh(true);}
#endif
    }
}
