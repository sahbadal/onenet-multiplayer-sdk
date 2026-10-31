namespace OneNet
{
    internal sealed class NetVarBinding
    {
        private readonly NetVarService _service;

        public NetVarBinding(NetVarService service, INetworkIdentity identity, uint networkId, byte behaviourIndex,
            byte varIndex, NetVar variable, string name)
        {
            _service = service;
            Identity = identity;
            NetworkId = networkId;
            BehaviourIndex = behaviourIndex;
            VarIndex = varIndex;
            Var = variable;
            Name = name;
        }

        public INetworkIdentity Identity { get; }
        public uint NetworkId { get; }
        public byte BehaviourIndex { get; }
        public byte VarIndex { get; }
        public NetVar Var { get; }
        public string Name { get; }
        public bool IsDirty { get; set; }

        public ulong Key => NetVarService.MakeKey(NetworkId, BehaviourIndex, VarIndex);
        public bool CanWrite => Identity.IsMine;

        public void MarkDirty() => _service.MarkDirty(this);
    }
}
