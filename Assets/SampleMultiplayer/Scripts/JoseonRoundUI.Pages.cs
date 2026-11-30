using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private sealed class RoleCard
        {
            public Image border;
            public Text status,owner;
            public Button choose;
        }
        private bool confirmingLeave;
        private void BuildGameSettings(Vector2 size)
        {
            var frame=Frame("In Game Settings",size,1000,860);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"休",0,0,52);
            var title=Label("Settings Title",frame,"환경 설정",32,theme.paperLight,true);Top(title.rectTransform,74,0,w-90,56);
            var hint=Label("Settings Hint",frame,State.paused?"참가자의 재접속을 기다리는 중입니다.":"메뉴를 열어도 다른 참가자의 게임과 진행 시간은 계속됩니다.",18,theme.paper);Top(hint.rectTransform,0,65,w,58);
            var paper=Paper("Settings Paper",frame);Top(paper.rectTransform,0,130,w,h-220);
            var scroll=Scroll("Settings Scroll",paper.transform,out var content);Top((RectTransform)scroll.transform,30,28,w-60,h-276);
            float cw=w-84;
            SliderControl(content,"음량",cw,0,0,1,PlayerPrefs.GetFloat("Mumi.Volume",1f),value=>{PlayerPrefs.SetFloat("Mumi.Volume",value);AudioListener.volume=value;},value=>Mathf.RoundToInt(value*100)+" %");
            SliderControl(content,"마우스 감도",cw,100,.03f,.4f,session.LookSensitivity,value=>PlayerPrefs.SetFloat("Mumi.MouseSensitivity",value),value=>value.ToString("F2"));
            SliderControl(content,"메뉴 크기",cw,200,.85f,1.2f,PlayerPrefs.GetFloat("Mumi.UIScale",1f),value=>PlayerPrefs.SetFloat("Mumi.UIScale",value),value=>Mathf.RoundToInt(value*100)+" %",true);
            var notebook=MakeButton("Settings Notebook",content,"견문록으로",()=>{confirmingLeave=false;PlayerPrefs.Save();if(previewState==null)session.OpenNotebook();});Top((RectTransform)notebook.transform,0,306,cw,48);
            var leave=MakeButton("Settings Leave",content,confirmingLeave?"방 나가기 확정":"방 나가기",()=>{if(!confirmingLeave){confirmingLeave=true;Refresh(true);}else if(previewState==null){confirmingLeave=false;PlayerPrefs.Save();session.Leave();}},confirmingLeave);Top((RectTransform)leave.transform,0,372,cw,48);
            var warning=Label("Leave Consequence",content,confirmingLeave?(session.Manager!=null && session.Manager.IsServer?"방장이 나가면 모든 참가자의 연결이 종료됩니다. 돌아가려면 아래 버튼이나 Esc를 누르세요.":"방을 나가면 다른 참가자는 재접속을 기다립니다. 돌아가려면 아래 버튼이나 Esc를 누르세요."):"Tab 수첩 · B 개인 배역서 · Esc 닫기",18,theme.muted);Top(warning.rectTransform,0,440,cw,90);
            content.sizeDelta=new Vector2(0,542);
            var back=MakeButton("Close Settings",frame,"돌아가기 · Esc",()=>{confirmingLeave=false;PlayerPrefs.Save();if(previewState==null)session.TogglePanel();},false,true);Top((RectTransform)back.transform,0,h-64,w,48);
        }
        private void BuildMain(Vector2 size)
        {
            var frame=Frame("Main Menu",size,1440,820);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            bool stacked=w<1100;
            float heroWidth=stacked?w:w*.50f;
            heroPane=Rect("Title and Verse",frame);Top(heroPane,0,0,heroWidth,stacked?160:h);
            Seal(heroPane,"夜",0,stacked?8:42,54);
            var tag=Label("Edition",heroPane,"조선 머더미스터리  /  네 사람의 비밀",18,theme.gold);Top(tag.rectTransform,76,stacked?24:60,heroWidth-90,36);
            mainTitle=Label("Game Title",heroPane,stacked?session.settings.title:session.settings.title.Replace(" ","\n"),stacked?58:104,theme.paperLight,true);
            mainTitle.lineSpacing=1.05f;Top(mainTitle.rectTransform,0,stacked?65:145,heroWidth,stacked?86:265);
            if(!stacked)
            {
                var line=Panel("Title Divider",heroPane,theme.gold);Top(line.rectTransform,4,440,64,2);
                var verse=Label("Opening Verse",heroPane,"마을에 내려앉은 밤,\n네 사람의 이야기가 엇갈린다.",24,theme.paper);Top(verse.rectTransform,0,470,heroWidth-40,100);
                var footer=Label("Main Footnote",heroPane,"4인 전용  ·  외부 음성 채팅",18,new Color(.69f,.73f,.66f));Top(footer.rectTransform,0,h-95,heroWidth-36,80);
            }
            float panelWidth=stacked?Mathf.Min(640,w):Mathf.Min(540,w*.43f);
            float panelHeight=stacked?h-176:h-12;
            var paper=Paper("Entry Paper",frame);paperPane=paper.rectTransform;
            Top(paperPane,stacked?(w-panelWidth)/2:w-panelWidth,stacked?176:6,panelWidth,panelHeight);
            var viewport=Scroll("Entry Form",paper.transform,out var content);Top((RectTransform)viewport.transform,30,32,panelWidth-60,panelHeight-60);
            float cw=panelWidth-72;
            var eyebrow=Label("Form Eyebrow",content,settingsOpen?"차림새  /  환경 설정":"입장",17,theme.vermilion);Top(eyebrow.rectTransform,0,0,cw,30);
            var title=Label("Form Title",content,settingsOpen?"편안히 머무르도록":"이야기의 시작",32,theme.ink,true);Top(title.rectTransform,0,40,cw,60);
            var subtitle=Label("Form Subtitle",content,settingsOpen?"나에게 맞는 소리와 조작을 고르세요.":"닉네임을 정하고, 함께할 방으로 입장해주세요.",19,theme.muted);Top(subtitle.rectTransform,0,108,cw,56);
            if(settingsOpen)
            {
                SliderControl(content,"음량",cw,190,0,1,PlayerPrefs.GetFloat("Mumi.Volume",1f),value=>{PlayerPrefs.SetFloat("Mumi.Volume",value);AudioListener.volume=value;},value=>Mathf.RoundToInt(value*100)+" %");
                SliderControl(content,"마우스 감도",cw,290,.03f,.4f,session.LookSensitivity,value=>PlayerPrefs.SetFloat("Mumi.MouseSensitivity",value),value=>value.ToString("F2"));
                SliderControl(content,"메뉴 크기",cw,390,.85f,1.2f,PlayerPrefs.GetFloat("Mumi.UIScale",1f),value=>PlayerPrefs.SetFloat("Mumi.UIScale",value),value=>Mathf.RoundToInt(value*100)+" %",true);
                var hint=Label("Scale Hint",content,"메뉴와 배역서의 크기를 조절합니다.\n작은 창에서는 문서를 스크롤해 읽을 수 있습니다.",18,theme.muted);Top(hint.rectTransform,0,486,cw,82);
                Top((RectTransform)viewport.transform,30,32,panelWidth-60,panelHeight-136);
                var back=MakeButton("Save Settings",paper.transform,"설정 마치기",()=>{PlayerPrefs.Save();settingsOpen=false;Refresh(true);},true);Top((RectTransform)back.transform,30,panelHeight-86,panelWidth-60,56);
                content.sizeDelta=new Vector2(0,584);return;
            }
            FieldLabel(content,"참가자 이름",0,188,cw);
            nameInput=Input(content,"Player Name",session.MenuPlayerName,"이름을 입력하세요",16);Top((RectTransform)nameInput.transform,0,219,cw,50);
            nameInput.onValueChanged.AddListener(value=>session.MenuPlayerName=value);
            FieldLabel(content,"호스트 IP",0,294,cw*.68f);FieldLabel(content,"포트",cw*.72f,294,cw*.28f);
            ipInput=Input(content,"Host IP",session.MenuAddress,"127.0.0.1",64);Top((RectTransform)ipInput.transform,0,325,cw*.68f,50);
            portInput=Input(content,"Port",session.MenuPort,"7777",5);portInput.contentType=InputField.ContentType.IntegerNumber;Top((RectTransform)portInput.transform,cw*.72f,325,cw*.28f,50);
            ipInput.onValueChanged.AddListener(value=>session.MenuAddress=value);portInput.onValueChanged.AddListener(value=>session.MenuPort=value);
            stateText=Label("Connection Feedback",content,"",17,theme.vermilion);Top(stateText.rectTransform,0,394,cw,66);
            hostButton=MakeButton("Host Room",content,"방 만들기",()=>session.ConnectFromDesignedUI(true),true);Top((RectTransform)hostButton.transform,0,472,cw,58);
            joinButton=MakeButton("Join Room",content,"방 참가",()=>session.ConnectFromDesignedUI(false),false,true);Top((RectTransform)joinButton.transform,0,544,cw,58);
            var options=MakeButton("Settings",content,"환경 설정",()=>{settingsOpen=true;Refresh(true);});Top((RectTransform)options.transform,0,616,cw,46);
            var note=Label("Voice Note",content,"네 사람이 모두 준비되면 이야기가 시작됩니다.\n음성 대화는 외부 프로그램을 이용해 주세요.",16,theme.muted);Top(note.rectTransform,0,686,cw,62);
            content.sizeDelta=new Vector2(0,760);
        }
        private void UpdateMain()
        {
            if(settingsOpen)return;
            bool waiting=session.Manager!=null && (session.Manager.IsListening || session.Manager.ShutdownInProgress);
            hostButton.interactable=!waiting;joinButton.interactable=!waiting;
            nameInput.interactable=ipInput.interactable=portInput.interactable=!waiting;
            stateText.text=waiting?"방에 연결하고 있습니다. 잠시만 기다려 주세요.":session.ConnectionError;
            if(waiting && !mainCancel)
            {
                mainCancel=MakeButton("Cancel Connection",paperPane,"연결 취소",()=>session.Leave());
                var rect=(RectTransform)mainCancel.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);rect.sizeDelta=new Vector2(180,40);rect.anchoredPosition=new Vector2(0,10);
            }
            if(mainCancel!=null)mainCancel.gameObject.SetActive(waiting);
        }
        private Button mainCancel;
        private void FieldLabel(Transform parent,string title,float x,float y,float w)
        {var label=Label(title,parent,title,18,theme.muted);Top(label.rectTransform,x,y,w,28);}
        private InputField Input(Transform parent,string name,string value,string placeholder,int limit)
        {
            var bg=Panel(name,parent,theme.paperLight);var border=bg.gameObject.AddComponent<Outline>();border.effectColor=new Color(theme.gold.r,theme.gold.g,theme.gold.b,.6f);border.effectDistance=new Vector2(1,-1);
            var field=bg.gameObject.AddComponent<InputField>();field.targetGraphic=bg;field.characterLimit=limit;
            var text=Label("Input Text",bg.transform,"",22,theme.ink,false,TextAnchor.MiddleLeft);Stretch(text.rectTransform,12);
            var hint=Label("Placeholder",bg.transform,placeholder,21,theme.muted,false,TextAnchor.MiddleLeft);Stretch(hint.rectTransform,12);
            field.textComponent=text;field.placeholder=hint;field.text=value;field.selectionColor=new Color(theme.gold.r,theme.gold.g,theme.gold.b,.3f);
            field.caretColor=theme.vermilion;field.customCaretColor=true;return field;
        }
        private void SliderControl(Transform parent,string title,float w,float y,float min,float max,float current,Action<float> set,Func<float,string> format,bool applyOnRelease=false)
        {
            FieldLabel(parent,title,0,y,w*.65f);
            var valueLabel=Label(title+" Value",parent,format(current),20,theme.ink,false,TextAnchor.UpperRight);Top(valueLabel.rectTransform,w*.65f,y,w*.35f,30);
            var root=Rect(title+" Slider",parent);Top(root,0,y+45,w,30);
            var slider=root.gameObject.AddComponent<Slider>();slider.minValue=min;slider.maxValue=max;
            var rail=Panel("Track",root,new Color(theme.gold.r,theme.gold.g,theme.gold.b,.3f));Top(rail.rectTransform,0,12,w,4);
            var fillArea=Rect("Fill Area",root);Top(fillArea,0,12,w,4);
            var fill=Panel("Fill",fillArea,theme.vermilion);Stretch(fill.rectTransform);
            var handleArea=Rect("Handle Area",root);Stretch(handleArea);handleArea.offsetMin=new Vector2(9,0);handleArea.offsetMax=new Vector2(-9,0);
            var handle=Panel("Handle",handleArea,theme.ink);handle.rectTransform.sizeDelta=new Vector2(18,-6);
            slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;slider.value=current;
            if(applyOnRelease)
            {
                var commit=root.gameObject.AddComponent<JoseonSliderCommit>();commit.commit=()=>{set(slider.value);PlayerPrefs.Save();};
                slider.onValueChanged.AddListener(value=>valueLabel.text=format(value));
            }
            else slider.onValueChanged.AddListener(value=>{set(value);valueLabel.text=format(value);});
        }
        private void BuildLobby(Vector2 size)
        {
            var frame=Frame("Character Register",size);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"人",0,4,56);
            var eyebrow=Label("Lobby Eyebrow",frame,"인물록  /  배경 읽기 다음",17,theme.gold);Top(eyebrow.rectTransform,78,0,w-350,28);
            var title=Label("Lobby Title",frame,"역할 선택",38,theme.paperLight,true);Top(title.rectTransform,76,34,w-350,60);
            counterText=Label("Ready Counter",frame,"",21,theme.paper,false,TextAnchor.MiddleRight);Top(counterText.rectTransform,w-300,10,300,42);
            var hint=Label("Lobby Hint",frame,"맡을 역할을 고른 뒤 준비해 주세요.",18,theme.paper);Top(hint.rectTransform,0,99,w,36);
            seats=new Text[4];
            for(int i=0;i<4;i++)
            {
                var cell=Panel("Participant "+i,frame,new Color(.9f,.85f,.7f,.08f));Top(cell.rectTransform,i*(w+16)/4,145,(w-48)/4,56);
                seats[i]=Label("Name and Status",cell.transform,"",16,theme.paperLight,false,TextAnchor.MiddleCenter);Stretch(seats[i].rectTransform,4);
            }
            bool compact=w<1400;float top=223,cardArea=h-top-124;
            var cardScroll=Scroll("Role Cards Scroll",frame,out var cardContent);Top((RectTransform)cardScroll.transform,0,top,w,cardArea);
            cards=new RoleCard[4];
            var papers=new RectTransform[4];var portraits=new RectTransform[4];
            float cw=compact?(w-20)/2:(w-60)/4;
            float cardHeight=compact?270:500;
            for(int i=0;i<4;i++)
            {
                int index=i;
                var paper=Paper("Role Card "+i,cardContent);papers[i]=paper.rectTransform;Top(paper.rectTransform,0,0,cw,cardHeight);
                var border=Panel("Selection Rule",paper.transform,theme.gold);Top(border.rectTransform,0,0,cw,5);
                var portraitBackground=Panel("Portrait Field",paper.transform,new Color(.12f,.19f,.20f));portraits[i]=portraitBackground.rectTransform;
                float px=compact?14:18,py=compact?19:22,pw=compact?Mathf.Clamp(cw*.34f,110,190):cw-36;
                float ph=compact?cardHeight-38:Mathf.Min(250,pw*1.05f);
                Top(portraitBackground.rectTransform,px,py,pw,ph);
                var portrait=Panel("Character Portrait",portraitBackground.transform,Color.white);Stretch(portrait.rectTransform);
                var sprite=theme.portraits.Length>i?theme.portraits[i]:null;
                if(sprite!=null){portrait.sprite=sprite;portrait.preserveAspect=true;}
                else{portrait.color=Color.clear;var glyph=Label("Portrait Monogram",portraitBackground.transform,new[]{"官","夫","妻","藝"}[i],70,theme.gold,true,TextAnchor.MiddleCenter);Stretch(glyph.rectTransform);}
                float tx=compact?px+pw+20:22,tw=compact?cw-tx-20:cw-44,ty=compact?20:py+ph+16;
                var role=Label("Role Name",paper.transform,RoleTitle(i),compact?27:29,theme.ink,true);Top(role.rectTransform,tx,ty,tw,36);
                float roleHeight=Mathf.Max(36,Mathf.Ceil(role.preferredHeight)+4);Top(role.rectTransform,tx,ty,tw,roleHeight);float next=ty+roleHeight+10;
                string aliasText=RoleAlias(i);
                var alias=Label("Character Name",paper.transform,aliasText,20,theme.vermilion);Top(alias.rectTransform,tx,next,tw,28);
                if(!string.IsNullOrEmpty(aliasText)){float aliasHeight=Mathf.Max(28,Mathf.Ceil(alias.preferredHeight)+4);Top(alias.rectTransform,tx,next,tw,aliasHeight);next+=aliasHeight+8;}
                var description=Label("Role Summary",paper.transform,theme.descriptions.Length>i?theme.descriptions[i]:"",17,theme.muted);Top(description.rectTransform,tx,next,tw,38);
                float descriptionHeight=Mathf.Max(38,Mathf.Ceil(description.preferredHeight)+6);Top(description.rectTransform,tx,next,tw,descriptionHeight);next+=descriptionHeight+18;
                var owner=Label("Role Owner",paper.transform,"",17,theme.ink);Top(owner.rectTransform,tx,next,tw,44);next+=48;
                var status=Label("Role Status",paper.transform,"",16,theme.muted);Top(status.rectTransform,tx,next,tw,42);next+=48;
                var choose=MakeButton("Choose Role "+i,paper.transform,"이 인물 선택",()=>Command("choose",index));Top((RectTransform)choose.transform,tx,next,tw,compact?40:42);
                if(compact)choose.GetComponentInChildren<Text>().fontSize=17;
                cardHeight=Mathf.Max(cardHeight,next+(compact?40:42)+18);
                cards[i]=new RoleCard{border=border,status=status,owner=owner,choose=choose};
            }
            // All cards in the grid use the height required by the longest summary.
            // Growing the content keeps descriptions separate from ownership and buttons.
            for(int i=0;i<4;i++)
            {
                Top(papers[i],compact?(i%2)*(cw+20):i*(cw+20),compact?i/2*(cardHeight+18):0,cw,cardHeight);
                if(compact)portraits[i].sizeDelta=new Vector2(portraits[i].sizeDelta.x,cardHeight-38);
            }
            cardContent.sizeDelta=new Vector2(0,compact?cardHeight*2+18:cardHeight);
            cardContent.anchoredPosition=Vector2.zero;cardScroll.verticalNormalizedPosition=1;
            var footRule=Panel("Footer Rule",frame,new Color(theme.gold.r,theme.gold.g,theme.gold.b,.4f));Top(footRule.rectTransform,0,h-99,w,1);
            var leave=MakeButton("Leave Lobby",frame,"방 나가기",()=>{if(previewState==null)session.Leave();},false,true);Top((RectTransform)leave.transform,0,h-70,160,52);
            readyButton=MakeButton("Ready",frame,"준비 완료",()=>Command("ready"),true);Top((RectTransform)readyButton.transform,w-510,h-70,230,52);
            startButton=MakeButton("Start Game",frame,"배역서 읽기",()=>Command("start"),false,true);Top((RectTransform)startButton.transform,w-260,h-70,260,52);
            noticeText=Label("Lobby Footer",frame,"",17,theme.paper);Top(noticeText.rectTransform,185,h-69,Mathf.Max(100,w-720),60);
        }
        private void UpdateLobby()
        {
            var state=State;if(state==null)return;
            int local=Mathf.Clamp(state.slot,0,3),connected=state.players.Count(p=>p.connected),ready=state.players.Count(p=>p.connected&&p.ready);
            counterText.text=$"입장 {connected} / 4   ·   준비 {ready} / 4";
            for(int i=0;i<4;i++)
            {
                var seat=state.players[i];string shortName=seat.name.Length>10?seat.name.Substring(0,9)+"…":seat.name;
                seats[i].text=(i==local?"나 · ":"")+shortName+"\n"+(!seat.connected?"빈 자리":!seat.loaded?"입장 중":seat.ready?"준비 완료":"선택 중");
                int owner=Array.FindIndex(state.players,p=>p.role==i);
                bool mine=owner==local,taken=owner>=0 && !mine && !state.solo;
                cards[i].border.color=mine?theme.vermilion:theme.gold;
                cards[i].owner.text=state.solo?(mine?"1인 시연 · 남편 고정":"마을 NPC 배역"):owner>=0?state.players[owner].name:"아직 정해지지 않은 역할";
                cards[i].status.text=state.solo?(mine?"내가 맡을 인물 · 남편 고정":"프롤로그 뒤 대화할 수 있습니다"):mine?"내가 맡을 인물":taken?"다른 참가자가 선택했습니다":"선택할 수 있습니다";
                cards[i].status.color=mine?theme.vermilion:theme.muted;
                cards[i].choose.interactable=!state.solo && !taken && !mine && state.players[local].connected;
                SetButtonText(cards[i].choose,state.solo&&!mine?"NPC 배역":mine?"선택한 인물":taken?"선택 완료":"이 인물 선택");
            }
            readyButton.interactable=state.players[local].role>=0 && state.players[local].loaded;
            SetButtonText(readyButton,state.players[local].ready?"준비 취소":"준비 완료");
            bool host=previewState!=null || session.Manager.IsServer;
            startButton.gameObject.SetActive(host);startButton.interactable=state.players.All(p=>p.connected&&p.loaded&&p.ready&&p.role>=0);
            noticeText.text=state.solo?"1인 시연 · 남편(상인)으로 진행합니다.\n준비한 뒤 배역서 읽기를 시작하세요.":host?"네 사람이 모두 준비되면\n배역서 읽기를 시작할 수 있습니다.":"방장이 배역서 읽기를 시작하기를\n기다리고 있습니다.";
        }
        private void BuildLoading(Vector2 size)
        {
            var frame=Frame("Loading Screen",size,760,400);float w=frame.sizeDelta.x;
            var spinner=new GameObject("Loading Spinner",typeof(RectTransform),typeof(JoseonLoadingSpinner));spinner.transform.SetParent(frame,false);
            Top((RectTransform)spinner.transform,(w-58)/2,12,58,58);
            var spinnerRect=(RectTransform)spinner.transform;spinnerRect.pivot=new Vector2(.5f,.5f);spinnerRect.anchoredPosition=new Vector2(w/2,-41);
            var title=Label("Loading Title",frame,"이야기의 다음 장을 펼칩니다",30,Color.white,true,TextAnchor.MiddleCenter);Top(title.rectTransform,0,101,w,58);
            loadStage=Label("Loading Stage",frame,"장면을 준비하고 있습니다.",20,new Color(.72f,.74f,.76f),false,TextAnchor.MiddleCenter);Top(loadStage.rectTransform,0,174,w,54);
            var rail=Panel("Loading Bar Track",frame,new Color(.16f,.17f,.18f));Top(rail.rectTransform,42,256,w-84,6);
            loadFill=Panel("Loading Bar Fill",rail.transform,new Color(.85f,.80f,.67f));
            loadFill.rectTransform.anchorMin=Vector2.zero;loadFill.rectTransform.anchorMax=Vector2.zero;loadFill.rectTransform.offsetMin=loadFill.rectTransform.offsetMax=Vector2.zero;
            loadPercent=Label("Loading Percent",frame,"0%",22,Color.white,false,TextAnchor.MiddleCenter);Top(loadPercent.rectTransform,0,281,w,36);
            stateText=Label("Loading Count",frame,"",18,new Color(.62f,.64f,.66f),false,TextAnchor.MiddleCenter);Top(stateText.rectTransform,0,336,w,50);
            loadingLeaveButton=MakeButton("Leave Loading",screen,"방 나가기",()=>{if(previewState==null)session.Leave();},false,true);
            var leaveRect=(RectTransform)loadingLeaveButton.transform;leaveRect.anchorMin=leaveRect.anchorMax=leaveRect.pivot=new Vector2(.5f,0);
            leaveRect.anchoredPosition=new Vector2(0,24);leaveRect.sizeDelta=new Vector2(180,46);
        }
        private void UpdateLoading()
        {
            float progress=previewState!=null ? .64f : session.SceneLoadProgress;
            loadFill.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(progress),1);
            loadPercent.text=Mathf.RoundToInt(progress*100)+"%";
            loadStage.text=previewState!=null?"장면을 불러오고 있습니다.":session.SceneLoadStatus;
            if(State!=null)
            {
                int count=State.players.Count(p=>p!=null && p.loaded);
                stateText.text="참가자 준비  "+count+" / 4\n모두의 준비가 끝나면 함께 시작합니다.";
            }
            else stateText.text="잠시만 기다려 주세요.";
            loadingLeaveButton.interactable=previewState!=null || session.Manager.IsListening;
        }
        private void BuildReveal(Vector2 size)
        {
            var state=State;if(state==null)return;
            var frame=Frame("Case Closing",size);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"結",0,0,58);
            var eyebrow=Label("Reveal Eyebrow",frame,"결안  /  마지막 장",17,theme.gold);Top(eyebrow.rectTransform,80,0,w-100,30);
            var title=Label("Reveal Title",frame,"사건의 전말",40,theme.paperLight,true);Top(title.rectTransform,78,37,w-100,62);
            var summary=Label("Final Accusation",frame,state.accused<0?"끝내 한 사람을 지목하지 못했습니다.":"마지막 지목  ·  "+Role(state.accused),20,theme.paper);Top(summary.rectTransform,0,112,w,45);
            bool stacked=w<1180;float bodyHeight=h-265;
            var pageScroll=Scroll("Case Documents",frame,out var documents);Top((RectTransform)pageScroll.transform,0,176,w,bodyHeight);
            var ownScore=state.scores?.FirstOrDefault(s=>s.slot==state.slot);
            if(ownScore!=null)
            {
                Top(title.rectTransform,78,37,w-390,62);
                var scoreButton=MakeButton("Show Final Scores",frame,"내 점수 "+ownScore.total+" / "+ownScore.maximum+"점",()=>
                {
                    var card=documents.Find("Final Score "+state.slot) as RectTransform;
                    float padding=card==null?0:Mathf.Clamp(pageScroll.viewport.rect.height-card.rect.height,0,70);
                    float offset=card==null?0:Mathf.Max(0,-card.anchoredPosition.y-padding);
                    pageScroll.verticalNormalizedPosition=1-Mathf.Clamp01(offset/Mathf.Max(1,documents.rect.height-pageScroll.viewport.rect.height));
                });Top((RectTransform)scoreButton.transform,w-280,40,280,56);
            }
            float leftWidth=stacked?w-14:Mathf.Min(430,w*.32f),rightWidth=stacked?w-14:w-leftWidth-30;
            float reportHeight=stacked?530:Mathf.Max(bodyHeight,570);
            var result=Paper("Verdict Paper",documents);Top(result.rectTransform,0,0,leftWidth,stacked?410:reportHeight);
            Seal(result.transform,state.accused==state.culprit?"眞":"未",24,28,50);
            var outcome=Label("Verdict",result.transform,state.accused==state.culprit?"진실에 이르렀다":"진실은 어둠 속에",27,theme.vermilion,true);Top(outcome.rectTransform,90,35,leftWidth-110,52);
            var culpritTag=Label("Culprit Label",result.transform,"사건의 범인",17,theme.muted);Top(culpritTag.rectTransform,26,112,leftWidth-52,28);
            var culprit=Label("Culprit Name",result.transform,Role(state.culprit),29,theme.ink,true);Top(culprit.rectTransform,26,149,leftWidth-52,60);
            var countTitle=Label("Count Title",result.transform,"최종 투표 기록",18,theme.muted);Top(countTitle.rectTransform,26,228,leftWidth-52,32);
            for(int i=0;i<4;i++)
            {
                float rowY=272+i*(stacked?29:61);
                var label=Label("Tally "+i,result.transform,RoleTitle(i)+(i==state.penalty?"  +1":""),18,theme.ink);Top(label.rectTransform,26,rowY,leftWidth-110,30);
                var votes=Label("Votes "+i,result.transform,state.tallies[i]+" 표",19,i==state.culprit?theme.vermilion:theme.ink,false,TextAnchor.UpperRight);Top(votes.rectTransform,leftWidth-95,rowY,65,30);
                if(!stacked)
                {
                    var rail=Panel("Tally Track "+i,result.transform,new Color(theme.gold.r,theme.gold.g,theme.gold.b,.2f));Top(rail.rectTransform,26,rowY+35,leftWidth-52,3);
                    var bar=Panel("Tally Fill "+i,result.transform,i==state.culprit?theme.vermilion:theme.gold);Top(bar.rectTransform,26,rowY+35,(leftWidth-52)*state.tallies[i]/5f,3);
                }
            }
            var story=Paper("Truth Manuscript",documents);Top(story.rectTransform,stacked?0:leftWidth+26,stacked?432:0,rightWidth,reportHeight);
            var storyTag=Label("Story Tag",story.transform,"그날 밤의 기록",31,theme.ink,true);Top(storyTag.rectTransform,34,35,rightWidth-68,56);
            var line=Panel("Manuscript Rule",story.transform,theme.gold);Top(line.rectTransform,34,110,rightWidth-68,1);
            if(stacked)
            {
                // A single document scroll on narrow screens avoids nested-scroll traps.
                var narrative=Label("Narrative",story.transform,state.revelation??"",22,theme.ink);narrative.lineSpacing=1.5f;
                Top(narrative.rectTransform,34,141,rightWidth-68,100);
                float textHeight=Mathf.Ceil(narrative.preferredHeight)+8;
                Top(narrative.rectTransform,34,141,rightWidth-68,textHeight);
                reportHeight=141+textHeight+34;story.rectTransform.sizeDelta=new Vector2(rightWidth,reportHeight);
            }
            else
            {
                var narrativeScroll=Scroll("Narrative Scroll",story.transform,out var narrativeContent);Top((RectTransform)narrativeScroll.transform,34,141,rightWidth-68,reportHeight-174);
                var narrative=Label("Narrative",narrativeContent,state.revelation??"",22,theme.ink);narrative.lineSpacing=1.5f;
                narrative.rectTransform.anchorMin=new Vector2(0,1);narrative.rectTransform.anchorMax=Vector2.one;narrative.rectTransform.pivot=new Vector2(0,1);
                narrative.rectTransform.sizeDelta=new Vector2(-18,0);
                var layout=narrativeContent.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;layout.padding.right=18;
                narrativeContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            }
            float documentsHeight=stacked?432+reportHeight:reportHeight;
            documents.sizeDelta=new Vector2(0,BuildFinalScores(documents,w-14,documentsHeight+26,state.scores));
            var farewell=Label("Farewell",frame,"각자의 이야기를 나누며, 이 밤을 마무리해 주세요.",18,theme.paper);Top(farewell.rectTransform,0,h-56,w-350,50);
            var leave=MakeButton("Return to Main",frame,"메인으로 돌아가기",()=>{if(previewState==null)session.Leave();},true);Top((RectTransform)leave.transform,w-300,h-68,300,56);
        }
    }
}
