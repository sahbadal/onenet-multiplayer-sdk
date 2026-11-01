using System;
using System.Collections.Generic;

namespace OneNet
{
    internal sealed class MessageRouter : IOneNetModule
    {
        public const int ModuleOrder = -850;

        private static readonly ModuleLog Log = new ModuleLog("Messaging");

        private readonly Dictionary<byte, Action<int, NetReader, DeliveryMode>> _handlers =
            new Dictionary<byte, Action<int, NetReader, DeliveryMode>>();

        private readonly NetWriter _writer = new NetWriter(1024);
        private readonly NetReader _reader = new NetReader();
        private INetworkBackend _backend;

        public int Order => ModuleOrder;
        public bool HasBackend => _backend != null;
        public bool IsConnected => _backend != null && _backend.IsConnected;
        public NetworkStats Stats { get; } = new NetworkStats();

        public void Initialize(OneNetContext context)
        {
            if (context.Services.TryGet(out _backend))
                _backend.MessageReceived += OnMessage;

            context.Services.Register(this);
        }

        public void Shutdown()
        {
            if (_backend != null) _backend.MessageReceived -= OnMessage;
            _backend = null;
            _handlers.Clear();
        }

        public void Register(MessageChannel channel, Action<int, NetReader, DeliveryMode> handler) =>
            _handlers[(byte)channel] = handler ?? throw new ArgumentNullException(nameof(handler));

        public NetWriter Begin(MessageChannel channel)
        {
            _writer.Reset();
            _writer.WriteByte((byte)channel);
            return _writer;
        }

        public Result Send(NetWriter writer, MessageTarget target, int playerId, DeliveryMode delivery)
        {
            if (_backend == null) return OneNetErrors.Core.NoBackend;
            if (!_backend.IsConnected) return OneNetErrors.Rpc.NotAvailable;

            _backend.Send(target, playerId, writer.ToSegment(), delivery);
            Stats.RecordSent(writer.Length);
            return Result.Ok();
        }

        private void OnMessage(int senderId, ArraySegment<byte> data, DeliveryMode delivery)
        {
            if (data.Count == 0) return;
            Stats.RecordReceived(data.Count);
            _reader.Reset(data);

            try
            {
                byte channel = _reader.ReadByte();
                if (_handlers.TryGetValue(channel, out var handler)) handler(senderId, _reader, delivery);
                else Log.Verbose($"No handler for channel {channel}.");
            }
            catch (NetReadException e)
            {
                Log.Warning($"Malformed message from player {senderId}: {e.Message}");
            }
            catch (Exception e)
            {
                Log.Error($"Message handler failed: {e}");
            }
        }
    }
}
