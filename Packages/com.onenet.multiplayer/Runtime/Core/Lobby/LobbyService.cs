using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    internal sealed class LobbyService : ILobby, IOneNetModule
    {
        public const int ModuleOrder = -880;

        private static readonly ModuleLog Log = new ModuleLog("Lobby");
        private static readonly IReadOnlyList<RoomInfo> NoRooms = Array.Empty<RoomInfo>();

        private IRoomListBackend _roomList;
        private ISession _session;
        private SessionOptions _options;
        private IReadOnlyList<RoomInfo> _rooms = NoRooms;

        public int Order => ModuleOrder;
        public bool IsSupported => _roomList != null;
        public bool IsBrowsing => _roomList != null && _roomList.IsBrowsing;
        public IReadOnlyList<RoomInfo> Rooms => _rooms;

        public event Action<IReadOnlyList<RoomInfo>> RoomsChanged;

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Session;

            if (context.Services.TryGet(out INetworkBackend backend))
                _roomList = backend.Find<IRoomListBackend>();

            if (_roomList != null) _roomList.RoomListUpdated += OnRoomList;

            if (context.Services.TryGet(out _session))
                _session.StateChanged += OnSessionStateChanged;

            context.Services.Register<ILobby>(this);
        }

        public void Shutdown()
        {
            if (_session != null) _session.StateChanged -= OnSessionStateChanged;

            if (_roomList != null)
            {
                _roomList.RoomListUpdated -= OnRoomList;
                if (_roomList.IsBrowsing) _ = StopQuietlyAsync(_roomList);
            }

            _roomList = null;
            _session = null;
            _rooms = NoRooms;
        }

        public async Task<Result> StartBrowsingAsync(CancellationToken cancellationToken = default)
        {
            if (_roomList == null) return OneNetErrors.Core.NotSupported.With("The current backend has no room list.");
            if (_session != null && _session.State != SessionState.Idle) return OneNetErrors.Session.AlreadyActive;
            if (_roomList.IsBrowsing) return Result.Ok();

            var result = await _roomList.StartBrowsingAsync(_options.Region, cancellationToken);
            if (result.IsFailure) Log.Warning(result.Error.ToString());
            return result;
        }

        public async Task StopBrowsingAsync()
        {
            if (_roomList == null || !_roomList.IsBrowsing) return;

            await StopQuietlyAsync(_roomList);
            SetRooms(NoRooms);
        }

        private void OnSessionStateChanged(SessionState state)
        {
            // A client is either in the lobby or in a session, never both.
            if (state == SessionState.Connecting && IsBrowsing) _ = StopBrowsingAsync();
        }

        private void OnRoomList(IReadOnlyList<RoomInfo> rooms) => SetRooms(rooms ?? NoRooms);

        private void SetRooms(IReadOnlyList<RoomInfo> rooms)
        {
            _rooms = rooms;
            SafeEvents.Invoke(RoomsChanged, rooms);
        }

        private static async Task StopQuietlyAsync(IRoomListBackend roomList)
        {
            try
            {
                await roomList.StopBrowsingAsync();
            }
            catch (Exception e)
            {
                Log.Warning($"Stopping the room list failed: {e.Message}");
            }
        }
    }
}
