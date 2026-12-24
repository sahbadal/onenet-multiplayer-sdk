using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace OneNet
{
    internal sealed class VoiceService : IVoice, IOneNetModule, IOneNetTickable
    {
        public const int ModuleOrder = -350;

        private static readonly ModuleLog Log = new ModuleLog("Voice");

        private readonly Func<IVoiceBackend> _createBackend;
        private readonly Dictionary<int, float> _volumes = new Dictionary<int, float>();
        private readonly HashSet<int> _speaking = new HashSet<int>();
        private readonly List<int> _stopped = new List<int>();

        private IVoiceBackend _backend;
        private ISession _session;
        private IPlayers _players;
        private VoiceOptions _options;
        private SessionOptions _sessionOptions;
        private string _networkBackendId;
        private CancellationTokenSource _lifetime;
        private VoiceMode _mode;
        private bool _muted;
        private bool _pushToTalk;
        private bool _keyHeld;
        private bool _localTalking;
        private bool _connecting;

        public VoiceService() : this(null)
        {
        }

        internal VoiceService(Func<IVoiceBackend> createBackend)
        {
            _createBackend = createBackend ?? CreateFromRegistry;
        }

        public int Order => ModuleOrder;
        public bool IsAvailable => _backend != null;
        public bool IsConnected => _backend != null && _backend.IsConnected;
        public string BackendId => _backend?.Id;
        public bool IsTalking => IsConnected && _backend.Transmit && _backend.IsLocalTalking;

        public VoiceMode Mode
        {
            get => _mode;
            set
            {
                _mode = value;
                ApplyTransmit();
            }
        }

        public bool IsMuted
        {
            get => _muted;
            set
            {
                _muted = value;
                ApplyTransmit();
            }
        }

        public bool PushToTalk
        {
            get => _pushToTalk;
            set
            {
                _pushToTalk = value;
                ApplyTransmit();
            }
        }

        public event Action<bool> ConnectionChanged;
        public event Action<int, bool> SpeakingChanged;

        public void Initialize(OneNetContext context)
        {
            _options = context.Settings.Voice;
            _sessionOptions = context.Settings.Session;
            _mode = _options.Mode;
            _muted = _options.MuteOnStart;
            _lifetime = new CancellationTokenSource();
            if (context.Services.TryGet(out INetworkBackend network)) _networkBackendId = network.Id;

            if (_options.Enabled)
            {
                _backend = _createBackend();
                if (_backend == null) Log.Warning(OneNetErrors.Voice.NotAvailable.With($"No voice backend works with '{_networkBackendId ?? "none"}'.").ToString());
                else _backend.Disconnected += OnBackendDisconnected;
            }

            context.Services.TryGet(out _players);
            if (_players != null) _players.PlayerLeft += OnPlayerLeft;

            if (context.Services.TryGet(out _session))
            {
                _session.Joined += OnSessionJoined;
                _session.Left += OnSessionLeft;
            }

            context.Services.Register<IVoice>(this);
        }

        public void Shutdown()
        {
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _lifetime = null;

            if (_session != null)
            {
                _session.Joined -= OnSessionJoined;
                _session.Left -= OnSessionLeft;
            }

            if (_players != null) _players.PlayerLeft -= OnPlayerLeft;

            if (_backend != null)
            {
                _backend.Disconnected -= OnBackendDisconnected;
                _backend.Dispose();
            }

            _backend = null;
            _session = null;
            _players = null;
            _speaking.Clear();
            _volumes.Clear();
        }

        public void Tick(float deltaTime)
        {
            if (_backend == null) return;

            _backend.Poll(deltaTime);
            PollPushToTalkKey();
            UpdateSpeaking();
        }

        public async Task<Result> ConnectAsync()
        {
            if (_backend == null) return OneNetErrors.Voice.NotAvailable;
            if (_session == null || !_session.IsConnected) return OneNetErrors.Session.NotInSession;
            if (IsConnected || _connecting) return Result.Ok();

            var args = new VoiceConnectArgs
            {
                RoomName = _session.Name,
                LocalPlayerId = _session.LocalPlayerId,
                Region = _sessionOptions.Region,
                Spatial = _options.Spatial,
                MaxDistance = _options.MaxDistance,
                FindAvatar = FindAvatar
            };

            _connecting = true;
            Result result;
            try
            {
                result = await _backend.ConnectAsync(args, _lifetime?.Token ?? CancellationToken.None);
            }
            catch (Exception e)
            {
                result = OneNetErrors.Voice.ConnectFailed.With(e.Message);
            }
            finally
            {
                _connecting = false;
            }

            if (_backend == null) return OneNetErrors.Session.Cancelled;

            if (result.IsFailure)
            {
                Log.Warning(result.Error.ToString());
                return result;
            }

            foreach (var pair in _volumes) _backend.SetPlayerVolume(pair.Key, pair.Value);
            ApplyTransmit();
            Log.Info($"Voice connected ({_backend.Id})");
            SafeEvents.Invoke(ConnectionChanged, true);
            return result;
        }

        public async Task DisconnectAsync()
        {
            if (_backend == null || !_backend.IsConnected) return;

            try
            {
                await _backend.DisconnectAsync();
            }
            catch (Exception e)
            {
                Log.Warning($"Voice disconnect failed: {e.Message}");
            }

            ClearSpeaking();
            SafeEvents.Invoke(ConnectionChanged, false);
        }

        public bool IsSpeaking(int playerId)
        {
            if (_session != null && playerId == _session.LocalPlayerId) return _localTalking;
            return _speaking.Contains(playerId);
        }

        public float GetVolume(int playerId) => _volumes.TryGetValue(playerId, out float volume) ? volume : 1f;

        public void SetVolume(int playerId, float volume)
        {
            volume = Mathf.Clamp01(volume);
            _volumes[playerId] = volume;
            if (IsConnected) _backend.SetPlayerVolume(playerId, volume);
        }

        private void ApplyTransmit()
        {
            if (_backend == null) return;

            _backend.VoiceDetection = _mode == VoiceMode.VoiceActivation;
            _backend.Transmit = _backend.IsConnected && !_muted && (_mode == VoiceMode.VoiceActivation || _pushToTalk);
        }

        private void PollPushToTalkKey()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (_mode != VoiceMode.PushToTalk || _options.PushToTalkKey == KeyCode.None || !Application.isPlaying) return;

            // Only edges change the state, so a UI button or game code can drive PushToTalk too.
            bool held = Input.GetKey(_options.PushToTalkKey);
            if (held == _keyHeld) return;

            _keyHeld = held;
            PushToTalk = held;
#endif
        }

        private void UpdateSpeaking()
        {
            if (!IsConnected || _players == null || _session == null) return;

            bool local = IsTalking;
            if (local != _localTalking)
            {
                _localTalking = local;
                SafeEvents.Invoke(SpeakingChanged, _session.LocalPlayerId, local);
            }

            foreach (var player in _players.All)
            {
                if (player.IsLocal) continue;

                bool talking = _backend.IsPlayerTalking(player.Id);
                if (talking == _speaking.Contains(player.Id)) continue;

                if (talking) _speaking.Add(player.Id);
                else _speaking.Remove(player.Id);
                SafeEvents.Invoke(SpeakingChanged, player.Id, talking);
            }
        }

        private void ClearSpeaking()
        {
            _stopped.Clear();
            _stopped.AddRange(_speaking);
            _speaking.Clear();

            foreach (int playerId in _stopped) SafeEvents.Invoke(SpeakingChanged, playerId, false);

            if (_localTalking && _session != null)
            {
                _localTalking = false;
                SafeEvents.Invoke(SpeakingChanged, _session.LocalPlayerId, false);
            }
        }

        private Transform FindAvatar(int playerId) =>
            _players != null && _players.TryGet(playerId, out var player) && player.Avatar != null
                ? player.Avatar.transform
                : null;

        private void OnSessionJoined()
        {
            if (_backend != null && _options.AutoConnect) _ = ConnectAsync();
        }

        private void OnSessionLeft(DisconnectReason reason) => _ = DisconnectAsync();

        private void OnPlayerLeft(PlayerInfo player)
        {
            if (_speaking.Remove(player.Id)) SafeEvents.Invoke(SpeakingChanged, player.Id, false);
        }

        private void OnBackendDisconnected(string detail)
        {
            Log.Warning(string.IsNullOrEmpty(detail) ? "Voice disconnected." : $"Voice disconnected: {detail}");
            ClearSpeaking();
            SafeEvents.Invoke(ConnectionChanged, false);
        }

        private IVoiceBackend CreateFromRegistry()
        {
            var factory = VoiceBackendRegistry.ResolveBest(_networkBackendId);
            if (factory == null) return null;

            Log.Info($"Using voice backend: {factory.DisplayName}");
            return factory.Create();
        }
    }
}
