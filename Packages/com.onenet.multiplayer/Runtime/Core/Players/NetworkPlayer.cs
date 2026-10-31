using UnityEngine;

namespace OneNet
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OneNet/Network Player")]
    public sealed class NetworkPlayer : MonoBehaviour, INetworkIdentity
    {
        // Player avatars use the top bit so their ids never collide with spawned network objects.
        public const uint PlayerIdFlag = 0x80000000;

        public PlayerInfo Info { get; internal set; }
        public int PlayerId => Info != null ? Info.Id : PlayerIds.None;
        public bool IsLocal => Info != null && Info.IsLocal;

        public uint NetworkId => Info != null ? PlayerIdFlag | (uint)Info.Id : 0;
        public int OwnerId => PlayerId;
        public bool IsMine => IsLocal;
        public bool IsSpawned => Info != null;
    }
}
