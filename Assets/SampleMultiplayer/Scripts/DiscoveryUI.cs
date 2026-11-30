using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Mumi.SampleMultiplayer
{
    public sealed class DiscoveryUI : MonoBehaviour
    {
        public GameObject window;
        public Text prompt;
        public Text heading;
        public Text subtitle;
        public Text itemTitle;
        public Text description;
        public Image itemImage;
        public GameObject imagePlaceholder;
        public RectTransform listContent;
        public Button rowTemplate;
        public Button discoveriesTab;
        public Button playerTab;
        public Button closeButton;
        public ScrollRect detailScroll;
        public event Action CloseRequested;
        public event Action DiscoveriesRequested;
        public event Action PlayerRequested;

        private void Awake()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("UI Input", typeof(EventSystem));
                events.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
                var module = events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                module.AssignDefaultActions();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }
            // OS fallback includes Hangul; replace Text fonts in the prefab for final art.
            Font font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 20);
            if (font != null)
                foreach (var label in GetComponentsInChildren<Text>(true))
                    if (label.font == null || label.font.name == "LegacyRuntime" || label.font.name == "Arial")
                        label.font = font;
            closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
            discoveriesTab.onClick.AddListener(() => DiscoveriesRequested?.Invoke());
            playerTab.onClick.AddListener(() => PlayerRequested?.Invoke());
            rowTemplate.gameObject.SetActive(false);
            window.SetActive(false);
            SetPrompt(null);
        }

        public void SetPrompt(string value)
        {
            prompt.gameObject.SetActive(!string.IsNullOrEmpty(value));
            prompt.text = value;
        }

        public void ClearRows()
        {
            foreach (Transform child in listContent)
                if (child != rowTemplate.transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        }

        public void SetSection(bool discoveries)
        {
            SetTab(discoveriesTab, discoveries);
            SetTab(playerTab, !discoveries);
        }

        private void SetTab(Button button, bool active)
        {
            // Palette is exposed on the prefab for future art changes.
            if (active && button.targetGraphic.color != activeTabColor)
            {
                button.targetGraphic.color = activeTabColor;
                button.GetComponentInChildren<Text>().color = activeTabTextColor;
            }
            else if (!active)
            {
                button.targetGraphic.color = inactiveTabColor;
                button.GetComponentInChildren<Text>().color = inactiveTabTextColor;
            }
        }

        [Header("Tab palette")]
        public Color activeTabColor = new Color(.16f,.19f,.18f);
        public Color activeTabTextColor = new Color(.92f,.88f,.77f);
        public Color inactiveTabColor = new Color(.80f,.76f,.65f);
        public Color inactiveTabTextColor = new Color(.16f,.19f,.18f);

        public void AddRow(string title, Action selected)
        {
            var row = Instantiate(rowTemplate, listContent);
            row.gameObject.SetActive(true);
            row.GetComponentInChildren<Text>().text = title;
            row.onClick.AddListener(() => selected());
        }

        public void ShowItem(DiscoveryItem item)
        {
            itemTitle.text = item.DisplayName;
            description.text = item.Description;
            itemImage.sprite = item.Image;
            itemImage.gameObject.SetActive(item.Image != null);
            imagePlaceholder.SetActive(item.Image == null);
            Canvas.ForceUpdateCanvases();
            detailScroll.verticalNormalizedPosition = 1f;
        }

        public void ShowMessage(string title, string body)
        {
            itemTitle.text = title;
            description.text = body;
            itemImage.gameObject.SetActive(false);
            imagePlaceholder.SetActive(true);
            Canvas.ForceUpdateCanvases();
            detailScroll.verticalNormalizedPosition = 1f;
        }
    }
}
