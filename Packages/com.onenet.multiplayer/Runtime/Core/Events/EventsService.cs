using System;
using System.Collections.Generic;

namespace OneNet
{
    internal sealed class EventsService : IEvents, IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -700;
        public const int MaxNameLength = 64;

        private const int LocalSenderKey = int.MinValue;
        private static readonly ModuleLog Log = new ModuleLog("Events");

        private readonly Dictionary<string, List<Action<EventMessage>>> _handlers =
            new Dictionary<string, List<Action<EventMessage>>>(StringComparer.Ordinal);

        private MessageRouter _router;
        private EventOptions _options;
        private RateLimiter _outgoing;
        private RateLimiter _incoming;
        private Func<EventMessage, bool> _filter;
        private float _clock;

        public int Order => ModuleOrder;

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Events;
            _outgoing = new RateLimiter(() => _options.MaxEventsPerSecond);
            _incoming = new RateLimiter(() => _options.MaxEventsPerSecond);

            if (context.Services.TryGet(out _router))
                _router.Register(MessageChannel.Events, OnMessage);

            context.Services.Register<IEvents>(this);
        }

        public void Shutdown()
        {
            _handlers.Clear();
            _filter = null;
            _router = null;
            _outgoing?.Clear();
            _incoming?.Clear();
            _clock = 0f;
        }

        public void Tick(float deltaTime) => _clock += deltaTime;

        public Result Send(string eventName, EventTarget target = default, DeliveryMode delivery = DeliveryMode.Reliable)
        {
            if (!TryBegin(eventName, target, out var writer, out var error)) return Report(error);
            return Finish(eventName, writer, writer.Length, target, delivery);
        }

        public Result Send(string eventName, string text, EventTarget target = default,
            DeliveryMode delivery = DeliveryMode.Reliable)
        {
            if (!TryBegin(eventName, target, out var writer, out var error)) return Report(error);

            int payloadStart = writer.Length;
            writer.WriteString(text);
            return Finish(eventName, writer, payloadStart, target, delivery);
        }

        public Result Send<T>(string eventName, T payload, EventTarget target = default,
            DeliveryMode delivery = DeliveryMode.Reliable) where T : INetSerializable
        {
            if (payload == null) return Report(OneNetErrors.Core.InvalidArgument.With("Payload is null."));
            if (!TryBegin(eventName, target, out var writer, out var error)) return Report(error);

            int payloadStart = writer.Length;
            try
            {
                payload.Serialize(writer);
            }
            catch (Exception e)
            {
                return Report(OneNetErrors.Core.InvalidArgument.With($"{typeof(T).Name}.Serialize threw: {e.Message}"));
            }

            return Finish(eventName, writer, payloadStart, target, delivery);
        }

        public Result SendRaw(string eventName, ArraySegment<byte> payload, EventTarget target = default,
            DeliveryMode delivery = DeliveryMode.Reliable)
        {
            if (!TryBegin(eventName, target, out var writer, out var error)) return Report(error);

            int payloadStart = writer.Length;
            writer.WriteRaw(payload);
            return Finish(eventName, writer, payloadStart, target, delivery);
        }

        public IDisposable On(string eventName, Action<EventMessage> handler)
        {
            if (string.IsNullOrEmpty(eventName)) throw new ArgumentException("Event name is empty.", nameof(eventName));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            if (!_handlers.TryGetValue(eventName, out var list))
            {
                list = new List<Action<EventMessage>>();
                _handlers.Add(eventName, list);
            }

            list.Add(handler);
            return new Subscription(this, eventName, handler);
        }

        public IDisposable On<T>(string eventName, Action<int, T> handler) where T : INetSerializable, new()
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            return On(eventName, message =>
            {
                if (message.TryRead<T>(out var value)) handler(message.SenderId, value);
                else Log.Warning($"Could not read '{eventName}' as {typeof(T).Name} from player {message.SenderId}.");
            });
        }

        public IDisposable OnText(string eventName, Action<int, string> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            return On(eventName, message =>
            {
                if (message.TryReadText(out var text)) handler(message.SenderId, text);
                else Log.Warning($"Could not read '{eventName}' as text from player {message.SenderId}.");
            });
        }

        public void SetFilter(Func<EventMessage, bool> filter) => _filter = filter;

        private bool TryBegin(string eventName, EventTarget target, out NetWriter writer, out OneNetError error)
        {
            writer = null;
            error = OneNetError.None;

            if (string.IsNullOrEmpty(eventName))
                error = OneNetErrors.Rpc.EmptyEventName;
            else if (eventName.Length > MaxNameLength)
                error = OneNetErrors.Core.InvalidArgument.With($"Event name is longer than {MaxNameLength} characters.");
            else if (_router == null || !_router.HasBackend)
                error = OneNetErrors.Core.NoBackend;
            else if (!_router.IsConnected)
                error = OneNetErrors.Rpc.NotAvailable;
            else if (target.Kind == MessageTarget.Player && target.PlayerId == PlayerIds.None)
                error = OneNetErrors.Core.InvalidArgument.With("EventTarget.Player needs a player id.");
            else if (!_outgoing.TryAcquire(LocalSenderKey, _clock))
                error = OneNetErrors.Rpc.RateLimited;

            if (!error.IsNone) return false;

            writer = _router.Begin(MessageChannel.Events);
            writer.WriteString(eventName);
            return true;
        }

        private Result Finish(string eventName, NetWriter writer, int payloadStart, EventTarget target, DeliveryMode delivery)
        {
            int payloadSize = writer.Length - payloadStart;
            if (payloadSize > _options.MaxPayloadBytes)
            {
                return Report(OneNetErrors.Rpc.PayloadTooLarge.With(
                    $"'{eventName}' is {payloadSize} bytes, limit is {_options.MaxPayloadBytes}."));
            }

            var result = _router.Send(writer, target.Kind, target.PlayerId, delivery);
            if (result.IsFailure) return Report(result.Error);

            if (Log.IsEnabled(LogLevel.Verbose))
                Log.Verbose($"Sent '{eventName}' ({payloadSize} bytes) to {target}");

            return result;
        }

        private void OnMessage(int senderId, NetReader reader, DeliveryMode delivery)
        {
            string eventName = reader.ReadString();
            if (string.IsNullOrEmpty(eventName)) return;

            var payload = reader.ReadRemaining();
            if (payload.Count > _options.MaxPayloadBytes)
            {
                Log.Warning($"Dropped '{eventName}' from player {senderId}: payload too large.");
                return;
            }

            if (!_incoming.TryAcquire(senderId, _clock))
            {
                Log.Verbose($"Dropped '{eventName}' from player {senderId}: rate limited.");
                return;
            }

            var message = new EventMessage(eventName, senderId, delivery, payload);
            if (!PassesFilter(message)) return;

            if (!_handlers.TryGetValue(eventName, out var handlers) || handlers.Count == 0)
            {
                Log.Verbose($"No handler for '{eventName}'.");
                return;
            }

            // Snapshot so handlers can subscribe or unsubscribe while we dispatch.
            foreach (var handler in handlers.ToArray())
            {
                try
                {
                    handler(message);
                }
                catch (Exception e)
                {
                    Log.Error($"Handler for '{eventName}' threw: {e}");
                }
            }
        }

        private bool PassesFilter(EventMessage message)
        {
            if (_filter == null) return true;
            try
            {
                return _filter(message);
            }
            catch (Exception e)
            {
                Log.Error($"Event filter threw, dropping '{message.Name}': {e}");
                return false;
            }
        }

        private static Result Report(OneNetError error)
        {
            if (error == OneNetErrors.Rpc.RateLimited) Log.Verbose(error.ToString());
            else Log.Warning(error.ToString());
            return Result.Fail(error);
        }

        private void Remove(string eventName, Action<EventMessage> handler)
        {
            if (!_handlers.TryGetValue(eventName, out var list)) return;
            list.Remove(handler);
            if (list.Count == 0) _handlers.Remove(eventName);
        }

        private sealed class Subscription : IDisposable
        {
            private EventsService _owner;
            private readonly string _eventName;
            private readonly Action<EventMessage> _handler;

            public Subscription(EventsService owner, string eventName, Action<EventMessage> handler)
            {
                _owner = owner;
                _eventName = eventName;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_owner == null) return;
                _owner.Remove(_eventName, _handler);
                _owner = null;
            }
        }
    }
}
