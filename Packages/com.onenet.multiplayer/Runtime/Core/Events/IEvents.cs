using System;

namespace OneNet
{
    public interface IEvents
    {
        Result Send(string eventName, EventTarget target = default, DeliveryMode delivery = DeliveryMode.Reliable);

        Result Send(string eventName, string text, EventTarget target = default,
            DeliveryMode delivery = DeliveryMode.Reliable);

        Result Send<T>(string eventName, T payload, EventTarget target = default,
            DeliveryMode delivery = DeliveryMode.Reliable) where T : INetSerializable;

        Result SendRaw(string eventName, ArraySegment<byte> payload, EventTarget target = default,
            DeliveryMode delivery = DeliveryMode.Reliable);

        IDisposable On(string eventName, Action<EventMessage> handler);
        IDisposable On<T>(string eventName, Action<int, T> handler) where T : INetSerializable, new();
        IDisposable OnText(string eventName, Action<int, string> handler);

        void SetFilter(Func<EventMessage, bool> filter);
    }
}
