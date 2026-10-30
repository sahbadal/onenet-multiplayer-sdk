using System;

namespace OneNet
{
    public readonly struct EventMessage
    {
        internal EventMessage(string name, int senderId, DeliveryMode delivery, ArraySegment<byte> payload)
        {
            Name = name;
            SenderId = senderId;
            Delivery = delivery;
            Payload = payload;
        }

        public string Name { get; }
        public int SenderId { get; }
        public DeliveryMode Delivery { get; }

        // Points into a shared receive buffer. Copy it if you need it after the handler returns.
        public ArraySegment<byte> Payload { get; }

        public NetReader CreateReader() => new NetReader(Payload);

        public T Read<T>() where T : INetSerializable, new()
        {
            var value = new T();
            value.Deserialize(new NetReader(Payload));
            return value;
        }

        public bool TryRead<T>(out T value) where T : INetSerializable, new()
        {
            try
            {
                value = Read<T>();
                return true;
            }
            catch (NetReadException)
            {
                value = default;
                return false;
            }
        }

        public bool TryReadText(out string text)
        {
            try
            {
                text = Payload.Count == 0 ? null : new NetReader(Payload).ReadString();
                return true;
            }
            catch (NetReadException)
            {
                text = null;
                return false;
            }
        }
    }
}
