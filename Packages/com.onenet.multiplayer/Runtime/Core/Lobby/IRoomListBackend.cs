using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    // Optional backend feature: implement it next to INetworkBackend to support Multiplayer.Lobby.
    public interface IRoomListBackend
    {
        bool IsBrowsing { get; }

        event Action<IReadOnlyList<RoomInfo>> RoomListUpdated;

        Task<Result> StartBrowsingAsync(string region, CancellationToken cancellationToken);
        Task StopBrowsingAsync();
    }
}
