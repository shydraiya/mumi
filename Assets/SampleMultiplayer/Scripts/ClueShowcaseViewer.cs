using UnityEngine;
using UnityEngine.InputSystem;

namespace Mumi.SampleMultiplayer
{
    /// <summary>Standalone asset review controls. Does not change the multiplayer scene.</summary>
    public sealed class ClueShowcaseViewer : MonoBehaviour
    {
        public DiscoveryItem[] catalog;
        public Transform[] displayTargets;
        public float moveSpeed = 4f;
        private DiscoveryItem selected;
        private Font font;
        private Vector2 scroll;
        private Vector2 catalogScroll;
        private float yaw;
        private float pitch;
        private bool showCatalog = true;
        private GUIStyle body, heading, button;
        private Camera viewCamera;

        public void ShowItem(DiscoveryItem item)
        {
            selected = item;
            scroll = Vector2.zero;
        }

        private void Awake()
        {
            viewCamera = GetComponent<Camera>();
            yaw = transform.eulerAngles.y;
            pitch = transform.eulerAngles.x;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 18);
        }

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null) return;
            if (keys.tabKey.wasPressedThisFrame) showCatalog = !showCatalog;
            if (keys.escapeKey.wasPressedThisFrame) selected = null;
            if (mouse.rightButton.isPressed && selected == null)
            {
                var delta = mouse.delta.ReadValue();
                yaw += delta.x * .15f;
                pitch = Mathf.Clamp(pitch - delta.y * .15f, -85, 85);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
                var direction = Vector3.zero;
                if (keys.wKey.isPressed) direction += transform.forward;
                if (keys.sKey.isPressed) direction -= transform.forward;
                if (keys.dKey.isPressed) direction += transform.right;
                if (keys.aKey.isPressed) direction -= transform.right;
                if (keys.eKey.isPressed) direction += Vector3.up;
                if (keys.qKey.isPressed) direction -= Vector3.up;
                transform.position += direction * moveSpeed * (keys.leftShiftKey.isPressed ? 2 : 1) * Time.deltaTime;
            }
            else if (keys.eKey.wasPressedThisFrame && selected == null)
            {
                var ray = viewCamera.ViewportPointToRay(new Vector3(.5f, .5f));
                if (Physics.Raycast(ray, out var hit, 5f, ~0, QueryTriggerInteraction.Collide))
                {
                    var item = hit.collider.GetComponentInParent<InspectableObject>();
                    if (item != null) ShowItem(item.Item);
                }
            }
        }

        private void OnGUI()
        {
            if (body == null)
            {
                body = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, wordWrap = true };
                heading = new GUIStyle(body) { fontSize = 23, fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            }
            float scale = Mathf.Max(.65f, Screen.height / 1000f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float w = Screen.width / scale, h = Screen.height / scale;
            GUI.Box(new Rect(12, 12, 720, 55), "");
            GUI.Label(new Rect(25, 23, 695, 34), "단서 소품 검수 · 우클릭 + WASD 이동 · Q/E 높이 · E 조사 · Tab 목록", body);
            if (showCatalog)
            {
                GUILayout.BeginArea(new Rect(12, 80, 310, h - 100), GUI.skin.box);
                GUILayout.Label("단서 목록", heading);
                catalogScroll = GUILayout.BeginScrollView(catalogScroll);
                if (catalog != null) for (int i = 0; i < catalog.Length; i++)
                {
                    var item = catalog[i];
                    if (item == null) continue;
                    if (GUILayout.Button(item.Id + "  " + item.DisplayName, button, GUILayout.MinHeight(43)))
                    { ShowItem(item); }
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            if (selected != null)
            {
                float panelWidth = Mathf.Min(760, w - 360);
                GUILayout.BeginArea(new Rect(w - panelWidth - 20, 80, panelWidth, h - 100), GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUILayout.Label(selected.DisplayName, heading);
                if (GUILayout.Button("닫기", button, GUILayout.Width(70), GUILayout.Height(35))) selected = null;
                GUILayout.EndHorizontal();
                if (selected != null)
                {
                    scroll = GUILayout.BeginScrollView(scroll);
                    if (selected.Image != null)
                    {
                        var rect = GUILayoutUtility.GetRect(panelWidth - 50, 390);
                        var sprite = selected.Image;
                        // Evidence sprites use a single full texture, so no atlas UV conversion is needed.
                        GUI.DrawTexture(rect, sprite.texture, ScaleMode.ScaleToFit, true);
                    }
                    GUILayout.Label(selected.Description, body);
                    GUILayout.EndScrollView();
                }
                GUILayout.EndArea();
            }
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
        }
    }
}
