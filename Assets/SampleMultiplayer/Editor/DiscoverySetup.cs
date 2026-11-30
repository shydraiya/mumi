using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

namespace Mumi.SampleMultiplayer.Editor
{
    // One-time authoring helper. Generated prefab assets are the editable source of the UI.
    public static class DiscoverySetup
    {
        private static readonly Color Ink = new Color(.16f, .19f, .18f);
        private static readonly Color Paper = new Color(.92f, .88f, .77f);
        private static readonly Color Vermilion = new Color(.49f, .20f, .16f);
        private static Font font;

        [MenuItem("Mumi/Create Discovery Assets")]
        public static void CreateAssets()
        {
            const string uiPath = "Assets/SampleMultiplayer/Prefabs/DiscoveryUI.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(uiPath) != null)
            {
                Debug.LogWarning("Discovery UI already exists. Edit its prefab directly.");
                return;
            }
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = new GameObject("DiscoveryUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(DiscoveryUI));
            try
            {
                var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 200;
                var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = .5f;
                var ui = root.GetComponent<DiscoveryUI>();
                var promptPanel = Panel("Interaction Prompt", root.transform, new Color(.08f,.10f,.09f,.85f));
                Place(promptPanel.rectTransform, new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(-220,-90), new Vector2(220,-48));
                promptPanel.raycastTarget = false;
                ui.prompt = Label("Prompt", promptPanel.transform, "[ E ]  조사하기", 18, Paper);
                Stretch(ui.prompt.rectTransform, 8); ui.prompt.alignment = TextAnchor.MiddleCenter;
                // Prompt owns its backing panel visibility as well.
                promptPanel.color = Color.clear;
                var shadow = ui.prompt.gameObject.AddComponent<Shadow>(); shadow.effectColor = Color.black; shadow.effectDistance = new Vector2(1,-1);
                var veil = Panel("Window", root.transform, new Color(.03f,.04f,.04f,.76f)); Stretch(veil.rectTransform, 0); ui.window = veil.gameObject;
                var sheet = Panel("Paper", veil.transform, Paper);
                Place(sheet.rectTransform, new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(-560,-355), new Vector2(560,355));
                var top = Panel("Ink Header", sheet.transform, Ink);
                Place(top.rectTransform, new Vector2(0,1), Vector2.one, new Vector2(0,-106), Vector2.zero);
                ui.heading = Label("Heading", top.transform, "견문록", 34, Paper);
                Place(ui.heading.rectTransform, Vector2.zero, Vector2.one, new Vector2(32,34), new Vector2(-160,-12));
                ui.subtitle = Label("Subtitle", top.transform, "발견한 물건", 15, new Color(.69f,.71f,.63f));
                Place(ui.subtitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(34,10), new Vector2(-160,-66));
                ui.closeButton = Button("Close", top.transform, "닫기  ×", Vermilion, Paper);
                Place(ui.closeButton.GetComponent<RectTransform>(), Vector2.one, Vector2.one, new Vector2(-136,-70), new Vector2(-24,-28));
                ui.discoveriesTab = Button("Discoveries Tab", sheet.transform, "발견한 물건", Ink, Paper);
                Place(ui.discoveriesTab.GetComponent<RectTransform>(), new Vector2(0,1), new Vector2(0,1), new Vector2(28,-169), new Vector2(250,-125));
                ui.playerTab = Button("Player Tab", sheet.transform, "나의 정보", new Color(.80f,.76f,.65f), Ink);
                Place(ui.playerTab.GetComponent<RectTransform>(), new Vector2(0,1), new Vector2(0,1), new Vector2(260,-169), new Vector2(452,-125));
                var divider = Panel("Vermilion Rule", sheet.transform, Vermilion);
                Place(divider.rectTransform, new Vector2(0,1), Vector2.one, new Vector2(28,-184), new Vector2(-28,-181));

                var list = Scroll("Item List", sheet.transform, out var listContent);
                Place(list.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(28,58), new Vector2(-800,-204));
                listContent.gameObject.AddComponent<VerticalLayoutGroup>().spacing = 8;
                var layout = listContent.GetComponent<VerticalLayoutGroup>(); layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandHeight = false;
                listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                ui.listContent = listContent;
                ui.rowTemplate = Button("Item Row Template", listContent, "물건 이름", new Color(.84f,.80f,.69f), Ink);
                ui.rowTemplate.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;
                ui.rowTemplate.GetComponentInChildren<Text>().fontSize = 18;

                var contentPanel = Panel("Item Detail", sheet.transform, new Color(.97f,.94f,.85f));
                Place(contentPanel.rectTransform, Vector2.zero, Vector2.one, new Vector2(340,58), new Vector2(-28,-204));
                var picture = Panel("Item Image", contentPanel.transform, Color.white);
                Place(picture.rectTransform, new Vector2(0,1), new Vector2(0,1), new Vector2(24,-204), new Vector2(204,-24));
                picture.preserveAspect = true; ui.itemImage = picture;
                var placeholder = Panel("Image Placeholder", contentPanel.transform, new Color(.85f,.82f,.72f));
                Place(placeholder.rectTransform, new Vector2(0,1), new Vector2(0,1), new Vector2(24,-204), new Vector2(204,-24));
                var placeholderText = Label("Placeholder Text", placeholder.transform, "物\n이미지 없음", 22, Ink); Stretch(placeholderText.rectTransform, 8); placeholderText.alignment = TextAnchor.MiddleCenter;
                ui.imagePlaceholder = placeholder.gameObject;
                var seal = Label("Category", contentPanel.transform, "견 문 기 록", 15, Vermilion);
                Place(seal.rectTransform, new Vector2(0,1), Vector2.one, new Vector2(228,-62), new Vector2(-24,-24));
                ui.itemTitle = Label("Item Title", contentPanel.transform, "아직 기록이 없습니다", 28, Ink);
                Place(ui.itemTitle.rectTransform, new Vector2(0,1), Vector2.one, new Vector2(228,-185), new Vector2(-24,-70));
                var detailScroll = Scroll("Description Scroll", contentPanel.transform, out var detailContent);
                Place(detailScroll.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(24,20), new Vector2(-24,-226));
                var dl = detailContent.gameObject.AddComponent<VerticalLayoutGroup>(); dl.childControlWidth = true; dl.childControlHeight = true; dl.childForceExpandHeight = false;
                detailContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                ui.description = Label("Description", detailContent, "물건을 조사하면 여기에 설명이 기록됩니다.", 20, Ink); ui.description.lineSpacing = 1.4f;
                ui.detailScroll = detailScroll;
                var footer = Label("Footer", sheet.transform, "E  조사하기     /     TAB  견문록     /     ESC  닫기", 15, new Color(.39f,.40f,.34f));
                Place(footer.rectTransform, Vector2.zero, new Vector2(1,0), new Vector2(28,12), new Vector2(-28,44)); footer.alignment = TextAnchor.MiddleRight;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, uiPath);
                var player = PrefabUtility.LoadPrefabContents("Assets/SampleMultiplayer/Prefabs/SampleNetworkPlayer.prefab");
                try
                {
                    var discovery = player.GetComponent<PlayerDiscovery>();
                    if (discovery == null) discovery = player.AddComponent<PlayerDiscovery>();
                    var so = new SerializedObject(discovery); so.FindProperty("uiPrefab").objectReferenceValue = prefab.GetComponent<DiscoveryUI>(); so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(player, "Assets/SampleMultiplayer/Prefabs/SampleNetworkPlayer.prefab");
                }
                finally { PrefabUtility.UnloadPrefabContents(player); }
                CreateExample();
                AssetDatabase.SaveAssets();
                Debug.Log("Discovery UI, player references and example inspectable prefab created.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void CreateExample()
        {
            const string textFolder = "Assets/SampleMultiplayer/ObservationTexts";
            if (!AssetDatabase.IsValidFolder(textFolder))
                AssetDatabase.CreateFolder("Assets/SampleMultiplayer", "ObservationTexts");
            var item = AssetDatabase.LoadAssetAtPath<DiscoveryItem>(textFolder + "/ExampleLetter.asset");
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<DiscoveryItem>();
                var so = new SerializedObject(item);
                so.FindProperty("itemId").stringValue = "example-joseon-letter";
                so.FindProperty("displayName").stringValue = "빛바랜 서찰";
                so.FindProperty("description").stringValue = "오랜 세월을 견딘 서찰 한 장.\n\n접힌 자국 사이로 먹빛이 희미하게 남아 있다. 누군가 급히 남긴 글귀에는 아직 전하지 못한 사연이 담긴 듯하다.\n\n이 물건을 살펴본 기록은 나의 견문록에만 남는다.";
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(item, textFolder + "/ExampleLetter.asset");
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                go.name = "Inspectable Letter (Example)"; go.transform.localScale = new Vector3(.55f,.06f,.38f);
                var inspectable = go.AddComponent<InspectableObject>();
                var target = new SerializedObject(inspectable); target.FindProperty("item").objectReferenceValue = item; target.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(go, "Assets/SampleMultiplayer/Prefabs/ExampleInspectable.prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static Image Panel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>(); image.color = color; return image;
        }
        private static Text Label(string name, Transform parent, string text, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>(); label.font = font; label.text = text; label.fontSize = size; label.color = color;
            label.raycastTarget = false; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }
        private static Button Button(string name, Transform parent, string text, Color background, Color foreground)
        {
            var panel = Panel(name, parent, background); var button = panel.gameObject.AddComponent<Button>(); button.targetGraphic = panel;
            var colors = button.colors; colors.highlightedColor = new Color(1.08f,1.05f,.96f); colors.selectedColor = new Color(.93f,.88f,.74f); button.colors = colors;
            var label = Label("Label", panel.transform, text, 18, foreground); Stretch(label.rectTransform, 8); label.alignment = TextAnchor.MiddleCenter;
            return button;
        }
        private static ScrollRect Scroll(string name, Transform parent, out RectTransform content)
        {
            var panel = Panel(name, parent, new Color(1,1,1,.015f)); var scroll = panel.gameObject.AddComponent<ScrollRect>();
            var viewport = Panel("Viewport", panel.transform, Color.white); Stretch(viewport.rectTransform, 0);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var go = new GameObject("Content", typeof(RectTransform)); go.transform.SetParent(viewport.transform, false); content = go.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0,1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f,1); content.sizeDelta = Vector2.zero;
            scroll.viewport = viewport.rectTransform; scroll.content = content; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30;
            return scroll;
        }
        private static void Stretch(RectTransform rect, float inset) => Place(rect, Vector2.zero, Vector2.one, new Vector2(inset,inset), new Vector2(-inset,-inset));
        private static void Place(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
        }
    }
}
