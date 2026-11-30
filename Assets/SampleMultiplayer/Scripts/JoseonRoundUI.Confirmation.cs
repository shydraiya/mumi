using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private RectTransform phaseConfirmation;
        private Button phaseConfirmButton;
        private string pendingPhaseCommand;
        private int pendingPhaseValue,pendingPhaseEpoch,cancelledConfirmationFrame=-1;
        private RoundPhase pendingPhase;
        public bool PhaseConfirmationOpen=>phaseConfirmation!=null;
        private bool NeedsPhaseConfirmation(string kind,int value)
        {
            var state=State;if(state==null)return false;
            if(kind=="advance" || kind=="start" || kind=="read" || kind=="vote")return true;
            if(kind=="ready")return state.phase==RoundPhase.Lobby && state.slot>=0 && !state.players[state.slot].ready;
            if(kind=="prologueNext")return value==PrologueScript.Lines.Length-1;
            return kind=="epilogueNext" && state.epilogue!=null && value==state.epilogue.lines.Length-1;
        }
        private void ShowPhaseConfirmation(string kind,int value)
        {
            if(PhaseConfirmationOpen)return;
            var state=State;pendingPhaseCommand=kind;pendingPhaseValue=value;pendingPhaseEpoch=state.epoch;pendingPhase=state.phase;
            var overlay=Panel("Phase Confirmation",safe,new Color(0,0,0,.78f));phaseConfirmation=overlay.rectTransform;Stretch(phaseConfirmation);phaseConfirmation.SetAsLastSibling();
            float w=Mathf.Min(720,safe.rect.width-48),h=Mathf.Min(340,safe.rect.height-32);
            var paper=Paper("Phase Confirmation Paper",phaseConfirmation);var rect=paper.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(w,h);
            var title=Label("Phase Confirmation Title",paper.transform,kind=="vote"?"투표를 제출할까요?":"다음 단계로 넘어갈까요?",28,theme.ink,true);Top(title.rectTransform,28,28,w-56,50);
            string body;
            if(kind=="vote")body=(value==RoundRules.Abstain?"기권표":Role(value)+"에게 주는 표")+"를 제출합니다.\n제출한 투표는 변경할 수 없습니다. 모두 제출하면 다음 단계로 진행합니다.";
            else
            {
                var next=kind=="start"?RoundPhase.RoleReading:kind=="ready"?RoundPhase.Background:RoundRules.NextFor(state.phase,state.solo);
                body="다음 단계 · "+RoundSession.PhaseName(next)+"\n\n"+(kind=="read" || kind=="ready"?"확인을 완료하면 다른 참가자들의 준비가 끝난 뒤 함께 넘어갑니다.":"현재 단계를 마치고 진행합니다. 준비되지 않았다면 취소해 주세요.");
                if(state.solo && state.phase==RoundPhase.Investigation1)body+="\n조사를 마치면 추가로 단서를 수집할 수 없습니다.";
            }
            var text=Label("Phase Confirmation Body",paper.transform,body,20,theme.ink);Top(text.rectTransform,28,94,w-56,h-188);
            var cancel=MakeButton("Cancel Phase Transition",paper.transform,"취소 · 계속하기",()=>CancelPhaseConfirmation());Top((RectTransform)cancel.transform,28,h-72,(w-72)/2,48);
            phaseConfirmButton=MakeButton("Confirm Phase Transition",paper.transform,kind=="vote"?"네, 제출하기":"네, 넘어가기",ConfirmPhaseTransition,true);Top((RectTransform)phaseConfirmButton.transform,w/2+8,h-72,(w-72)/2,48);
            cancel.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnRight=phaseConfirmButton,selectOnUp=phaseConfirmButton,selectOnDown=phaseConfirmButton};
            phaseConfirmButton.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=cancel,selectOnUp=cancel,selectOnDown=cancel};
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
        }
        private bool PendingPhaseValid()
        {
            var state=State;if(state==null || state.phase!=pendingPhase || state.epoch!=pendingPhaseEpoch)return false;
            if(pendingPhaseCommand=="prologueNext" && state.prologueStep!=pendingPhaseValue)return false;
            if(pendingPhaseCommand=="epilogueNext" && state.epilogueStep!=pendingPhaseValue)return false;
            if(pendingPhaseCommand=="vote" && state.ownVoteSubmitted)return false;
            return true;
        }
        private void ConfirmPhaseTransition()
        {
            if(!PhaseConfirmationOpen)return;
            if(!PendingPhaseValid() || State.paused || State.loading){ClosePhaseConfirmation();return;}
            var kind=pendingPhaseCommand;int value=pendingPhaseValue;ClosePhaseConfirmation();DispatchCommand(kind,value);
        }
        private void ClosePhaseConfirmation()
        {
            if(phaseConfirmation!=null){phaseConfirmation.gameObject.SetActive(false);if(Application.isPlaying)Destroy(phaseConfirmation.gameObject);else DestroyImmediate(phaseConfirmation.gameObject);}
            phaseConfirmation=null;phaseConfirmButton=null;pendingPhaseCommand=null;
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        }
        public bool CancelPhaseConfirmation()
        {
            if(!PhaseConfirmationOpen)return cancelledConfirmationFrame==Time.frameCount;
            ClosePhaseConfirmation();cancelledConfirmationFrame=Time.frameCount;return true;
        }
        private void UpdatePhaseConfirmation()
        {
            if(!PhaseConfirmationOpen)return;
            if(!PendingPhaseValid()){ClosePhaseConfirmation();return;}
            phaseConfirmButton.interactable=!State.paused && !State.loading;
#if ENABLE_INPUT_SYSTEM
            if(UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)CancelPhaseConfirmation();
#else
            if(Input.GetKeyDown(KeyCode.Escape))CancelPhaseConfirmation();
#endif
        }
    }
}
