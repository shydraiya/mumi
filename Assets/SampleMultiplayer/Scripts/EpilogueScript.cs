using System;
using System.Collections.Generic;
using System.Linq;

namespace Mumi.SampleMultiplayer
{
    public enum MagistrateEnding { None, ThreeRecords, SisterAccusation }
    [Serializable] public sealed class EpilogueLine
    {
        public int readerRole,escortRole=-1;
        public string speaker,text;
        public float minimumSeconds;
    }
    [Serializable] public sealed class EpiloguePlan
    {
        public int accused;
        public MagistrateEnding magistrateEnding;
        public EpilogueLine[] lines=Array.Empty<EpilogueLine>();
        public EpilogueLine At(int index)=>index>=0 && index<lines.Length?lines[index]:null;
    }
    public static class EpilogueScript
    {
        public const string SisterOrnament="ST_SISTER_ORNAMENT";
        public static readonly string[] Records={"SC_OFFICE_BRIBERY","SC_ILLEGAL_TAX","SC_PAST_MURDER"};
        public static EpiloguePlan Build(int accused,int[] roles,EvidenceLedger evidence)
        {
            bool OwnedBy(string id,int role)=>evidence.Owners.TryGetValue(id,out int slot) && slot>=0 && slot<roles.Length && roles[slot]==role;
            bool OutsideMagistrate(string id)=>evidence.Owners.TryGetValue(id,out int slot) && slot>=0 && slot<roles.Length && roles[slot]>=0 && roles[slot]!=0;
            bool ornament=OwnedBy(SisterOrnament,3);
            var ending=OwnedBy(Records[2],3)||ornament?MagistrateEnding.SisterAccusation:
                Records.All(OutsideMagistrate)?MagistrateEnding.ThreeRecords:MagistrateEnding.None;
            var lines=new List<EpilogueLine>();
            void Say(int role,string speaker,string text,float seconds=0,int escort=-1)=>lines.Add(new EpilogueLine{readerRole=role,speaker=speaker,text=text,minimumSeconds=seconds,escortRole=escort});
            var names=new[]{"사또","상인","상인의 아내","기생"};
            Say(0,"나레이션","길었던 조사가 끝났다. 네 사람은 마지막으로 서로를 바라보았다. 이제, 그들이 내린 선택의 결과를 마주할 시간이었다.",1);
            if(accused>=0 && accused<4)
            {
                Say(1,"촌장","그대들이 마지막으로 지목한 사람은… "+names[accused]+"이오. 이 죽음에 관해 할 말이 있소?");
                if(accused==2)
                {
                    Say(2,"아내","…제가 했어요. 그분을 죽인 건 저예요. 남편을 잃게 될까 봐… 그분이 떠나려는 순간, 붙잡아야 한다는 생각밖에 들지 않았어요.");
                    Say(2,"아내","혹시 몰라 가져갔던 둔기로 머리를 내리쳤어요. 쓰러진 모습을 보고 너무 놀라서 도망쳤어요. 서신도 제가 꺼내 숨겼어요. 이제 더는 숨길 수 없겠네요….");
                    Say(1,"남편 · 상인","당신이… 어째서 혼자 그런 일을…. 내가 곁에 있었더라면, 무슨 생각을 하는지 물어봤더라면….");
                    Say(2,"아내","당신과 살던 집으로 돌아가고 싶었어요. 하지만… 제가 한 일을 없던 일로 만들 수는 없겠지요.");
                }
                else
                {
                    string protest=accused==0?"무슨 소리냐! 나는 어사를 죽이지 않았다! 의심스럽다는 이유만으로 이 고을의 사또를 범인으로 몰아세우겠다는 것이냐!":
                        accused==1?"아닙니다! 저는 그분을 죽이지 않았습니다! 제 말을 다시 들어 주십시오. 이렇게 범인으로 끌려갈 수는 없습니다!":
                        "저는 어사 나리를 죽이지 않았어요! 밝혀야 할 일이 있었단 말이에요. 제발, 의심과 사실을 같은 것으로 보지 말아 주세요!";
                    Say(accused,names[accused],protest);
                    Say(1,"촌장","그대의 항변은 들었소. 하지만 이 자리의 지목을 피할 수는 없소. 함께 가도록 하시오.");
                }
            }
            else Say(1,"촌장","끝내 한 사람을 지목하지 못했구려. 어사의 죽음에 대한 의문은 이대로 남게 되었소.");

            if(ending==MagistrateEnding.SisterAccusation)
            {
                Say(3,"기생",ornament?"잠깐만요. 이 죽음과는 별개로, 제가 고발할 사람이 있습니다. 사또입니다. 사또에게서 찾은 이 장신구는 살해당한 제 언니의 것이에요.":"잠깐만요. 이 죽음과는 별개로, 제가 고발할 사람이 있습니다. 사또입니다. 여기, 오 년 전 한 여인을 죽인 일을 드러내는 기록이 제 손에 있어요.");
                Say(3,"기생","그 여인은 제 언니예요. 사또는 제 언니를 겁탈하고 죽였습니다. 저는 그 죄를 밝히려고 여기까지 왔어요. 이제 이 증거를 더는 숨기게 두지 않겠어요.");
                Say(0,"사또",ornament?"그 장신구를… 네가 가지고 있었단 말이냐! 이 자리에서 그런 일을 들추다니…!":"그 기록을… 네가 가지고 있었단 말이냐! 이 자리에서 그런 일을 들추다니…!");
                Say(1,"촌장","고발과 증거를 함께 받겠소. 어사의 살인범 지목과는 별개로, 사또 역시 이 죄를 밝히기 위한 조사를 피할 수 없소.");
            }
            else if(ending==MagistrateEnding.ThreeRecords)
            {
                Say(1,"촌장","아직 끝나지 않았소, 사또. 관직을 산 기록, 백성에게 부당하게 거둔 장부, 그리고 오 년 전 살인에 관한 기록. 세 가지가 모두 그대의 손을 벗어나 다른 이들의 손에 있소.");
                Say(0,"사또","그것들을 전부…! 내가 누구인지 알고 이러는 것이냐. 내 지위를 이렇게 짓밟고도 무사할 줄 아느냐!");
                Say(1,"촌장","관복이 죄를 가려 주지는 못하오. 이 기록들을 가지고 그대의 죄를 묻겠소. 사또도 함께 가시오.");
            }
            if(accused>=0 && accused<4)
                Say(0,"나레이션",accused==2?"아내는 고개를 떨구었다. 끝내 자신의 범행을 시인한 그녀는 사람들에게 붙잡혀 끌려갔다.":(accused==0?"사또는":names[accused]+"은")+" 어사를 죽이지 않았다며 끝까지 억울함을 호소했다. 그러나 항변은 받아들여지지 않았고, 지목된 이는 사람들에게 붙잡혀 끌려갔다.",4,accused);
            if(ending!=MagistrateEnding.None && accused!=0)
                Say(0,"나레이션",ending==MagistrateEnding.SisterAccusation?"언니의 죽음을 고발하는 기생의 목소리가 남았다. 사또는 더 이상 관복 뒤에 숨지 못한 채, 사람들에게 붙잡혀 끌려갔다.":"세 기록은 사또의 손으로 돌아가지 않았다. 위세를 부리던 사또 역시, 자신의 죄를 묻는 사람들에게 붙잡혀 끌려갔다.",4,0);
            if(ending==MagistrateEnding.SisterAccusation)Say(3,"기생","언니… 너무 늦었지요. 그래도 이제, 그 사람의 죄를 말할 수 있게 되었어요.");
            Say(0,"나레이션","밤은 끝나 가고 있었다. 누가 붙잡혔는지와, 그날 밤 정말 무슨 일이 있었는지는 같은 이야기일까. 이제 사건의 전말과 각자의 마지막 결과를 확인할 차례다.");
            return new EpiloguePlan{accused=accused,magistrateEnding=ending,lines=lines.ToArray()};
        }
        public static bool CanAdvance(EpiloguePlan plan,int step,int expected,int role)=>plan?.At(step)!=null && step==expected && plan.At(step).readerRole==role;
    }
}
