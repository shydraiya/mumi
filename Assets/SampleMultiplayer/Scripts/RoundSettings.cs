using System;
using System.Linq;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public enum RoundPhase { Lobby=0, RoleReading=1, Investigation1=2, Discussion1=3, SuspicionVote=4, InvestigationDiscussion2=5, FinalVote=6, Reveal=7, Background=8, CharacterSelection=9, RulesBriefing=10, Prologue=11, Epilogue=12 }

    [CreateAssetMenu(menuName="Mumi/Round Settings")]
    public sealed class RoundSettings : ScriptableObject
    {
        public string title = "사건의 밤";
        public string storyVersion;
        [Tooltip("검증용 이전 가안 단서를 포함합니다. 확정 서사 플레이에서는 끕니다.")]
        public bool includeProvisionalEvidence;
        [HideInInspector] public int evidenceReviewVersion;
        public JoseonUITheme uiTheme;
        [Header("배경음악")]
        public AudioClip[] investigationMusic = Array.Empty<AudioClip>();
        public AudioClip votingMusic;
        public AudioClip epilogueMusic;
        [Range(0,1)] public float musicVolume = .45f;
        [Header("상호작용 효과음")]
        public AudioClip doorOpenSound, doorCloseSound;
        public AudioClip paperInspectSound, objectInspectSound, clothInspectSound, traceInspectSound, evidencePickupSound;
        [Range(0,1)] public float effectsVolume = .7f;
        [Header("1인 시연 NPC")]
        public NpcDialogue[] soloRoleDialogues=Array.Empty<NpcDialogue>();
        public GameObject soloReplyPrefab;
        public const string SoloRulesText="1인 시연에서는 남편(상인)을 맡습니다. 사또·아내·기생은 프롤로그 뒤 마을의 NPC로 등장합니다. 가까이 가서 E로 질문하세요. 불리한 사실을 숨기거나 거짓말할 수 있습니다. 물증을 회수하거나 증언·관찰 기록을 확보한 뒤 다시 물으면 진술이 달라질 수 있습니다.\n\n첫 조사부터 물증을 회수할 수 있습니다. 물증 추궁 조건은 실제 소유, 관찰·증언 추궁 조건은 나의 견문록 기록으로 판정합니다. 처음 들은 말과 추궁 뒤의 말은 각각 Tab에 남습니다.\n\n진행: 1차 조사 → 조사 내용 정리 → 최종 투표 → 에필로그 → 전말·점수. 2차 조사는 진행하지 않습니다. 1인 시연에서는 중간 투표와 가산표가 없습니다. 양도·공개 기능은 사용하지 않습니다.\n\nWASD 이동 · E 조사/대화 · Tab 견문록 · B 배역서 · Esc 설정";
        [Header("공동 안내 문구")]
        public string backgroundTitle="이야기의 배경";
        [TextArea(6,24)] public string backgroundText="(추후 추가 예정)";
        public string rulesTitle="이야기에 앞서 · 진행 안내";
        [TextArea(12,30)] public string rulesText="1차 조사\n마을에서 단서를 조사하고 개인 발견 기록을 남깁니다. 이때 증거를 가져가거나 숨길 수는 없습니다.\n\n1차 토론 → 의심 투표\n이동 없이 발견 기록을 비교합니다. 전체 공개로 증거를 모두에게 제시할 수 있습니다. 가장 수상한 사람에게 투표하며, 최다 득표자는 최종 투표에서 가산 1표를 받습니다.\n\n2차 조사 + 토론\n마을을 자유롭게 이동하며 추가로 조사하고 토론합니다. 물리 증거는 현장에서 다시 조사하면 회수·소유할 수 있고, 상대방이 수락하면 양도할 수 있습니다. 기존 발견 기록과 공개 정보는 유지됩니다.\n\n최종 투표 → 사건의 전말\n범인이라고 생각하는 사람에게 비밀투표합니다. 투표가 끝나면 결과와 사건의 전말을 확인합니다.\n\n기본 조작\nWASD 이동 · 마우스 시점 · E 조사/문 · Tab 견문록 · B 배역서/증거 메뉴\n외부 음성 채팅을 사용하세요. 개인 배역서는 본인에게만 보입니다. 단계별 남은 시간을 확인하며 진행해 주세요.";

        [Header("규칙 안내 · 추가 페이지 (진행 안내 다음에 표시)")]
        public RoundGuidePage[] additionalRulesPages={
            new RoundGuidePage{title="역할에 몰입하기 · 거짓말과 비밀",text="각자 맡은 인물의 입장에서 말하고 행동해 주세요. 개인 배역서의 비밀을 언제, 얼마나 밝힐지는 스스로 결정할 수 있습니다.\n\n거짓말은 가능합니다. 범인뿐 아니라 다른 인물도 자신의 목적과 비밀을 위해 사실을 숨기거나 다른 주장을 할 수 있습니다. 상대의 말이 모두 사실이라고 가정하지 말고 단서와 진술을 비교해 보세요.\n\n다만 증거 화면이나 투표 결과를 조작해서는 안 됩니다. 게임의 조작·진행 규칙은 모두 함께 지켜 주세요."},
            new RoundGuidePage{title="배역서는 자신의 말로",text="개인 배역서를 원문 그대로 읽거나 복사해서 전달하는 것은 금지합니다. 배역서 화면이나 스크린샷을 다른 참가자에게 보여주지 마세요.\n\n이야기하고 싶은 내용은 자신이 맡은 인물의 말로 바꾸어 설명해 주세요. 문서의 문장이나 표현보다, 그 인물이 무엇을 보았고 어떻게 생각하는지를 전하는 것이 중요합니다.\n\n다른 참가자에게 배역서를 보여 달라고 요구하거나, 몰래 화면을 보는 행동도 하지 말아 주세요."},
            new RoundGuidePage{title="메타 추리는 지양하고, 함께 즐기기",text="추리는 이야기 속 단서와 인물의 진술을 바탕으로 해 주세요. 파일명·코드·모델 이름·UI 오류·제작 사정처럼 이야기 밖의 정보로 범인을 판단하는 메타 추리는 지양해 주세요.\n\n다른 사람의 화면이나 배역서를 엿보거나 외부 자료로 정답을 찾지 말아 주세요. 규칙이나 조작에 문제가 생겼다면 추리 근거로 삼지 말고 함께 확인해 주세요.\n\n상대의 발언을 끝까지 듣고 모두에게 이야기할 기회를 주세요. 인물 사이의 의심과 갈등은 역할극 안에서 표현하고, 플레이어 개인에 대한 비난은 삼가 주세요."}
        };
        public RoundGuidePage[] GetRulesPages(bool solo=false)=>new[]{new RoundGuidePage{title=solo?"1인 시연 진행 안내":"진행 순서와 기본 조작",text=solo?SoloRulesText:rulesText}}
            .Concat((additionalRulesPages??Array.Empty<RoundGuidePage>()).Where(p=>p!=null).Select(p=>solo && p.title=="개인 목표와 점수"?new RoundGuidePage{title=p.title,text="남편의 목표는 최종 살인범으로 지목되지 않기 6점, 최종 투표에서 진범에게 투표하기 2점, 가문 유품을 소유하기 2점, 재상 일가의 옛 기록을 견문록에 등록하기 2점입니다. 최대 12점이며 기존 개인 목표 판정을 따릅니다. NPC의 추궁과 추가 체포는 점수 규칙을 바꾸지 않습니다."}:p)).ToArray();

        public string mainScene = "MainMenu", lobbyScene = "Lobby", villageScene = "Village", resolutionScene = "Resolution";
        [Min(10)] public int roleReadingSeconds = 300;
        [Min(10)] public int investigation1Seconds = 900;
        [Min(10)] public int discussion1Seconds = 600;
        [Min(10)] public int suspicionVoteSeconds = 90;
        [Min(10)] public int investigationDiscussion2Seconds = 1200;
        [Min(10)] public int finalVoteSeconds = 90;
        [Min(10)] public int runoffSeconds = 60;
        [Min(30)] public int sceneLoadTimeoutSeconds = 180;
        public Vector3 spawnOrigin = new Vector3(105.77f,-50.67f,7.3f);
        public RoleDefinition[] roles = new RoleDefinition[4];
        public EvidenceDefinition[] evidence = Array.Empty<EvidenceDefinition>();
        [Range(0,3)] public int culpritRole = 2;
        [TextArea(5,20)] public string revelation;
        public bool IsEvidenceAvailable(EvidenceDefinition entry,bool includeProvisional)=>entry!=null && entry.item!=null && (!entry.provisional || includeProvisional);
        public EvidenceDefinition FindEvidence(string id,bool includeProvisional)=>
            (evidence??Array.Empty<EvidenceDefinition>()).FirstOrDefault(e=>IsEvidenceAvailable(e,includeProvisional) && e.item.Id==id);
        public bool ValidateEvidence(out string error)
        {
            error=null;
            var ids=new System.Collections.Generic.HashSet<string>();
            foreach(var entry in evidence??Array.Empty<EvidenceDefinition>())
            {
                if(entry==null || entry.item==null || string.IsNullOrWhiteSpace(entry.item.Id) || !ids.Add(entry.item.Id))
                {error="증거 데이터의 누락 또는 중복 ID를 확인하세요.";return false;}
                if(entry.dialogueOnly && entry.transferable)
                {error="NPC 증언은 회수·양도 대상으로 설정할 수 없습니다.";return false;}
            }
            foreach(var entry in (evidence??Array.Empty<EvidenceDefinition>()).Where(e=>IsEvidenceAvailable(e,includeProvisionalEvidence)))
                foreach(string required in entry.access?.requiredDiscoveries??Array.Empty<string>())
                    if(required==entry.item.Id || FindEvidence(required,includeProvisionalEvidence)==null)
                    {error="사용할 증거의 선행 조건에 자기 자신 또는 사용할 수 없는 증거가 있습니다.";return false;}
            var assigned=new System.Collections.Generic.HashSet<string>();
            foreach(var role in roles??Array.Empty<RoleDefinition>())
                foreach(var item in role?.startingEvidence??Array.Empty<DiscoveryItem>())
                {
                    var entry=item==null?null:evidence?.FirstOrDefault(e=>e.item==item);
                    if(entry==null || !IsEvidenceAvailable(entry,includeProvisionalEvidence) || !entry.transferable || entry.dialogueOnly || !assigned.Add(item.Id))
                    {error="시작 소지품은 등록된 물리 증거여야 하며 여러 배역에 중복 배정할 수 없습니다.";return false;}
                }
            return true;
        }
        public bool ValidateScoring(out string error)
        {
            error=null;
            foreach(var role in roles??Array.Empty<RoleDefinition>())
            {
                var ids=new System.Collections.Generic.HashSet<string>();
                foreach(var o in role?.objectives??Array.Empty<RoleObjective>())
                {
                    if(o==null||string.IsNullOrWhiteSpace(o.id)||!ids.Add(o.id)||o.points<=0||!Enum.IsDefined(typeof(ObjectiveRule),o.rule)){error="개인 목표에 누락·중복 또는 올바르지 않은 점수가 있습니다.";return false;}
                    if(o.rule==ObjectiveRule.OtherRoleNotAccused&&(o.otherRole<0||o.otherRole>=4)){error="보호 목표의 배역이 올바르지 않습니다.";return false;}
                    if(o.rule==ObjectiveRule.OwnEvidence||o.rule==ObjectiveRule.DiscoverEvidence||o.rule==ObjectiveRule.PublicEvidence)
                    {
                        var e=FindEvidence(o.evidenceId,includeProvisionalEvidence);
                        if(e==null||o.rule==ObjectiveRule.OwnEvidence&&(!e.transferable||e.dialogueOnly)){error="개인 목표에 사용할 수 없는 증거가 연결되어 있습니다.";return false;}
                    }
                }
            }
            return true;
        }
        public string SceneFor(RoundPhase phase)=>phase==RoundPhase.Lobby || phase==RoundPhase.Background || phase==RoundPhase.CharacterSelection?lobbyScene:
            phase==RoundPhase.FinalVote || phase==RoundPhase.Reveal?resolutionScene:villageScene;
        public int Duration(RoundPhase phase) => phase switch {
            RoundPhase.RoleReading=>roleReadingSeconds, RoundPhase.Investigation1=>investigation1Seconds,
            RoundPhase.Discussion1=>discussion1Seconds, RoundPhase.SuspicionVote=>suspicionVoteSeconds,
            RoundPhase.InvestigationDiscussion2=>investigationDiscussion2Seconds, RoundPhase.FinalVote=>finalVoteSeconds, _=>0 };
    }
    [Serializable] public sealed class RoundGuidePage
    {
        public string title;
        [TextArea(6,22)] public string text;
    }
    [Serializable] public sealed class RoleDefinition
    {
        public string name;
        public GameObject playerPrefab;
        [TextArea(4,14)] public string brief;
        public DiscoveryItem[] startingEvidence=Array.Empty<DiscoveryItem>();
        public RoleObjective[] objectives=Array.Empty<RoleObjective>();
    }
    [Serializable] public sealed class EvidenceDefinition
    {
        public DiscoveryItem item;
        public bool transferable;
        public bool dialogueOnly;
        public bool provisional;
        public EvidenceAccess access=new EvidenceAccess();
    }
}
