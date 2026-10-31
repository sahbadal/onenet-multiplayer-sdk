using System;
using System.Collections.Generic;

namespace OneNet
{
    internal sealed class NetVarService : IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -450;
        public const int MaxEntriesPerMessage = 32;
        private const uint MaxEntriesAccepted = 1024;

        private static readonly ModuleLog Log = new ModuleLog("NetVar");

        private readonly Dictionary<ulong, NetVarBinding> _bindings = new Dictionary<ulong, NetVarBinding>();
        private readonly List<NetVarBinding> _dirty = new List<NetVarBinding>();
        private readonly NetWriter _valueWriter = new NetWriter(64);

        private MessageRouter _router;
        private ISession _session;

        public int Order => ModuleOrder;
        public int DirtyCount => _dirty.Count;
        public int BindingCount => _bindings.Count;

        public static ulong MakeKey(uint networkId, byte behaviourIndex, byte varIndex) =>
            ((ulong)networkId << 16) | ((ulong)behaviourIndex << 8) | varIndex;

        public void Initialize(OneNetContext context)
        {
            if (context.Services.TryGet(out _router))
                _router.Register(MessageChannel.Vars, OnMessage);

            if (context.Services.TryGet(out _session))
                _session.PlayerJoined += OnPlayerJoined;

            context.Services.Register(this);
        }

        public void Shutdown()
        {
            if (_session != null) _session.PlayerJoined -= OnPlayerJoined;
            _session = null;
            _router = null;

            foreach (var binding in _bindings.Values)
                if (binding.Var.Binding == binding) binding.Var.Binding = null;

            _bindings.Clear();
            _dirty.Clear();
        }

        public IReadOnlyList<NetVarBinding> Bind(INetworkIdentity identity, int behaviourIndex, IReadOnlyList<NetVar> vars,
            string ownerName)
        {
            var result = new List<NetVarBinding>();
            if (identity == null || vars == null || vars.Count == 0) return result;

            if (behaviourIndex > byte.MaxValue || vars.Count > byte.MaxValue + 1)
            {
                Log.Error($"'{ownerName}' has too many network behaviours or NetVars (max 256 each).");
                return result;
            }

            uint networkId = identity.NetworkId;
            for (int i = 0; i < vars.Count; i++)
            {
                var variable = vars[i];
                if (variable == null) continue;

                if (variable.Binding != null)
                {
                    Log.Warning($"A NetVar on '{ownerName}' is already bound. Each NetVar instance must belong to one behaviour.");
                    continue;
                }

                var binding = new NetVarBinding(this, identity, networkId, (byte)behaviourIndex, (byte)i, variable, ownerName);
                _bindings[binding.Key] = binding;
                variable.Binding = binding;
                result.Add(binding);
            }

            return result;
        }

        public void Unbind(IReadOnlyList<NetVarBinding> bindings)
        {
            if (bindings == null) return;

            foreach (var binding in bindings)
            {
                if (_bindings.TryGetValue(binding.Key, out var current) && current == binding)
                    _bindings.Remove(binding.Key);

                if (binding.Var.Binding == binding) binding.Var.Binding = null;
                binding.IsDirty = false;
            }

            _dirty.RemoveAll(binding => !binding.IsDirty);
        }

        public void MarkDirty(NetVarBinding binding)
        {
            if (binding.IsDirty) return;
            binding.IsDirty = true;
            _dirty.Add(binding);
        }

        public void Tick(float deltaTime)
        {
            if (_dirty.Count == 0) return;

            if (_router != null && _router.IsConnected)
                SendBatch(_dirty, MessageTarget.Others, PlayerIds.None);

            foreach (var binding in _dirty) binding.IsDirty = false;
            _dirty.Clear();
        }

        private void OnPlayerJoined(int playerId)
        {
            if (_router == null || !_router.IsConnected || playerId == _session.LocalPlayerId) return;

            var owned = new List<NetVarBinding>();
            foreach (var binding in _bindings.Values)
                if (binding.Identity.IsMine) owned.Add(binding);

            if (owned.Count > 0) SendBatch(owned, MessageTarget.Player, playerId);
        }

        private void SendBatch(List<NetVarBinding> bindings, MessageTarget target, int playerId)
        {
            for (int start = 0; start < bindings.Count; start += MaxEntriesPerMessage)
            {
                int count = Math.Min(MaxEntriesPerMessage, bindings.Count - start);
                var writer = _router.Begin(MessageChannel.Vars);
                writer.WriteUInt((uint)count);

                for (int i = start; i < start + count; i++) WriteEntry(writer, bindings[i]);

                var result = _router.Send(writer, target, playerId, DeliveryMode.Reliable);
                if (result.IsFailure) Log.Warning(result.Error.ToString());
            }
        }

        private void WriteEntry(NetWriter writer, NetVarBinding binding)
        {
            writer.WriteUInt(binding.NetworkId);
            writer.WriteByte(binding.BehaviourIndex);
            writer.WriteByte(binding.VarIndex);

            _valueWriter.Reset();
            try
            {
                binding.Var.WriteValue(_valueWriter);
            }
            catch (Exception e)
            {
                Log.Error($"Could not serialize NetVar on '{binding.Name}': {e}");
                _valueWriter.Reset();
            }

            // Length-prefixed so receivers can skip values for objects they don't have.
            writer.WriteBytes(_valueWriter.ToSegment());
        }

        private void OnMessage(int senderId, NetReader reader, DeliveryMode delivery)
        {
            uint count = reader.ReadUInt();
            if (count > MaxEntriesAccepted) throw new NetReadException($"Too many NetVar entries in one message ({count}).");

            for (int i = 0; i < count; i++)
            {
                uint networkId = reader.ReadUInt();
                byte behaviourIndex = reader.ReadByte();
                byte varIndex = reader.ReadByte();
                byte[] data = reader.ReadBytes();

                if (!_bindings.TryGetValue(MakeKey(networkId, behaviourIndex, varIndex), out var binding)) continue;
                if (binding.Identity.OwnerId != senderId) continue;

                try
                {
                    binding.Var.ReadValue(new NetReader(new ArraySegment<byte>(data)));
                }
                catch (NetReadException e)
                {
                    Log.Warning($"Could not read NetVar on '{binding.Name}': {e.Message}");
                }
            }
        }
    }
}
