using System;
using UnityEngine;

namespace OneNet
{
    public abstract class NetBehaviour : MonoBehaviour
    {
        private static readonly ModuleLog Log = new ModuleLog("NetBehaviour");

        private INetworkIdentity _identity;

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

        internal void InvokeSpawned()
        {
            if (IsNetworkSpawned) return;
            IsNetworkSpawned = true;
            _identity = null;
            Guard(OnNetworkSpawned, nameof(OnNetworkSpawned));
        }

        internal void InvokeDespawned()
        {
            if (!IsNetworkSpawned) return;
            IsNetworkSpawned = false;
            Guard(OnNetworkDespawned, nameof(OnNetworkDespawned));
        }

        internal void InvokeOwnerChanged(int previousOwner, int newOwner) =>
            Guard(() => OnOwnerChanged(previousOwner, newOwner), nameof(OnOwnerChanged));

        private void Guard(Action callback, string name)
        {
            try
            {
                callback();
            }
            catch (Exception e)
            {
                Log.Error($"{GetType().Name}.{name} threw: {e}");
            }
        }
    }
}
