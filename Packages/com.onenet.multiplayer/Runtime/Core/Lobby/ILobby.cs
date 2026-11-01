using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    public interface ILobby
    {
        bool IsSupported { get; }
        bool IsBrowsing { get; }
        IReadOnlyList<RoomInfo> Rooms { get; }

        event Action<IReadOnlyList<RoomInfo>> RoomsChanged;

        Task<Result> StartBrowsingAsync(CancellationToken cancellationToken = default);
        Task StopBrowsingAsync();
    }
}
