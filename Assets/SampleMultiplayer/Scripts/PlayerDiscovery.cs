using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Mumi.SampleMultiplayer
{
    [RequireComponent(typeof(SampleNetworkPlayer))]
    public sealed class PlayerDiscovery : MonoBehaviour
    {
        [SerializeField] private DiscoveryUI uiPrefab;
        [SerializeField, Min(0.1f)] private float inspectDistance = 3f;
        [SerializeField] private LayerMask inspectLayers = ~0;
        [SerializeField] private string playerDisplayName = "나그네";
        private readonly DiscoveryRecord record = new DiscoveryRecord();
        private readonly Dictionary<string, DiscoveryItem> discovered = new Dictionary<string, DiscoveryItem>();
        private readonly List<DiscoveryItem> ordered = new List<DiscoveryItem>();
        private SampleNetworkPlayer player;
        private Camera view;
        private DiscoveryUI ui;
        private InspectableObject target;
        private NpcDialogueActor npcTarget;
        private DiscoveryItem journalSelection;
        public bool IsOpen => ui != null && ui.window.activeSelf;
        public int DiscoveryCount => ordered.Count;
        public InspectableObject FocusedTarget => target;
        public Camera InspectionCamera => view;

        public void Initialize()
        {
            player = GetComponent<SampleNetworkPlayer>();
            var round = RoundSession.Instance;
            if (round != null && round.View != null && round.View.slot >= 0)
            {
                int role = round.View.players[round.View.slot].role;
                if (role >= 0 && role < round.settings.roles.Length)
                    playerDisplayName = round.settings.roles[role].name;
            }
            view = GetComponentInChildren<Camera>();
            if (uiPrefab == null || !player.IsOwner) return;
            ui = Instantiate(uiPrefab, transform);
            ui.CloseRequested += Close;
            ui.DiscoveriesRequested += ShowJournal;
            ui.PlayerRequested += ShowPlayer;
        }

        public void Shutdown()
        {
            ClearFocus();
            if (ui != null) Destroy(ui.gameObject);
            target = null;
        }

        public bool HandleInput()
        {
            if (ui == null || !Application.isFocused) { ClearFocus(); return false; }
#if ENABLE_INPUT_SYSTEM
            bool tab = Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
            bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool inspect = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
            bool tab = Input.GetKeyDown(KeyCode.Tab);
            bool escape = Input.GetKeyDown(KeyCode.Escape);
            bool inspect = Input.GetKeyDown(KeyCode.E);
#endif
            if (tab && RoundSession.Instance==null) { if (IsOpen) Close(); else ShowJournal(); return true; }
            if (IsOpen && escape) { Close(); return true; }
            if (IsOpen || player.IsMenuOpen) { ClearFocus(); return false; }
            if (RoundSession.Instance != null && !RoundSession.Instance.InspectionAllowed) { ClearFocus(); return false; }
            RefreshFocus();
            var round=RoundSession.Instance;
            if(npcTarget!=null && round!=null)
            {
                ui.SetPrompt("[ E ]  "+npcTarget.dialogue.displayName+" · 대화하기");
                if(inspect){round.TalkTo(npcTarget.dialogue.npcId);ClearFocus();return true;}
                return false;
            }
            bool collect=target!=null && round!=null && (round.View?.phase==RoundPhase.InvestigationDiscussion2 || round.View?.solo==true && round.View.phase==RoundPhase.Investigation1) &&
                System.Array.Exists(round.settings.evidence,e=>e.item==target.Item && e.transferable);
            ui.SetPrompt(target == null ? null : "[ E ]  " + target.Item.DisplayName +
                (collect?" · 조사·회수하기":discovered.ContainsKey(target.Item.Id)?" · 다시 살펴보기":" · 조사하기"));
            if (inspect && target != null)
            {
                return TryInspectFocusedObject();
            }
            return false;
        }

        public bool TryInspectFocusedObject()
        {
            if (ui == null || !player.IsOwner || player.IsMenuOpen) return false;
            RefreshFocus();
            if (target == null) return false;
            var item = target.Item;
            if (RoundSession.Instance != null)
            {
                if (!RoundSession.Instance.InspectionAllowed) return false;
                RoundSession.Instance.Send(new RoundCommand { kind="discover", id=item.Id });
            }
            else if (record.Discover(item.Id)) { discovered.Add(item.Id, item); ordered.Add(item); }
            if(RoundSession.Instance!=null)RoundSession.Instance.OpenNotebook(item.Id);
            else {ShowJournal();ShowJournalItem(item);}
            RoundSession.Instance?.GetComponent<RoundSoundPlayer>()?.PlayInspection(item.Id);
            return true;
        }

        private InspectableObject FindTarget()
        {
            if (view == null) return null;
            // Sort hits and skip only this player's own colliders. The first wall blocks inspection.
            var hits = Physics.RaycastAll(view.ViewportPointToRay(new Vector3(.5f, .5f)), inspectDistance,
                inspectLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;
                var candidate = hit.collider.GetComponentInParent<InspectableObject>();
                var npc=hit.collider.GetComponentInParent<NpcDialogueActor>();
                if(npc!=null && candidate?.Item==null && npc.isActiveAndEnabled && npc.dialogue!=null && RoundSession.Instance!=null)
                {npcTarget=npc;return null;}
                // Trigger investigation zones can sit on a body; unrelated triggers don't block the ray.
                if (hit.collider.isTrigger && candidate == null) continue;
                return candidate != null && candidate.isActiveAndEnabled && candidate.Item != null && !string.IsNullOrWhiteSpace(candidate.Item.Id) &&
                    (RoundSession.Instance==null || RoundSession.Instance.CanInspectItem(candidate.Item))
                    ? candidate : null;
            }
            return null;
        }

        public void RefreshFocus()
        {
            npcTarget=null;
            target = player != null && player.IsSpawned && player.IsOwner && !player.IsMenuOpen
                ? FindTarget() : null;
        }

        public void ClearFocus()
        {
            target = null;
            npcTarget=null;
            if (ui != null) ui.SetPrompt(null);
        }

        private void OnDisable() => ClearFocus();
        private void OnApplicationFocus(bool focused) { if (!focused) ClearFocus(); }

        public void Close()
        {
            if (ui == null) return;
            ui.window.SetActive(false);
            ui.SetPrompt(null);
            player.SetMenuOpen(false);
        }

        private void Open(string subtitle)
        {
            ClearFocus();
            player.SetMenuOpen(true);
            ui.SetPrompt(null);
            ui.window.SetActive(true);
            ui.heading.text = "견문록";
            ui.subtitle.text = subtitle;
        }

        public void ShowJournal()
        {
            if (ui == null || !player.IsOwner) return;
            if(RoundSession.Instance!=null){RoundSession.Instance.OpenNotebook();return;}
            if (RoundSession.Instance != null && RoundSession.Instance.View != null)
            {
                discovered.Clear(); ordered.Clear();
                foreach (var entry in RoundSession.Instance.View.found)
                {
                    if (!entry.discovered) continue;
                    foreach (var definition in RoundSession.Instance.settings.evidence)
                        if (definition.item != null && definition.item.Id == entry.id)
                        { discovered[entry.id]=definition.item; ordered.Add(definition.item); break; }
                }
            }
            Open("발견한 물건  ·  " + ordered.Count + "건");
            ui.SetSection(true);
            ui.ClearRows();
            foreach (var item in ordered) ui.AddRow(item.DisplayName, () => ShowJournalItem(item));
            if (ordered.Count > 0) ShowJournalItem(journalSelection!=null && discovered.ContainsKey(journalSelection.Id)?journalSelection:ordered[0]);
            else ui.ShowMessage("아직 기록이 없습니다", "주변의 물건에 조준선을 맞추고 E를 눌러 살펴보세요.\n\n직접 확인한 물건만 이 견문록에 기록됩니다.");
        }

        private void ShowJournalItem(DiscoveryItem item)
        {journalSelection=item;ui.ShowItem(item);}

        public void RefreshRoundJournal()
        {
            var round=RoundSession.Instance;
            if(!IsOpen || round?.View==null)return;
            var ids=round.View.found.Where(e=>e.discovered).Select(e=>e.id).ToArray();
            if(ids.Length!=ordered.Count || ids.Any(id=>!discovered.ContainsKey(id)))ShowJournal();
        }

        private void ShowPlayer()
        {
            Open("나의 정보");
            ui.SetSection(false);
            ui.ClearRows();
            ui.AddRow(playerDisplayName, ShowPlayer);
            ui.ShowMessage(playerDisplayName, "발견한 물건  " + ordered.Count + "개\n\n이 기록은 본인이 직접 살펴본 물건만 담고 있습니다.\n\n길 위에서 보고 들은 것들을 견문록에 남깁니다.");
        }
    }
}
