using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OneNet
{
    internal sealed class SessionService : ISession, IOneNetModule
    {
        public const int ModuleOrder = -900;
        private const int MaxNameLength = 64;
        private const int MaxPrivateCodeAttempts = 3;

        private sealed class StartRequest
        {
            public StartRequest(string name, SessionJoinMode mode)
            {
                Name = name;
                Mode = mode;
            }

            public string Name { get; }
            public SessionJoinMode Mode { get; }
            public bool IsVisible { get; set; } = true;
            public int MaxPlayers { get; set; }
            public IReadOnlyDictionary<string, string> Properties { get; set; }
            public string Code { get; set; }

            public bool IsRandom => Mode == SessionJoinMode.Random || Mode == SessionJoinMode.RandomOrCreate;
        }

        private static readonly ModuleLog Log = new ModuleLog("Session");

        private readonly SortedSet<int> _players = new SortedSet<int>();
        private INetworkBackend _backend;
        private SessionOptions _options;
        private SessionStartArgs _activeArgs;
        private CancellationTokenSource _lifetime;
        private CancellationTokenSource _connectCts;

        internal Func<int, TimeSpan> ReconnectDelay { get; set; } = DefaultReconnectDelay;

        public int Order => ModuleOrder;

        public SessionState State { get; private set; } = SessionState.Idle;
        public bool IsConnected => State == SessionState.Connected;
        public string Name { get; private set; }
        public string Code { get; private set; }
        public bool IsHost => IsConnected && _backend.IsHost;
        public int LocalPlayerId => IsConnected ? _backend.LocalPlayerId : PlayerIds.None;
        public IReadOnlyCollection<int> Players => _players;

        public event Action<SessionState> StateChanged;
        public event Action Joined;
        public event Action Reconnected;
        public event Action<DisconnectReason> Left;
        public event Action<OneNetError> Failed;
        public event Action<int> PlayerJoined;
        public event Action<int> PlayerLeft;

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Session;
            _lifetime = new CancellationTokenSource();

            if (context.Services.TryGet(out _backend))
            {
                _backend.PlayerJoined += OnBackendPlayerJoined;
                _backend.PlayerLeft += OnBackendPlayerLeft;
                _backend.Disconnected += OnBackendDisconnected;
            }

            context.Services.Register<ISession>(this);
        }

        public void Shutdown()
        {
            _lifetime?.Cancel();
            _connectCts?.Cancel();

            if (_backend != null)
            {
                _backend.PlayerJoined -= OnBackendPlayerJoined;
                _backend.PlayerLeft -= OnBackendPlayerLeft;
                _backend.Disconnected -= OnBackendDisconnected;
                _backend = null;
            }

            _players.Clear();
            _activeArgs = null;
            Name = null;
            Code = null;
            State = SessionState.Idle;

            _lifetime?.Dispose();
            _lifetime = null;
        }

        public Task<Result> JoinOrCreateAsync(string sessionName = null, CancellationToken cancellationToken = default) =>
            StartAsync(new StartRequest(OrRandom(sessionName), SessionJoinMode.JoinOrCreate), cancellationToken);

        public Task<Result> CreateAsync(string sessionName = null, CancellationToken cancellationToken = default) =>
            StartAsync(new StartRequest(OrRandom(sessionName), SessionJoinMode.Create), cancellationToken);

        public Task<Result> CreateRoomAsync(RoomOptions options, CancellationToken cancellationToken = default)
        {
            if (options == null)
                return Task.FromResult(Fail(OneNetErrors.Core.InvalidArgument.With("Room options are null.")));

            var request = new StartRequest(OrRandom(options.Name), SessionJoinMode.Create)
            {
                IsVisible = options.IsVisible,
                MaxPlayers = options.MaxPlayers,
                Properties = options.Properties
            };
            return StartAsync(request, cancellationToken);
        }

        public Task<Result> JoinAsync(string sessionName, CancellationToken cancellationToken = default) =>
            StartAsync(new StartRequest(sessionName, SessionJoinMode.Join), cancellationToken);

        public Task<Result> QuickMatchAsync(IReadOnlyDictionary<string, string> filters = null, bool createIfNone = true,
            CancellationToken cancellationToken = default)
        {
            var mode = createIfNone ? SessionJoinMode.RandomOrCreate : SessionJoinMode.Random;
            return StartAsync(new StartRequest(null, mode) { Properties = filters }, cancellationToken);
        }

        public async Task<Result<string>> CreatePrivateAsync(CancellationToken cancellationToken = default)
        {
            for (int i = 0; i < MaxPrivateCodeAttempts; i++)
            {
                string code = RoomCodes.Generate();
                var request = new StartRequest(code, SessionJoinMode.Create) { IsVisible = false, Code = code };
                var result = await StartAsync(request, cancellationToken);

                if (result.IsSuccess) return Result<string>.Ok(code);
                if (result.Error != OneNetErrors.Session.RoomExists) return result.Error;
            }

            return OneNetErrors.Session.RoomExists;
        }

        public Task<Result> JoinByCodeAsync(string code, CancellationToken cancellationToken = default)
        {
            string normalized = RoomCodes.Normalize(code);
            if (!RoomCodes.IsValid(normalized))
            {
                var error = OneNetErrors.Session.InvalidName.With($"Room code must be {RoomCodes.Length} letters or digits.");
                return Task.FromResult(Fail(error));
            }

            return StartAsync(new StartRequest(normalized, SessionJoinMode.Join) { Code = normalized }, cancellationToken);
        }

        public async Task LeaveAsync()
        {
            if (State == SessionState.Idle || State == SessionState.Leaving) return;

            bool wasInSession = State == SessionState.Connected || State == SessionState.Reconnecting;
            SetState(SessionState.Leaving);
            _connectCts?.Cancel();

            await StopBackendAsync();
            EndSession(wasInSession ? DisconnectReason.Requested : (DisconnectReason?)null, null);
        }

        private async Task<Result> StartAsync(StartRequest request, CancellationToken cancellationToken)
        {
            if (_backend == null) return Fail(OneNetErrors.Core.NoBackend);
            if (State != SessionState.Idle) return Fail(OneNetErrors.Session.AlreadyActive);

            string name = request.Name?.Trim();
            if (!request.IsRandom && (string.IsNullOrEmpty(name) || name.Length > MaxNameLength))
                return Fail(OneNetErrors.Session.InvalidName.With($"Name must be 1-{MaxNameLength} characters."));

            var propertyError = RoomProperties.Validate(request.Properties);
            if (!propertyError.IsNone) return Fail(propertyError);

            var args = SessionStartArgs.FromSettings(_options, request.IsRandom ? null : name, request.Mode);
            args.IsVisible = request.IsVisible;
            if (request.MaxPlayers > 0) args.MaxPlayers = Math.Min(request.MaxPlayers, SessionOptions.MaxPlayersLimit);
            if (request.Properties != null)
                foreach (var pair in request.Properties) args.Properties[pair.Key] = pair.Value;

            SetState(SessionState.Connecting);
            var result = await ConnectAsync(args, cancellationToken);

            if (State != SessionState.Connecting)
            {
                // LeaveAsync ran while we were connecting.
                if (result.IsSuccess) await StopBackendAsync();
                return Result.Fail(OneNetErrors.Session.Cancelled);
            }

            if (result.IsFailure)
            {
                SetState(SessionState.Idle);
                return Fail(result.Error);
            }

            // Random joins only learn the room name now; reconnects must go back to this exact room.
            string actualName = _backend.SessionName ?? name;
            args.SessionName = actualName;

            _activeArgs = args;
            Name = actualName;
            Code = request.Code;
            SetState(SessionState.Connected);
            Log.Info($"Joined '{actualName}' as player {LocalPlayerId}");
            SafeEvents.Invoke(Joined);
            return Result.Ok();
        }

        private async Task<Result> ConnectAsync(SessionStartArgs args, CancellationToken external)
        {
            var lifetimeToken = _lifetime?.Token ?? CancellationToken.None;

            using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(external, lifetimeToken))
            using (var timeoutCts = new CancellationTokenSource())
            {
                _connectCts = connectCts;
                try
                {
                    var start = _backend.StartAsync(args, connectCts.Token);
                    var timeout = Task.Delay(TimeSpan.FromSeconds(_options.ConnectTimeoutSeconds), timeoutCts.Token);

                    if (await Task.WhenAny(start, timeout) == start)
                    {
                        timeoutCts.Cancel();
                        return await start;
                    }

                    connectCts.Cancel();
                    _ = StopIfLateSuccessAsync(start);
                    return Result.Fail(OneNetErrors.Session.Timeout.With(args.SessionName ?? "quick match"));
                }
                catch (OperationCanceledException)
                {
                    return Result.Fail(OneNetErrors.Session.Cancelled);
                }
                catch (Exception e)
                {
                    Log.Error($"Backend failed to start: {e}");
                    return Result.Fail(OneNetErrors.Session.ConnectionFailed.With(e.Message));
                }
                finally
                {
                    _connectCts = null;
                }
            }
        }

        private async Task ReconnectAsync(DisconnectReason reason, string detail)
        {
            try
            {
                SetState(SessionState.Reconnecting);

                var args = _activeArgs;
                args.JoinMode = SessionJoinMode.JoinOrCreate;
                var lifetimeToken = _lifetime.Token;
                int maxAttempts = _options.ReconnectAttempts;

                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    await Task.Delay(ReconnectDelay(attempt), lifetimeToken);
                    if (State != SessionState.Reconnecting || _backend == null) return;

                    Log.Info($"Reconnecting ({attempt}/{maxAttempts})...");
                    var result = await ConnectAsync(args, CancellationToken.None);

                    if (State != SessionState.Reconnecting)
                    {
                        if (result.IsSuccess) await StopBackendAsync();
                        return;
                    }

                    if (result.IsSuccess)
                    {
                        SetState(SessionState.Connected);
                        Log.Info("Reconnected");
                        SafeEvents.Invoke(Reconnected);
                        return;
                    }

                    Log.Warning($"Reconnect attempt {attempt} failed: {result.Error}");
                }

                EndSession(reason, detail);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                Log.Error($"Reconnect failed: {e}");
                EndSession(reason, detail);
            }
        }

        private async Task StopIfLateSuccessAsync(Task<Result> start)
        {
            try
            {
                var result = await start;
                if (result.IsSuccess && State != SessionState.Connected) await StopBackendAsync();
            }
            catch (Exception e)
            {
                Log.Verbose($"Timed-out start ended with: {e.Message}");
            }
        }

        private async Task StopBackendAsync()
        {
            if (_backend == null || !_backend.IsConnected) return;
            try
            {
                await _backend.StopAsync();
            }
            catch (Exception e)
            {
                Log.Error($"Backend failed to stop: {e}");
            }
        }

        private void EndSession(DisconnectReason? reason, string detail)
        {
            ClearPlayers();
            _activeArgs = null;
            Name = null;
            Code = null;
            SetState(SessionState.Idle);

            if (!reason.HasValue) return;

            if (reason.Value == DisconnectReason.Requested)
            {
                Log.Info("Left session");
            }
            else
            {
                Log.Warning($"Session ended: {reason.Value}");
                SafeEvents.Invoke(Failed, OneNetErrors.Session.Disconnected.With(Describe(reason.Value, detail)));
            }

            SafeEvents.Invoke(Left, reason.Value);
        }

        private void OnBackendPlayerJoined(int playerId)
        {
            if (State == SessionState.Idle || State == SessionState.Leaving) return;
            if (_players.Add(playerId)) SafeEvents.Invoke(PlayerJoined, playerId);
        }

        private void OnBackendPlayerLeft(int playerId)
        {
            if (_players.Remove(playerId)) SafeEvents.Invoke(PlayerLeft, playerId);
        }

        private void OnBackendDisconnected(DisconnectReason reason, string detail)
        {
            if (State != SessionState.Connected) return;

            ClearPlayers();

            bool canReconnect = reason != DisconnectReason.Requested &&
                                reason != DisconnectReason.Kicked &&
                                _options.AutoReconnect &&
                                _options.ReconnectAttempts > 0 &&
                                _activeArgs != null;

            if (canReconnect)
            {
                Log.Warning($"Connection lost ({reason}). Reconnecting...");
                _ = ReconnectAsync(reason, detail);
                return;
            }

            EndSession(reason, detail);
        }

        private void ClearPlayers()
        {
            if (_players.Count == 0) return;

            var removed = new List<int>(_players);
            _players.Clear();
            foreach (int playerId in removed) SafeEvents.Invoke(PlayerLeft, playerId);
        }

        private void SetState(SessionState state)
        {
            if (State == state) return;
            State = state;
            SafeEvents.Invoke(StateChanged, state);
        }

        private Result Fail(OneNetError error)
        {
            SafeEvents.Invoke(Failed, error);
            return Result.Fail(error);
        }

        private static string OrRandom(string sessionName) =>
            string.IsNullOrWhiteSpace(sessionName) ? "room-" + Guid.NewGuid().ToString("N").Substring(0, 8) : sessionName;

        private static string Describe(DisconnectReason reason, string detail) =>
            string.IsNullOrEmpty(detail) ? reason.ToString() : $"{reason}: {detail}";

        private static TimeSpan DefaultReconnectDelay(int attempt) =>
            TimeSpan.FromSeconds(Math.Min(8, 1 << Math.Min(attempt - 1, 3)));
    }
}
