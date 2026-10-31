using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneNet
{
    public abstract class NetBehaviour : MonoBehaviour
    {
        private static readonly ModuleLog Log = new ModuleLog("NetBehaviour");

        private INetworkIdentity _identity;
        private NetVarService _varService;
        private IReadOnlyList<NetVarBinding> _varBindings;

        public INetworkIdentity Identity
        {
            get
            {
                if (_identity == null) _identity = GetComponentInParent<INetworkIdentity>();
                return _identity;
            }
        }

        public bool IsMine => Identity != null && Identity.IsMine;
        public int OwnerId => Identity != null ? Identity.OwnerId : PlayerIds.None;
        public bool IsNetworkSpawned { get; private set; }

        protected virtual void OnNetworkSpawned() { }
        protected virtual void OnNetworkDespawned() { }
        protected virtual void OnOwnerChanged(int previousOwner, int newOwner) { }

        internal void InvokeSpawned(int behaviourIndex)
        {
            if (IsNetworkSpawned) return;
            IsNetworkSpawned = true;
            _identity = null;

            // Bound before OnNetworkSpawned so user code there can already set NetVars.
            BindVars(behaviourIndex);
            Guard(OnNetworkSpawned, nameof(OnNetworkSpawned));
        }

        internal void InvokeDespawned()
        {
            if (!IsNetworkSpawned) return;
            IsNetworkSpawned = false;

            Guard(OnNetworkDespawned, nameof(OnNetworkDespawned));
            _varService?.Unbind(_varBindings);
            _varService = null;
            _varBindings = null;
        }

        internal void InvokeOwnerChanged(int previousOwner, int newOwner) =>
            Guard(() => OnOwnerChanged(previousOwner, newOwner), nameof(OnOwnerChanged));

        private void BindVars(int behaviourIndex)
        {
            if (Identity == null || !Multiplayer.TryGetService(out NetVarService service)) return;

            var vars = NetVarReflection.Collect(this);
            if (vars.Count == 0) return;

            _varService = service;
            _varBindings = service.Bind(Identity, behaviourIndex, vars, name);
        }

        private void Guard(Action callback, string callbackName)
        {
            try
            {
                callback();
            }
            catch (Exception e)
            {
                Log.Error($"{GetType().Name}.{callbackName} threw: {e}");
            }
        }
    }
}
