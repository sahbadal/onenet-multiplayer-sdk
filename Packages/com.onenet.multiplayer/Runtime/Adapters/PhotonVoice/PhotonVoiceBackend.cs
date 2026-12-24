using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using OneNet.PhotonFusion;
using Photon.Realtime;
using Photon.Voice.Unity;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet.PhotonVoiceAdapter
{
    internal sealed class PhotonVoiceBackend : IVoiceBackend
    {
        public const string BackendId = "photon-voice";

        private const float ConnectTimeoutSeconds = 15f;

        private sealed class RemoteSpeaker
        {
            public int PlayerId;
            public Speaker Speaker;
            public AudioSource Source;
            public bool WasLinked;
        }

        private static readonly ModuleLog Log = new ModuleLog("PhotonVoice");

        private readonly List<RemoteSpeaker> _speakers = new List<RemoteSpeaker>();
        private readonly Dictionary<int, float> _volumes = new Dictionary<int, float>();

        private OneNetFusionVoiceClient _client;
        private Recorder _recorder;
        private VoiceConnectArgs _args;
        private bool _recorderAdded;
        private bool _wasConnected;

        public PhotonVoiceBackend()
        {
            FusionBackend.GameRunnerCreated += OnRunnerCreated;
        }

        public string Id => BackendId;
        public bool IsConnected => _client != null && _client.ClientState == ClientState.Joined;
        public bool IsLocalTalking => _recorder != null && _recorder.IsCurrentlyTransmitting;

        public bool Transmit
        {
            get => _recorder != null && _recorder.TransmitEnabled;
            set
            {
                if (_recorder != null) _recorder.TransmitEnabled = value;
            }
        }

        public bool VoiceDetection
        {
            get => _recorder != null && _recorder.VoiceDetection;
            set
            {
                if (_recorder != null) _recorder.VoiceDetection = value;
            }
        }

        public event Action<string> Disconnected;

        public async Task<Result> ConnectAsync(VoiceConnectArgs args, CancellationToken cancellationToken)
        {
            if (_client == null || _recorder == null)
                return OneNetErrors.Voice.NotAvailable.With("Photon Voice works with the Fusion backend.");

            _args = args;
            _recorder.UserData = args.LocalPlayerId;
            _recorder.RecordingEnabled = true;
            if (!_recorderAdded) _recorderAdded = _client.AddRecorder(_recorder);

            if (!IsConnected && !_client.ConnectAndJoinRoom())
                return OneNetErrors.Voice.ConnectFailed.With("Photon Voice did not start connecting. Check App Id Voice in Photon App Settings.");

            float deadline = Time.realtimeSinceStartup + ConnectTimeoutSeconds;
            while (!IsConnected)
            {
                if (cancellationToken.IsCancellationRequested || _client == null) return OneNetErrors.Session.Cancelled;
                if (Time.realtimeSinceStartup > deadline) return OneNetErrors.Voice.ConnectFailed.With("Timed out joining the voice room.");
                await Task.Yield();
            }

            if (!_recorderAdded) _recorderAdded = _client.AddRecorder(_recorder);
            _wasConnected = true;
            return Result.Ok();
        }

        public Task DisconnectAsync()
        {
            _wasConnected = false;
            if (_recorder != null) _recorder.RecordingEnabled = false;
            if (_client != null) _client.Disconnect();
            DestroySpeakers();
            return Task.CompletedTask;
        }

        public bool IsPlayerTalking(int playerId)
        {
            foreach (var remote in _speakers)
                if (remote.PlayerId == playerId && remote.Speaker != null && remote.Speaker.IsLinked && remote.Speaker.IsPlaying)
                    return true;
            return false;
        }

        public void SetPlayerVolume(int playerId, float volume)
        {
            _volumes[playerId] = volume;
            foreach (var remote in _speakers)
                if (remote.PlayerId == playerId && remote.Source != null) remote.Source.volume = volume;
        }

        public void Poll(float deltaTime)
        {
            if (_wasConnected && !IsConnected)
            {
                _wasConnected = false;
                DestroySpeakers();
                Disconnected?.Invoke("Voice connection lost.");
            }

            for (int i = _speakers.Count - 1; i >= 0; i--)
            {
                var remote = _speakers[i];
                if (remote.Speaker == null)
                {
                    _speakers.RemoveAt(i);
                    continue;
                }

                if (remote.Speaker.IsLinked)
                {
                    remote.WasLinked = true;
                }
                else if (remote.WasLinked)
                {
                    // The remote stream ended, so this speaker will never play again.
                    Object.Destroy(remote.Speaker.gameObject);
                    _speakers.RemoveAt(i);
                    continue;
                }

                if (_args != null && _args.Spatial)
                {
                    var avatar = _args.FindAvatar?.Invoke(remote.PlayerId);
                    if (avatar != null) remote.Speaker.transform.position = avatar.position;
                }
            }
        }

        public void Dispose()
        {
            FusionBackend.GameRunnerCreated -= OnRunnerCreated;
            DestroySpeakers();
            DestroyClient();
        }

        private void OnRunnerCreated(NetworkRunner runner)
        {
            DestroySpeakers();
            DestroyClient();

            var host = runner.gameObject;
            _client = host.AddComponent<OneNetFusionVoiceClient>();
            _client.UseFusionAppSettings = true;
            // OneNet connects voice itself once the session is joined.
            _client.AutoConnectAndJoin = false;
            _client.SpeakerFactory = CreateSpeaker;

            var recorderObject = new GameObject("[OneNet] Voice Recorder");
            recorderObject.transform.SetParent(host.transform, false);
            _recorder = recorderObject.AddComponent<Recorder>();
            _recorder.TransmitEnabled = false;
            _recorder.RecordingEnabled = false;
            _recorderAdded = false;
        }

        private Speaker CreateSpeaker(int voicePlayerId, byte voiceId, object userData)
        {
            int playerId = ToPlayerId(userData);
            if (playerId == PlayerIds.None)
                Log.Warning($"Voice from voice player {voicePlayerId} has no OneNet player id; it plays without a position.");

            var go = new GameObject($"[OneNet] Voice of player {playerId}");
            Object.DontDestroyOnLoad(go);

            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = _volumes.TryGetValue(playerId, out float volume) ? volume : 1f;

            bool spatial = _args != null && _args.Spatial && playerId != PlayerIds.None;
            source.spatialBlend = spatial ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = _args != null ? _args.MaxDistance : 25f;

            var speaker = go.AddComponent<Speaker>();
            _speakers.Add(new RemoteSpeaker { PlayerId = playerId, Speaker = speaker, Source = source });
            return speaker;
        }

        private void DestroySpeakers()
        {
            foreach (var remote in _speakers)
                if (remote.Speaker != null) Object.Destroy(remote.Speaker.gameObject);
            _speakers.Clear();
        }

        private void DestroyClient()
        {
            if (_recorder != null) Object.Destroy(_recorder.gameObject);
            if (_client != null) Object.Destroy(_client);
            _recorder = null;
            _client = null;
            _recorderAdded = false;
            _wasConnected = false;
        }

        private static int ToPlayerId(object userData)
        {
            switch (userData)
            {
                case int id:
                    return id;
                case null:
                    return PlayerIds.None;
                default:
                    return int.TryParse(Convert.ToString(userData, CultureInfo.InvariantCulture), out int parsed)
                        ? parsed
                        : PlayerIds.None;
            }
        }
    }
}
