using Fusion;

namespace OneNet.PhotonFusion
{
    // Static RPCs use Fusion's fast path (and real unreliable delivery) without any network object in the scene.
    public sealed class OneNetFusionRpc : SimulationBehaviour
    {
        [Rpc(Channel = RpcChannel.Reliable)]
        public static void Rpc_Reliable(NetworkRunner runner, byte[] packet, RpcInfo info = default) =>
            Route(runner, packet, info, DeliveryMode.Reliable);

        [Rpc(Channel = RpcChannel.Unreliable)]
        public static void Rpc_Unreliable(NetworkRunner runner, byte[] packet, RpcInfo info = default) =>
            Route(runner, packet, info, DeliveryMode.Unreliable);

        [Rpc(Channel = RpcChannel.Reliable)]
        public static void Rpc_ReliableTo(NetworkRunner runner, [RpcTarget] PlayerRef target, byte[] packet,
            RpcInfo info = default) =>
            Route(runner, packet, info, DeliveryMode.Reliable);

        [Rpc(Channel = RpcChannel.Unreliable)]
        public static void Rpc_UnreliableTo(NetworkRunner runner, [RpcTarget] PlayerRef target, byte[] packet,
            RpcInfo info = default) =>
            Route(runner, packet, info, DeliveryMode.Unreliable);

        private static void Route(NetworkRunner runner, byte[] packet, RpcInfo info, DeliveryMode delivery)
        {
            // Local invokes are skipped because FusionBackend already loops its own messages back.
            if (packet == null || runner == null || info.Source == runner.LocalPlayer) return;
            FusionBackend.ForRunner(runner)?.HandleRpc(info.Source.PlayerId, packet, delivery);
        }
    }
}
