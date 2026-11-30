namespace Mumi.SampleMultiplayer
{
    public sealed class PrologueLine
    {
        public readonly int readerRole;
        public readonly string speaker,text;
        public readonly float minimumSeconds;
        public PrologueLine(int role,string speaker,string text,float seconds=0)
        {readerRole=role;this.speaker=speaker;this.text=text;minimumSeconds=seconds;}
    }

    // Shared performance script. Private motives and the killer's identity remain in role briefs.
    public static class PrologueScript
    {
        public const int GatherStep=2;
        public static readonly PrologueLine[] Lines={
            new PrologueLine(0,"나레이션","산골 마을의 밤. 산길을 살피던 촌장은 길가에 쓰러진 사람을 발견했다. 불길한 예감에 발걸음을 재촉한 그는, 이내 시신 곁으로 달려갔다.",6),
            new PrologueLine(1,"촌장","이보시오! 정신을 차려 보시오! …이미 숨이 끊어졌군. 그런데 이것은… 마패? 이분은 암행어사셨단 말인가!"),
            new PrologueLine(0,"나레이션","촌장은 사람을 불러 주변을 살피게 했다. 얼마 지나지 않아, 그날 밤 이 근방에 있던 네 사람이 시신 앞으로 불려 왔다. 사또, 상인과 그의 아내, 그리고 기생이었다.",2),
            new PrologueLine(1,"촌장","모두 이리 가까이 오시오. 여기 쓰러진 분을 보시오. 이분의 품에서 나온 마패요. 암행어사께서 우리 마을에서 목숨을 잃으셨소."),
            new PrologueLine(0,"사또","암행어사라고? …아니, 어찌 이런 참혹한 일이! 누가 감히 조정의 사람에게 손을 댔단 말이냐!"),
            new PrologueLine(1,"남편 · 상인","이분이… 정말 돌아가셨다는 겁니까? 대체 이곳에서 무슨 일이 있었던 겁니까…?"),
            new PrologueLine(2,"아내","아…! 정말 사람이 죽었네요. 어쩌다가… 이런 일이… 가까이 가기가 무서워요."),
            new PrologueLine(3,"기생","어사 나리께서… 이럴 수가. 누가 이분을 이렇게 만든 겁니까?"),
            new PrologueLine(1,"촌장","어사의 죽음이오. 그저 마을의 변사로 끝날 일이 아니란 말이오. 범인도 밝히지 못한 채 조정에 알려지면, 이 주변 일대가 역모에 연루되었다며 몰살당할 것이오."),
            new PrologueLine(1,"촌장","그대들 넷은 그날 밤 이 근방에 있었소. 서로 무엇을 보았는지, 어디에 있었는지부터 맞춰 보시오. 우리 손으로 범인을 찾아내야 하오."),
            new PrologueLine(0,"사또","무엄하다! 나는 이 고을의 사또다. 어찌 나를 저들과 한데 세워 의심한단 말이냐! 수사는 관아에 맡겨라. 나는 돌아가겠다."),
            new PrologueLine(1,"촌장","거기 서시오. 내가 지금은 산골의 촌장 노릇을 한다고, 관아의 위세도 모를 사람으로 보이시오? 나 또한 조정의 높은 자리에 몸담았던 사람이오."),
            new PrologueLine(1,"촌장","어사의 시신 앞에서는 사또의 관복도 면죄부가 되지 못하오. 지금 자리를 뜨면, 조사도 받지 않고 달아났다고 내가 직접 증언하겠소. 그래도 가시겠소?"),
            new PrologueLine(0,"사또","…허, 말이 지나치구나. 좋다. 내 결백을 밝히기 위해서라도 잠시 남아 주겠다. 허나 근거 없는 모함은 용납하지 않겠다."),
            new PrologueLine(1,"남편 · 상인","저도 남겠습니다. 누가 이런 일을 벌였는지 알아내야 하지 않겠습니까. 제가 아는 것은 말씀드리겠습니다."),
            new PrologueLine(2,"아내","저도… 함께 알아보겠어요. 마을 사람들까지 위험해지는 것은 바라지 않아요."),
            new PrologueLine(3,"기생","저 역시 물러서지 않겠습니다. 어사 나리께 무슨 일이 있었는지 밝혀야겠어요."),
            new PrologueLine(1,"촌장","좋소. 먼저 서로 누구인지부터 밝히시오. 간단히 소개를 마친 뒤, 현장에 남은 흔적을 살피도록 하시오."),
            new PrologueLine(0,"사또 · 자기소개","나는 이 고을을 맡은 사또다. 어사의 죽음은 나로서도 그냥 넘길 수 없는 일이다. 섣부른 추측보다 확실한 증거를 가져오도록 해라."),
            new PrologueLine(1,"남편 · 상인 · 자기소개","저는 이 마을에서 장사하며 살아가는 상인입니다. 여기 있는 사람은 제 아내입니다. 마을과 가족을 위해서라도 사건을 밝히는 데 힘을 보태겠습니다."),
            new PrologueLine(2,"아내 · 자기소개","저는 상인의 아내입니다. 이 마을에서 남편과 함께 살고 있어요. 제가 보고 아는 것부터 차근차근 이야기해 볼게요."),
            new PrologueLine(3,"기생 · 자기소개","저는 기생입니다. 사람을 만나고 이야기를 듣는 일이 익숙하지요. 오늘만큼은 흘려들은 말 하나라도 다시 생각해 보겠습니다."),
            new PrologueLine(0,"나레이션","네 사람은 서로의 얼굴을 살폈다. 놀람과 의심이 뒤섞인 침묵 속에서, 누구도 먼저 등을 돌리지 못했다. 이제, 시신 주변에 남은 흔적부터 살펴볼 차례다.")
        };
        public static PrologueLine At(int step)=>step>=0 && step<Lines.Length?Lines[step]:null;
    }
}
