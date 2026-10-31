namespace OneNet
{
    public interface INetworkIdentity
    {
        uint NetworkId { get; }
        int OwnerId { get; }
        bool IsMine { get; }
        bool IsSpawned { get; }
    }
}
