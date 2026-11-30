using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Mumi.SampleMultiplayer
{
    // Scene references are deliberately independent of NGO scene-object spawning.
    // This also works with SampleNetworkSession's EnableSceneManagement=false.
    public sealed class SceneDoorNetwork : MonoBehaviour
    {
        public InteractiveDoor[] doors = Array.Empty<InteractiveDoor>();
        public float interactionDistance = 3f;
        private const string Request = "Mumi.Door.Request.v1", State = "Mumi.Door.State.v1", Sync = "Mumi.Door.Sync.v1";
        private NetworkManager manager;
        private CustomMessagingManager messages;
        private InteractiveDoor focus;
        private bool ready;
        private uint layout;
        private float nextSync;
        private readonly System.Collections.Generic.Dictionary<ulong, float> lastRequest = new System.Collections.Generic.Dictionary<ulong, float>();

        private void Awake()
        {
            manager = GetComponent<NetworkManager>();
            ConfigureDoors(doors);
        }
        public void ConfigureDoors(InteractiveDoor[] targets)
        {
            doors = targets;
            layout = 2166136261;
            foreach (var d in doors)
            {
                if (d == null) continue;
                d.Initialize();
                // Stable layout check prevents applying IDs from a different scene/version.
                string key = d.name + d.transform.position.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
                foreach (char c in key) layout = unchecked((layout ^ c) * 16777619);
            }
        }
        private void Update()
        {
            if (manager == null || !manager.IsListening)
            {
                if (messages != null) Unregister();
                focus = null;
                return;
            }
            if (messages != manager.CustomMessagingManager)
            {
                messages = manager.CustomMessagingManager;
                messages.RegisterNamedMessageHandler(Request, ReceiveRequest);
                messages.RegisterNamedMessageHandler(State, ReceiveState);
                messages.RegisterNamedMessageHandler(Sync, ReceiveSync);
                ready = manager.IsServer;
                lastRequest.Clear();
                foreach (var d in doors) if (d != null) d.SetOpen(false, true);
                nextSync = 0;
            }
            // Retry the initial handshake because callbacks may precede scene initialization.
            if (!ready && manager.IsConnectedClient && Time.unscaledTime >= nextSync)
            {
                nextSync = Time.unscaledTime + 1f;
                using (var writer = new FastBufferWriter(sizeof(uint), Allocator.Temp))
                { writer.WriteValueSafe(layout); messages.SendNamedMessage(Sync, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced); }
            }
            var player = manager.LocalClient?.PlayerObject?.GetComponent<SampleNetworkPlayer>();
            focus = ready && player != null && !player.IsMenuOpen && !player.IsDiscoveryOpen && Application.isFocused &&
                (RoundSession.Instance == null || RoundSession.Instance.MovementAllowed && !RoundSession.Instance.HasOverlay)
                ? FindDoor(player.GetComponentInChildren<Camera>(), player.transform) : null;
            if (focus == null) return;
#if ENABLE_INPUT_SYSTEM
            bool pressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
            bool pressed = Input.GetKeyDown(KeyCode.E);
#endif
            if (pressed) RequestDoor(Array.IndexOf(doors, focus), !focus.IsOpen);
        }
        public InteractiveDoor FindDoor(Camera camera, Transform player)
        {
            if (camera == null) return null;
            var hits = Physics.RaycastAll(camera.ViewportPointToRay(new Vector3(.5f, .5f)), interactionDistance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(player)) continue;
                return hit.collider.GetComponentInParent<InteractiveDoor>();
            }
            return null;
        }
        public void RequestDoor(int index, bool open)
        {
            if (!ready || index < 0 || index >= doors.Length) return;
            if (manager.IsServer) { ApplyRequest(manager.LocalClientId, index, open); return; }
            using (var writer = new FastBufferWriter(sizeof(uint)+sizeof(int)+sizeof(bool), Allocator.Temp))
            {
                writer.WriteValueSafe(layout); writer.WriteValueSafe(index); writer.WriteValueSafe(open);
                messages.SendNamedMessage(Request, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }
        private void ReceiveRequest(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer || !reader.TryBeginRead(sizeof(uint)+sizeof(int)+sizeof(bool))) return;
            reader.ReadValueSafe(out uint hash); reader.ReadValueSafe(out int index); reader.ReadValueSafe(out bool open);
            if (hash == layout) ApplyRequest(sender, index, open);
        }
        private void ApplyRequest(ulong sender, int index, bool open)
        {
            if (RoundSession.Instance != null && !RoundSession.Instance.MovementAllowed) return;
            if (index < 0 || index >= doors.Length || !manager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null) return;
            var door = doors[index];
            if (door == null || !door.isActiveAndEnabled || door.interactionCollider == null) return;
            if (lastRequest.TryGetValue(sender, out float last) && Time.unscaledTime - last < .2f) return;
            var player = client.PlayerObject.transform;
            Vector3 eye = player.position + Vector3.up * 1.5f;
            Vector3 point = door.interactionCollider.ClosestPoint(eye);
            if (Vector3.Distance(eye, point) > interactionDistance + .5f) return;
            var hits = Physics.RaycastAll(eye, point-eye, Vector3.Distance(eye, point), ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (!hit.transform.IsChildOf(player) && hit.collider.GetComponentInParent<InteractiveDoor>() != door) return;
            lastRequest[sender] = Time.unscaledTime;
            door.SetOpen(open);
            if (door.pairedDoor != null) door.pairedDoor.SetOpen(open);
            foreach (ulong id in manager.ConnectedClientsIds) if (id != NetworkManager.ServerClientId) SendState(id);
        }
        private void ReceiveSync(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer || !manager.ConnectedClients.ContainsKey(sender) || !reader.TryBeginRead(sizeof(uint))) return;
            reader.ReadValueSafe(out uint hash);
            if (hash == layout) SendState(sender);
        }
        private void SendState(ulong client)
        {
            using (var writer = new FastBufferWriter(sizeof(uint)+sizeof(int)+doors.Length, Allocator.Temp))
            {
                writer.WriteValueSafe(layout); writer.WriteValueSafe(doors.Length);
                foreach (var d in doors) writer.WriteValueSafe((byte)(d != null && d.IsOpen ? 1 : 0));
                messages.SendNamedMessage(State, client, writer, NetworkDelivery.ReliableSequenced);
            }
        }
        private void ReceiveState(ulong sender, FastBufferReader reader)
        {
            if (manager.IsServer || sender != NetworkManager.ServerClientId || !reader.TryBeginRead(sizeof(uint)+sizeof(int))) return;
            reader.ReadValueSafe(out uint hash); reader.ReadValueSafe(out int count);
            if (hash != layout || count != doors.Length || !reader.TryBeginRead(count)) return;
            for (int i=0;i<count;i++) { reader.ReadValueSafe(out byte value); if (doors[i] != null) doors[i].SetOpen(value != 0, !ready); }
            ready = true;
        }
        private void OnGUI()
        {
            if (focus != null) GUI.Box(new Rect(Screen.width/2f-110, Screen.height/2f+45,220,32), focus.IsOpen ? "[ E ]  문 닫기" : "[ E ]  문 열기");
        }
        private void Unregister()
        {
            messages.UnregisterNamedMessageHandler(Request); messages.UnregisterNamedMessageHandler(State); messages.UnregisterNamedMessageHandler(Sync);
            messages = null; ready = false;
            foreach (var d in doors) if (d != null) d.SetOpen(false, true);
        }
        private void OnDestroy() { if (messages != null) Unregister(); }
    }
}
