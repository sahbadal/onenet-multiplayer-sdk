using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;

namespace OneNet.PhotonFusion
{
    internal sealed class FusionCallbacks : INetworkRunnerCallbacks
    {
        private static readonly ModuleLog Log = new ModuleLog("Fusion");

        private readonly FusionBackend _backend;

        public FusionCallbacks(FusionBackend backend)
        {
            _backend = backend;
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) =>
            Guard(() => _backend.HandlePlayerJoined(runner, player));

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) =>
            Guard(() => _backend.HandlePlayerLeft(runner, player));

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) =>
            Guard(() => _backend.HandleShutdown(runner, shutdownReason));

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) =>
            Guard(() => _backend.HandleSessionList(runner, sessionList));

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) =>
            Log.Warning($"Disconnected from server: {reason}");

        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
        {
            // Spans can't be captured by a lambda, so this callback is guarded inline.
            try
            {
                _backend.HandleData(runner, player, key, data);
            }
            catch (Exception e)
            {
                Log.Error($"Callback failed: {e}");
            }
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) =>
            Log.Warning($"Connect failed: {reason}");

        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        // Still required by INetworkRunnerCallbacks even though Fusion marks the type obsolete.
#pragma warning disable CS0618
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }

        // Exceptions must never escape into Fusion's update loop.
        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Error($"Callback failed: {e}");
            }
        }
    }
}
