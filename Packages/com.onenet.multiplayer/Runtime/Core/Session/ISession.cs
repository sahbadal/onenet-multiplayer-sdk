using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    public interface ISession
    {
        SessionState State { get; }
        bool IsConnected { get; }
        string Name { get; }
        string Code { get; }
        bool IsHost { get; }
        int LocalPlayerId { get; }
        IReadOnlyCollection<int> Players { get; }

        event Action<SessionState> StateChanged;
        event Action Joined;
        event Action Reconnected;
        event Action<DisconnectReason> Left;
        event Action<OneNetError> Failed;
        event Action<int> PlayerJoined;
        event Action<int> PlayerLeft;

        Task<Result> JoinOrCreateAsync(string sessionName = null, CancellationToken cancellationToken = default);
        Task<Result> CreateAsync(string sessionName = null, CancellationToken cancellationToken = default);
        Task<Result> CreateRoomAsync(RoomOptions options, CancellationToken cancellationToken = default);
        Task<Result> JoinAsync(string sessionName, CancellationToken cancellationToken = default);
        Task<Result> QuickMatchAsync(IReadOnlyDictionary<string, string> filters = null, bool createIfNone = true,
            CancellationToken cancellationToken = default);
        Task<Result<string>> CreatePrivateAsync(CancellationToken cancellationToken = default);
        Task<Result> JoinByCodeAsync(string code, CancellationToken cancellationToken = default);
        Task LeaveAsync();
    }
}
