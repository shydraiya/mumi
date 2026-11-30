using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class SampleNetworkSession
    {
        private const string SelectMessage = "Mumi.Character.Select.v2";
        private const string StateMessage = "Mumi.Character.State.v2";
        private const string SyncMessage = "Mumi.Character.Sync.v2";
        private readonly CharacterSelectionRoster roster = new CharacterSelectionRoster();
        private readonly HashSet<ulong> admitted = new HashSet<ulong>();
        private readonly ulong[] visibleOwners = { ulong.MaxValue, ulong.MaxValue, ulong.MaxValue };
        private CustomMessagingManager messages;
        private CharacterSelectionUI selectionUI;
        private string selectionStatus = "캐릭터를 고른 뒤 선택을 확정하세요.";
        private uint revision, receivedRevision, requestId;
        private bool snapshotReady, selectionPending;
        public bool SelectionReady => snapshotReady;
        public bool SelectionPending => selectionPending;
        public ulong CharacterOwner(int character) => character >= 0 && character < CharacterSelectionRoster.Capacity ? visibleOwners[character] : CharacterSelectionRoster.Unclaimed;
        public int LocalChoice
        {
            get
            {
                if (manager == null) return -1;
                for (int i = 0; i < visibleOwners.Length; i++) if (visibleOwners[i] == manager.LocalClientId) return i;
                return -1;
            }
        }

        private void InitializeSelection()
        {
            manager.OnServerStarted += SelectionNetworkStarted; manager.OnClientStarted += SelectionNetworkStarted;
            var ui = new GameObject("Character Selection UI", typeof(RectTransform)); ui.transform.SetParent(transform, false);
            selectionUI = ui.AddComponent<CharacterSelectionUI>(); selectionUI.Build(magistratePortrait, malePortrait, femalePortrait);
            selectionUI.ConfirmRequested += RequestCharacter; selectionUI.LeaveRequested += Disconnect;
        }

        private void SelectionNetworkStarted()
        {
            sessionStarted = true;
            if (messages == manager.CustomMessagingManager) return;
            messages = manager.CustomMessagingManager; ResetSelection();
            if (manager.IsServer)
            {
                roster.Clear(); revision = 0; admitted.Clear();
                foreach (ulong id in manager.ConnectedClientsIds) admitted.Add(id);
            }
            messages.RegisterNamedMessageHandler(SelectMessage, ReceiveSelection);
            messages.RegisterNamedMessageHandler(StateMessage, ReceiveState);
            messages.RegisterNamedMessageHandler(SyncMessage, ReceiveSync);
        }

        private void SelectionConnected(ulong id)
        {
            if (manager.IsServer) { admitted.Add(id); SendSelectionState(id); }
            if (id == manager.LocalClientId && !manager.IsServer)
                using (var writer = new FastBufferWriter(1, Allocator.Temp))
                    messages.SendNamedMessage(SyncMessage, NetworkManager.ServerClientId, writer);
        }
        private void ReceiveSync(ulong sender, FastBufferReader reader)
        { if (manager.IsServer && manager.ConnectedClients.ContainsKey(sender)) SendSelectionState(sender); }

        public void RequestCharacter(int character)
        {
            if (!manager.IsConnectedClient || !snapshotReady || selectionPending || LocalChoice >= 0) return;
            if (character < 0 || character >= CharacterSelectionRoster.Capacity || visibleOwners[character] != CharacterSelectionRoster.Unclaimed) return;
            selectionPending = true; selectionStatus = "선택을 확인하고 있습니다…"; requestId++;
            using (var writer = new FastBufferWriter(sizeof(uint)+sizeof(int), Allocator.Temp))
            {
                writer.WriteValueSafe(requestId); writer.WriteValueSafe(character);
                messages.SendNamedMessage(SelectMessage, NetworkManager.ServerClientId, writer);
            }
        }

        private void ReceiveSelection(ulong sender, FastBufferReader reader)
        {
            // Sender identity comes from Netcode, never from the request payload.
            if (!manager.IsServer || !manager.ConnectedClients.TryGetValue(sender, out var client)) return;
            if (!reader.TryBeginRead(sizeof(uint)+sizeof(int))) return;
            reader.ReadValueSafe(out uint token); reader.ReadValueSafe(out int character);
            var result = client.PlayerObject != null ? CharacterSelectionRoster.Result.AlreadySelected : roster.TryClaim(sender, character);
            if (result != CharacterSelectionRoster.Result.Accepted) { SendSelectionState(sender, token, result); return; }
            NetworkObject spawned = null;
            try
            {
                var prefab = character == 0 ? playerPrefab : character == 1 ? malePlayerPrefab : femalePlayerPrefab;
                if (prefab == null) throw new InvalidOperationException("Character prefab is missing.");
                var position = spawnOrigin + spawnRotation * new Vector3(character*2f, .1f, 0);
                spawned = manager.SpawnManager.InstantiateAndSpawn(prefab.GetComponent<NetworkObject>(), sender,
                    destroyWithScene: true, isPlayerObject: true, position: position, rotation: spawnRotation);
                if (spawned == null || !spawned.IsSpawned) throw new InvalidOperationException("Character spawn failed.");
                revision++;
            }
            catch (Exception exception)
            {
                if (spawned != null) { if (spawned.IsSpawned) spawned.Despawn(true); else Destroy(spawned.gameObject); }
                roster.Release(sender); revision++; result = CharacterSelectionRoster.Result.SpawnFailed;
                Debug.LogException(exception);
            }
            foreach (ulong id in manager.ConnectedClientsIds)
                SendSelectionState(id, id == sender ? token : 0, id == sender ? result : CharacterSelectionRoster.Result.None);
        }

        private void SendSelectionState(ulong client, uint token = 0, CharacterSelectionRoster.Result result = CharacterSelectionRoster.Result.None)
        {
            if (!manager.IsServer || messages == null) return;
            using (var writer = new FastBufferWriter(sizeof(uint)*2+sizeof(ulong)*CharacterSelectionRoster.Capacity+sizeof(byte), Allocator.Temp))
            {
                writer.WriteValueSafe(revision);
                for (int i = 0; i < CharacterSelectionRoster.Capacity; i++) writer.WriteValueSafe(roster.Owner(i));
                writer.WriteValueSafe(token); writer.WriteValueSafe((byte)result);
                messages.SendNamedMessage(StateMessage, client, writer);
            }
        }

        private void ReceiveState(ulong sender, FastBufferReader reader)
        {
            // Only the server may publish availability. Revision guards against stale snapshots.
            if (sender != NetworkManager.ServerClientId || !reader.TryBeginRead(sizeof(uint)*2+sizeof(ulong)*CharacterSelectionRoster.Capacity+sizeof(byte))) return;
            reader.ReadValueSafe(out uint version);
            var incoming = new ulong[CharacterSelectionRoster.Capacity];
            for (int i = 0; i < incoming.Length; i++) reader.ReadValueSafe(out incoming[i]);
            reader.ReadValueSafe(out uint token); reader.ReadValueSafe(out byte reply);
            if (snapshotReady && version < receivedRevision) return;
            snapshotReady = true; receivedRevision = version; Array.Copy(incoming, visibleOwners, incoming.Length);
            if (LocalChoice >= 0) { selectionPending = false; selectionStatus = "선택이 확정되었습니다. 입장 중입니다…"; }
            if (token == 0 || token != requestId) return;
            selectionPending = false;
            switch ((CharacterSelectionRoster.Result)reply)
            {
                case CharacterSelectionRoster.Result.Taken: selectionStatus = "다른 플레이어가 먼저 선택했습니다. 다른 인물을 골라주세요."; break;
                case CharacterSelectionRoster.Result.Unavailable: selectionStatus = "아직 선택할 수 없는 캐릭터입니다."; break;
                case CharacterSelectionRoster.Result.AlreadySelected: selectionStatus = "이미 캐릭터 선택을 확정했습니다."; break;
                case CharacterSelectionRoster.Result.SpawnFailed: selectionStatus = "입장하지 못했습니다. 다시 선택해주세요."; break;
            }
        }

        private void SelectionDisconnected(ulong id)
        {
            if (manager.IsServer)
            {
                admitted.Remove(id);
                if (roster.Release(id) && !manager.ShutdownInProgress)
                { revision++; foreach (ulong peer in manager.ConnectedClientsIds) if (peer != id) SendSelectionState(peer); }
            }
            if (id == manager.LocalClientId) ResetSelection();
        }
        private void ResetSelection()
        {
            for (int i = 0; i < visibleOwners.Length; i++) visibleOwners[i] = CharacterSelectionRoster.Unclaimed;
            snapshotReady = selectionPending = false; receivedRevision = requestId = 0;
            selectionStatus = "캐릭터를 고른 뒤 선택을 확정하세요.";
            if (selectionUI != null) selectionUI.ResetSelection();
        }
        private void ClearSelectionSession()
        { messages = null; admitted.Clear(); roster.Clear(); ResetSelection(); }
        private void UpdateSelection(bool hasPlayer)
        {
            bool selecting = manager.IsConnectedClient && !hasPlayer && !manager.ShutdownInProgress;
            selectionUI.Show(selecting);
            if (selecting) selectionUI.SetState(visibleOwners, manager.LocalClientId,
                snapshotReady, selectionPending || LocalChoice >= 0, snapshotReady ? selectionStatus : "선택 정보를 불러오는 중입니다…");
        }
        public void Disconnect()
        {
            status = "Session closed."; manager.Shutdown(); selectionUI.Show(false);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        private void ShutdownSelection()
        {
            manager.OnServerStarted -= SelectionNetworkStarted; manager.OnClientStarted -= SelectionNetworkStarted;
            if (messages == null || messages != manager.CustomMessagingManager) return;
            messages.UnregisterNamedMessageHandler(SelectMessage); messages.UnregisterNamedMessageHandler(StateMessage);
            messages.UnregisterNamedMessageHandler(SyncMessage);
        }
    }
}
