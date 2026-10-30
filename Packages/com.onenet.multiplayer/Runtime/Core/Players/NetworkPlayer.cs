using UnityEngine;

namespace OneNet
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OneNet/Network Player")]
    public sealed class NetworkPlayer : MonoBehaviour
    {
        public PlayerInfo Info { get; internal set; }
        public int PlayerId => Info != null ? Info.Id : PlayerIds.None;
        public bool IsLocal => Info != null && Info.IsLocal;
    }
}
