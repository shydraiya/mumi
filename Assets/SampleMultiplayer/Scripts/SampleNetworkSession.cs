using System;
using System.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;

namespace Mumi.SampleMultiplayer
{
    // Explicitly placed in SampleScene; no global initialization or shared gameplay dependencies.
    public sealed partial class SampleNetworkSession : MonoBehaviour
    {
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GameObject malePlayerPrefab;
        [SerializeField] private GameObject femalePlayerPrefab;
        [SerializeField] private Sprite femalePortrait;
        [SerializeField] private Sprite magistratePortrait;
        [SerializeField] private Sprite malePortrait;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private Vector3 spawnOrigin;
        [SerializeField] private Quaternion spawnRotation = Quaternion.identity;
        private NetworkManager manager;
        private UnityTransport transport;
        private string address = "127.0.0.1";
        private string port = "7777";
        private string status = "방을 만들거나 호스트의 IP로 참가하세요.";
        private bool sessionStarted;
        private int sessionSceneHandle;

        private void Awake()
        {
            sessionSceneHandle = gameObject.scene.handle;
            SceneManager.sceneUnloaded += SceneUnloaded;
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            manager.NetworkConfig.PlayerPrefab = null;
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.EnableSceneManagement = false;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientConnectedCallback += Connected;
            manager.OnClientDisconnectCallback += Disconnected;
            manager.OnTransportFailure += TransportFailed;
            InitializeSelection();
        }

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-sampleHost") >= 0) StartSession(true);
            else if (Array.IndexOf(args, "-sampleClient") >= 0) StartSession(false);
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = admitted.Contains(request.ClientNetworkId) || admitted.Count < 2;
            response.CreatePlayerObject = false;
            if (response.Approved) admitted.Add(request.ClientNetworkId);
            else response.Reason = "방이 가득 찼습니다. 현재 최대 2명까지 참가할 수 있습니다.";
            response.Pending = false;
        }

        private void Connected(ulong id)
        {
            SelectionConnected(id);
            if (id == manager.LocalClientId) status = manager.IsHost ? "방을 만들었습니다. 캐릭터를 선택하세요." : "방에 참가했습니다. 캐릭터를 선택하세요.";
        }

        private void Disconnected(ulong id)
        {
            SelectionDisconnected(id);
            if (id == manager.LocalClientId)
                status = string.IsNullOrEmpty(manager.DisconnectReason) ? "Disconnected." : manager.DisconnectReason;
        }

        private void TransportFailed() { status = "Transport failed. Check IP, port, and firewall."; }

        private void Update()
        {
            bool hasPlayer = manager.IsListening && manager.LocalClient != null && manager.LocalClient.PlayerObject != null;
            UpdateSelection(hasPlayer);
            if (previewCamera != null)
            {
                previewCamera.enabled = !hasPlayer;
                var listener = previewCamera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = !hasPlayer;
            }
            if (sessionStarted && !manager.IsListening && !manager.ShutdownInProgress)
            {
                sessionStarted = false;
                ClearSelectionSession();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public bool StartSession(bool host)
        {
            if (manager.IsListening || manager.ShutdownInProgress) return false;
            if (playerPrefab == null || malePlayerPrefab == null || femalePlayerPrefab == null) { status = "캐릭터 프리팹 설정이 필요합니다."; return false; }
            if (!ushort.TryParse(port, out ushort number) || number == 0)
            { status = "1~65535 사이의 포트를 입력해주세요."; return false; }
            if (!IPAddress.TryParse(address.Trim(), out _))
            { status = "올바른 IP 주소를 입력해주세요."; return false; }
            try
            {
                ClearSelectionSession();
                transport.SetConnectionData(address.Trim(), number, "0.0.0.0");
                bool started = host ? manager.StartHost() : manager.StartClient();
                sessionStarted = started;
                status = started ? (host ? "방을 만들었습니다." : "방에 연결하고 있습니다…") : "네트워크 연결을 시작하지 못했습니다.";
                return started;
            }
            catch (Exception exception)
            {
                status = exception.Message;
                manager.Shutdown();
                return false;
            }
        }

        private void OnGUI()
        {
            if (manager == null) return;
            if (manager.IsConnectedClient && manager.LocalClient?.PlayerObject == null) return;
            var localPlayer = manager.LocalClient?.PlayerObject?.GetComponent<SampleNetworkPlayer>();
            if (localPlayer != null && localPlayer.IsDiscoveryOpen) return;
            if (manager.IsListening && manager.IsConnectedClient && localPlayer != null && !localPlayer.IsMenuOpen)
            {
                GUI.Label(new Rect(16, 16, 800, 30), "WASD Move | Shift Run | Space Jump | E Inspect | Tab Journal | R Reset | Esc Menu");
                return;
            }
            var previousFont = GUI.skin.font;
            if (selectionUI != null) GUI.skin.font = selectionUI.Font;
            GUILayout.BeginArea(new Rect(16, 16, 400, 330), GUI.skin.box);
            GUILayout.Label("사건의 밤 · 최대 2명");
            GUILayout.Label(status);
            if (!manager.IsListening && !manager.ShutdownInProgress)
            {
                GUILayout.Label("호스트 IP (같은 PC: 127.0.0.1)");
                address = GUILayout.TextField(address, 64);
                GUILayout.Label("포트");
                port = GUILayout.TextField(port, 5);
                if (GUILayout.Button("방 만들기")) StartSession(true);
                if (GUILayout.Button("방 참가하기")) StartSession(false);
            }
            else
            {
                GUILayout.Label(manager.IsHost ? "호스트" : "참가자");
                if (manager.IsServer) GUILayout.Label("참가 인원: " + manager.ConnectedClientsIds.Count + "/2");
                GUILayout.Label("Esc: 메뉴 열기 / 닫기");
                if (localPlayer != null && GUILayout.Button("계속하기")) localPlayer.SetMenuOpen(false);
                if (GUILayout.Button("방 나가기"))
                {
                    Disconnect();
                }
            }
            GUILayout.EndArea();
            GUI.skin.font = previousFont;
        }

        private void SceneUnloaded(Scene scene)
        {
            if (scene.handle != sessionSceneHandle) return;
            if (manager != null && manager.IsListening) manager.Shutdown();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= SceneUnloaded;
            if (manager == null) return;
            ShutdownSelection();
            manager.OnClientConnectedCallback -= Connected;
            manager.OnClientDisconnectCallback -= Disconnected;
            if (transport != null) manager.OnTransportFailure -= TransportFailed;
            if (manager.IsListening) manager.Shutdown();
        }
    }
}



