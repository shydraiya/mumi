using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class RoundSession
    {
        public bool SoloMode {get;private set;}
        public void EnableSoloMode()
        {
            if(Manager==null || !Manager.IsServer || !Manager.IsConnectedClient)return;
            if(SoloMode || (Rules.Phase!=RoundPhase.Lobby && Rules.Phase!=RoundPhase.CharacterSelection))return;
            if(Manager.ConnectedClients.Count!=1 || seats.Count(s=>s!=null && s.connected)!=1)
            {notice="다른 참가자가 없는 방에서만 P로 1인 시연을 시작할 수 있습니다.";Broadcast();return;}
            int local=Slot(Manager.LocalClientId);if(local<0)return;
            SoloMode=true;
            Rules.ConfigureSolo(local);
            for(int i=0;i<4;i++)if(i!=local)seats[i]=new Seat{token=Guid.NewGuid().ToString("N"),name="자동 배역 "+i,client=ulong.MaxValue-(ulong)i,connected=true,virtualSeat=true,loaded=SceneFor(Rules.Phase)};
            notice="1인 시연 · 남편 고정 · 첫 조사부터 회수 · 증거로 NPC 추궁 · 양도·공개·2차 조사 없음";
            UpdateSoloSeats();Broadcast();
        }
        private void UpdateSoloSeats()
        {
            if(!SoloMode)return;
            int local=Slot(Manager.LocalClientId);if(local<0)return;
            SoloRoundRules.Update(Rules,local);
            foreach(var seat in seats)if(seat!=null && seat.virtualSeat)seat.loaded=SceneFor(Rules.Phase);
        }
        private void HandleSoloShortcut()
        {
            if(View==null || (View.phase!=RoundPhase.Lobby && View.phase!=RoundPhase.CharacterSelection))return;
#if ENABLE_INPUT_SYSTEM
            if(UnityEngine.InputSystem.Keyboard.current!=null && UnityEngine.InputSystem.Keyboard.current.pKey.wasPressedThisFrame)EnableSoloMode();
#else
            if(Input.GetKeyDown(KeyCode.P))EnableSoloMode();
#endif
        }
    }
}
