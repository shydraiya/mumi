using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed class CharacterSelectionUI : MonoBehaviour
    {
        public event Action<int> ConfirmRequested;
        public event Action LeaveRequested;
        public Font Font { get; private set; }
        private readonly Button[] cards = new Button[4];
        private readonly Text[] states = new Text[4];
        private readonly Image[] borders = new Image[4];
        private readonly ulong[] owners = { ulong.MaxValue, ulong.MaxValue, ulong.MaxValue };
        private Text feedback;
        private Button confirm;
        private int selected = -1;
        private bool ready, pending;
        private ulong localId;
        private static readonly Color Ink = new Color(.12f, .16f, .17f);
        private static readonly Color Paper = new Color(.91f, .87f, .77f);
        private static readonly Color Accent = new Color(.53f, .23f, .18f);

        public void Build(Sprite magistrate, Sprite male, Sprite female)
        {
            gameObject.layer = 5;
            Font = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 24);
            if (Font == null) Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var backdrop = Panel("Backdrop", transform, new Color(.025f, .04f, .055f, .97f));
            Place(backdrop.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var sheet = Panel("Character Selection", transform, Paper);
            Place(sheet.rectTransform, new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(-710,-375), new Vector2(710,375));
            var heading = Label("Heading", sheet.transform, "사건 속 인물을 선택하세요", 36, Ink);
            Place(heading.rectTransform, new Vector2(0,1), Vector2.one, new Vector2(48,-85), new Vector2(-48,-28));
            var subtitle = Label("Subtitle", sheet.transform, "한 인물은 한 사람만 선택할 수 있습니다. 확정하면 해당 인물로 입장합니다.", 19, Ink);
            Place(subtitle.rectTransform, new Vector2(0,1), Vector2.one, new Vector2(50,-125), new Vector2(-48,-88));
            var names = new[] { "양반", "남성 B", "여성 A", "기생" };
            var summaries = new[] { "도포와 갓을 갖춘 남성", "마을에 정착한 남성", "한복을 입은 여성", "준비 중" };
            var portraits = new[] { magistrate, male, female };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var card = Panel("Character " + i, sheet.transform, new Color(.96f,.93f,.85f));
                Place(card.rectTransform, new Vector2(0,1), new Vector2(0,1), new Vector2(48+i*337,-573), new Vector2(361+i*337,-151));
                borders[i] = card;
                var button = card.gameObject.AddComponent<Button>(); button.targetGraphic = card; cards[i] = button;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => { if (index < CharacterSelectionRoster.Capacity && cards[index].interactable) { selected = index; RefreshCards(); } });
                var picture = Panel("Portrait", card.transform, new Color(.20f,.25f,.27f));
                Place(picture.rectTransform, Vector2.zero, Vector2.one, new Vector2(8,117), new Vector2(-8,-8));
                if (i < CharacterSelectionRoster.Capacity && portraits[i] != null) { picture.sprite = portraits[i]; picture.color = Color.white; picture.preserveAspect = true; }
                else
                {
                    var placeholder = Label("Coming Soon", picture.transform, i >= CharacterSelectionRoster.Capacity ? "준비 중" : "인물", 30, new Color(.72f,.72f,.66f));
                    Place(placeholder.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); placeholder.alignment = TextAnchor.MiddleCenter;
                }
                var title = Label("Name", card.transform, names[i], 27, Ink);
                Place(title.rectTransform, Vector2.zero, new Vector2(1,0), new Vector2(18,72), new Vector2(-18,111));
                var summary = Label("Summary", card.transform, summaries[i], 16, Ink);
                Place(summary.rectTransform, Vector2.zero, new Vector2(1,0), new Vector2(18,42), new Vector2(-18,73));
                states[i] = Label("State", card.transform, "", 17, Accent);
                Place(states[i].rectTransform, Vector2.zero, new Vector2(1,0), new Vector2(18,10), new Vector2(-18,42));
                if (i >= CharacterSelectionRoster.Capacity)
                {
                    picture.color = new Color(.15f,.18f,.19f); title.color = new Color(.5f,.5f,.46f);
                }
            }
            feedback = Label("Feedback", sheet.transform, "선택 정보를 불러오는 중입니다…", 20, Ink);
            Place(feedback.rectTransform, Vector2.zero, new Vector2(1,0), new Vector2(50,111), new Vector2(-50,165));
            confirm = MakeButton("Confirm", sheet.transform, "선택 확정", Accent, Paper);
            Place(confirm.GetComponent<RectTransform>(), new Vector2(1,0), new Vector2(1,0), new Vector2(-328,32), new Vector2(-48,94));
            confirm.onClick.AddListener(() => { if (selected >= 0 && confirm.interactable) ConfirmRequested?.Invoke(selected); });
            var leave = MakeButton("Leave", sheet.transform, "방 나가기", Ink, Paper);
            Place(leave.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero, new Vector2(48,32), new Vector2(246,94));
            leave.onClick.AddListener(() => LeaveRequested?.Invoke());
            RefreshCards();
            gameObject.SetActive(false);
        }

        public void Show(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (!visible) return;
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("Selection Input", typeof(EventSystem)); events.transform.SetParent(transform.parent, false);
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        public void SetState(ulong[] availability, ulong local, bool synchronized, bool waiting, string message)
        {
            Array.Copy(availability, owners, owners.Length); localId = local; ready = synchronized; pending = waiting;
            if (selected >= 0 && owners[selected] != CharacterSelectionRoster.Unclaimed) selected = -1;
            feedback.text = message;
            RefreshCards();
        }

        public void ResetSelection() { selected = -1; ready = false; pending = false; }

        private void RefreshCards()
        {
            for (int i = 0; i < 4; i++)
            {
                bool occupied = i < CharacterSelectionRoster.Capacity && owners[i] != CharacterSelectionRoster.Unclaimed;
                cards[i].interactable = ready && !pending && i < CharacterSelectionRoster.Capacity && !occupied;
                borders[i].color = selected == i ? new Color(.79f,.68f,.51f) : occupied || i >= CharacterSelectionRoster.Capacity ? new Color(.72f,.71f,.66f) : new Color(.96f,.93f,.85f);
                states[i].text = i >= CharacterSelectionRoster.Capacity ? "선택 불가 · 준비 중" : occupied ? owners[i] == localId ? "내 캐릭터 · 입장 중" : "다른 플레이어가 선택함" : selected == i ? "선택됨 · 아래에서 확정하세요" : ready ? "선택 가능" : "정보 확인 중";
            }
            confirm.interactable = ready && !pending && selected >= 0 && owners[selected] == CharacterSelectionRoster.Unclaimed;
        }

        private Image Panel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var image = go.GetComponent<Image>(); image.color = color; return image;
        }
        private Text Label(string name, Transform parent, string value, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var text = go.GetComponent<Text>(); text.font = Font; text.text = value; text.fontSize = size; text.color = color;
            text.raycastTarget = false; text.alignment = TextAnchor.MiddleLeft; return text;
        }
        private Button MakeButton(string name, Transform parent, string title, Color color, Color textColor)
        {
            var image = Panel(name, parent, color); var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var text = Label("Label", image.transform, title, 22, textColor); text.alignment = TextAnchor.MiddleCenter;
            Place(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); return button;
        }
        private static void Place(RectTransform rect, Vector2 min, Vector2 max, Vector2 low, Vector2 high)
        { rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = low; rect.offsetMax = high; }
    }
}
