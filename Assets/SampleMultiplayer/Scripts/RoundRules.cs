using System;
using System.Collections.Generic;
using System.Linq;

namespace Mumi.SampleMultiplayer
{
    // Server-owned rules, independent of scenes, transport and UI.
    public sealed class RoundRules
    {
        public const int Capacity=4, Uncast=-2, Abstain=-1;
        public RoundPhase Phase {get;private set;} = RoundPhase.Lobby;
        public readonly int[] Roles={-1,-1,-1,-1};
        public readonly bool[] Ready=new bool[4], Read=new bool[4];
        public readonly int[] Votes={Uncast,Uncast,Uncast,Uncast}, Tallies=new int[4];
        public readonly bool[] Candidates={true,true,true,true};
        public int PenaltyRole {get;private set;}=-1;
        public int AccusedRole {get;private set;}=-1;
        public bool Runoff {get;private set;}
        public bool Solo {get;private set;}
        public int SoloSlot {get;private set;}=-1;
        public void ConfigureSolo(int slot){if(slot<0 || slot>=Capacity)return;Solo=true;SoloSlot=slot;Roles[slot]=1;}
        public int PrologueStep {get;private set;}
        public bool PrologueComplete=>PrologueStep>=PrologueScript.Lines.Length;
        public bool AdvancePrologue(int slot,int expectedStep)
        {
            var line=PrologueScript.At(PrologueStep);
            if(Phase!=RoundPhase.Prologue || line==null || expectedStep!=PrologueStep ||
                slot<0 || slot>=Capacity || Roles[slot]!=line.readerRole)return false;
            PrologueStep++;return true;
        }
        public bool IsSharedReading => Phase==RoundPhase.Background || Phase==RoundPhase.RulesBriefing;
        public bool IsReading => IsSharedReading || Phase==RoundPhase.RoleReading;
        public bool AllParticipantsReady => Ready.All(r=>r);
        public RoundPhase NextPhase=>NextFor(Phase,Solo);
        public static RoundPhase NextFor(RoundPhase phase,bool solo=false)=>phase switch {
            RoundPhase.Lobby=>RoundPhase.Background,RoundPhase.Background=>RoundPhase.CharacterSelection,
            RoundPhase.CharacterSelection=>RoundPhase.RoleReading,RoundPhase.RoleReading=>RoundPhase.RulesBriefing,
            RoundPhase.RulesBriefing=>RoundPhase.Prologue,RoundPhase.Prologue=>RoundPhase.Investigation1,RoundPhase.Investigation1=>RoundPhase.Discussion1,
            RoundPhase.Discussion1=>solo?RoundPhase.FinalVote:RoundPhase.SuspicionVote,RoundPhase.SuspicionVote=>solo?RoundPhase.FinalVote:RoundPhase.InvestigationDiscussion2,
            RoundPhase.InvestigationDiscussion2=>RoundPhase.FinalVote,RoundPhase.FinalVote=>RoundPhase.Epilogue,RoundPhase.Epilogue=>RoundPhase.Reveal,_=>RoundPhase.Reveal};
        public bool ToggleReady(int slot)
        {
            if(slot<0 || slot>=Capacity || (Phase!=RoundPhase.Lobby && Phase!=RoundPhase.CharacterSelection) ||
                (Phase==RoundPhase.CharacterSelection && Roles[slot]<0))return false;
            Ready[slot]=!Ready[slot];return true;
        }
        public bool ConfirmReading(int slot)
        {if(!IsReading || slot<0 || slot>=Capacity)return false;Read[slot]=true;return true;}
        public bool IsVote => Phase==RoundPhase.SuspicionVote || Phase==RoundPhase.FinalVote;
        public bool CanMove => Phase==RoundPhase.Investigation1 || Phase==RoundPhase.InvestigationDiscussion2;
        public bool CanCollect => Phase==RoundPhase.InvestigationDiscussion2 || Solo && Phase==RoundPhase.Investigation1;
        public bool CanTransfer => !Solo && CanCollect;
        public bool CanShare => !Solo && (Phase==RoundPhase.Discussion1 || Phase==RoundPhase.InvestigationDiscussion2);
        public bool DiscoverEvidence(EvidenceLedger ledger,int slot,string id,bool transferable)
        {
            if(!CanMove || slot<0 || slot>=Capacity || string.IsNullOrEmpty(id))return false;
            if(transferable && ledger.Owners.TryGetValue(id,out int owner) && owner!=slot)return false;
            ledger.Discover(slot,id,transferable && CanCollect);
            return true;
        }
        public bool AllReady => Roles.All(r=>r>=0) && Ready.All(r=>r);
        public bool Choose(int slot,int role)
        {
            if(Phase!=RoundPhase.CharacterSelection || slot<0 || slot>=4 || role<0 || role>=4 || Solo && slot==SoloSlot && role!=1 || Roles.Where((r,i)=>i!=slot).Contains(role))return false;
            Roles[slot]=role;Ready[slot]=false;return true;
        }
        public bool SubmitVote(int slot,int role)
        {
            if(!IsVote || slot<0 || slot>=4 || Roles[slot]<0 || Votes[slot]!=Uncast)return false;
            if(role!=Abstain && (role<0 || role>=4 || Roles[slot]==role || !Candidates[role]))return false;
            Votes[slot]=role;return true;
        }
        public bool AllVoted => Votes.All(v=>v!=Uncast);
        public void Begin(RoundPhase phase)
        {
            Phase=phase;Runoff=false;
            if(phase==RoundPhase.Prologue)PrologueStep=0;
            if(IsReading)Array.Clear(Read,0,Capacity);
            if(phase==RoundPhase.CharacterSelection)Array.Clear(Ready,0,Capacity);
            if(IsVote) ResetBallot();
        }
        private void ResetBallot()
        {for(int i=0;i<4;i++){Votes[i]=Uncast;Tallies[i]=0;Candidates[i]=true;}}
        // false means a single runoff is required; true means the vote is resolved.
        public bool FinishVote()
        {
            if(!IsVote)throw new InvalidOperationException("No active ballot");
            Array.Clear(Tallies,0,4);
            foreach(int vote in Votes)if(vote>=0)Tallies[vote]++;
            if(Phase==RoundPhase.FinalVote && PenaltyRole>=0 && Candidates[PenaltyRole])Tallies[PenaltyRole]++;
            int max=Tallies.Max();
            var tied=Enumerable.Range(0,4).Where(i=>Candidates[i] && Tallies[i]==max && max>0).ToArray();
            if(tied.Length>1 && !Runoff)
            {
                for(int i=0;i<4;i++){Candidates[i]=tied.Contains(i);Votes[i]=Uncast;}
                Runoff=true;return false;
            }
            int winner=tied.Length==1?tied[0]:-1;
            if(Phase==RoundPhase.SuspicionVote)PenaltyRole=winner;else AccusedRole=winner;
            return true;
        }
    }

    public sealed class EvidenceLedger
    {
        public readonly HashSet<string>[] Found={new HashSet<string>(),new HashSet<string>(),new HashSet<string>(),new HashSet<string>()};
        public readonly HashSet<string> Public=new HashSet<string>();
        public readonly Dictionary<string,int> Owners=new Dictionary<string,int>();
        public readonly Dictionary<string,int> Offers=new Dictionary<string,int>();
        public void Discover(int slot,string id,bool physical)
        {Found[slot].Add(id);if(physical && !Owners.ContainsKey(id))Owners[id]=slot;}
        public bool Publish(int slot,string id)
        {return (Found[slot].Contains(id) || Owners.TryGetValue(id,out int owner)&&owner==slot) && Public.Add(id);}
        public bool Offer(int slot,string id,int recipient)
        {
            if(recipient<0||recipient>=4||recipient==slot||!Owners.TryGetValue(id,out int owner)||owner!=slot)return false;
            Offers[id]=recipient;return true;
        }
        public bool Accept(int recipient,string id)
        {
            if(!Offers.TryGetValue(id,out int target)||target!=recipient)return false;
            Owners[id]=recipient;Found[recipient].Add(id);Offers.Remove(id);return true;
        }
    }
}
