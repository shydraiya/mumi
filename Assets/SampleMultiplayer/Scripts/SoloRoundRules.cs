namespace Mumi.SampleMultiplayer
{
    // Passive seats for a local presentation. No clients, avatars or simulated reasoning.
    public static class SoloRoundRules
    {
        public static void ReleaseCompanionRoles(RoundRules rules,int localSlot)
        {
            if(rules.Phase!=RoundPhase.CharacterSelection)return;
            for(int i=0;i<RoundRules.Capacity;i++)if(i!=localSlot)rules.Roles[i]=-1;
        }
        public static void Update(RoundRules rules,int localSlot)
        {
            if(localSlot<0 || localSlot>=RoundRules.Capacity)return;
            if(rules.Phase==RoundPhase.CharacterSelection)
            {
                ReleaseCompanionRoles(rules,localSlot);
                if(rules.Roles[localSlot]!=1)rules.Choose(localSlot,1);
                if(rules.Roles[localSlot]>=0)
                {
                    int role=0;
                    for(int i=0;i<RoundRules.Capacity;i++)if(i!=localSlot)
                    {while(role==rules.Roles[localSlot])role++;rules.Choose(i,role++);}
                }
            }
            for(int i=0;i<RoundRules.Capacity;i++)if(i!=localSlot)
            {
                if(rules.Phase==RoundPhase.Lobby || rules.Phase==RoundPhase.CharacterSelection)rules.Ready[i]=true;
                if(rules.IsReading)rules.ConfirmReading(i);
                if(rules.IsVote && rules.Votes[i]==RoundRules.Uncast)rules.SubmitVote(i,RoundRules.Abstain);
            }
        }
    }
}
