using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OneNet.UI
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OneNet/Multiplayer UI")]
    public sealed class OneNetUI : MonoBehaviour
    {
        private const string NicknameKey = "OneNet.Nickname";
        private const int MaxNicknameLength = 32;
        private const int MaxChatLength = 200;
        private const int MaxChatLines = 50;
        private const float ToastSeconds = 4f;

        [SerializeField] private OneNetUITheme theme;
        [SerializeField] private string title = "Multiplayer";

        [Tooltip("Main menu while not in a session. Turn off to start sessions from your own code.")]
        [SerializeField] private bool showMenu = true;

        [Tooltip("Room name or code, player list and Leave button while in a session.")]
        [SerializeField] private bool showRoomInfo = true;

        [SerializeField] private bool showChat = true;
        [Tooltip("Mic and push-to-talk buttons in the room panel when a voice backend is installed.")]
        [SerializeField] private bool showVoice = true;


        [Tooltip("Event name used for chat messages.")]
        [SerializeField] private string chatEvent = "onenet.chat";

        [Tooltip("Optional room properties for Quick Match and Create, for example: mode=deathmatch, map=desert")]
        [SerializeField] private string matchProperties;

        private UIFactory _ui;
        private OneNetUITheme _runtimeTheme;

        private GameObject _menu;
        private GameObject _browser;
        private GameObject _connecting;
        private GameObject _hud;
        private GameObject _chat;
        private GameObject _toast;

        private InputField _nickname;
        private InputField _roomName;
        private InputField _code;
        private InputField _chatInput;
        private Button _browseButton;
        private Button _copyButton;
        private Button _micButton;
        private Button _talkButton;
        private RectTransform _voiceRow;
        private Text _connectingLabel;
        private Text _roomLabel;
        private Text _playersHeader;
        private Text _toastLabel;
        private Image _toastBackground;
        private RectTransform _playerList;
        private RectTransform _roomList;
        private RectTransform _chatLines;
        private ScrollRect _chatScroll;

        private IDisposable _chatSubscription;
        private bool _hooked;
        private bool _browsing;
        private float _toastUntil;

        public bool ShowMenu
        {
            get => showMenu;
            set
            {
                showMenu = value;
                Refresh();
            }
        }

        private void Awake()
        {
            if (theme == null) _runtimeTheme = OneNetUITheme.CreateDefault();
            _ui = new UIFactory(theme != null ? theme : _runtimeTheme);

            EnsureEventSystem();
            Build();
            Refresh();
            Multiplayer.WhenReady(Hook);
        }

        private void OnDestroy()
        {
            Unhook();
            if (_runtimeTheme != null) Destroy(_runtimeTheme);
        }

        private void Update()
        {
            if (_toast != null && _toast.activeSelf && Time.unscaledTime > _toastUntil) _toast.SetActive(false);
        }

        private void Hook()
        {
            // WhenReady can fire after this object was destroyed.
            if (this == null || _hooked) return;
            _hooked = true;

            var session = Multiplayer.Session;
            session.StateChanged += OnStateChanged;
            session.Joined += OnJoined;
            session.Failed += OnFailed;

            var players = Multiplayer.Players;
            players.PlayerJoined += OnPlayersChanged;
            players.PlayerLeft += OnPlayersChanged;
            players.PlayerUpdated += OnPlayersChanged;

            Multiplayer.Lobby.RoomsChanged += OnRoomsChanged;
            Multiplayer.Voice.SpeakingChanged += OnSpeakingChanged;
            Multiplayer.Voice.ConnectionChanged += OnVoiceConnectionChanged;
            _chatSubscription = Multiplayer.Events.OnText(chatEvent, OnChat);
            Multiplayer.OnShutdown += Unhook;

            _browseButton.gameObject.SetActive(Multiplayer.Lobby.IsSupported);
            Refresh();
        }

        private void Unhook()
        {
            if (!_hooked) return;
            _hooked = false;

            Multiplayer.OnShutdown -= Unhook;
            _chatSubscription?.Dispose();
            _chatSubscription = null;

            if (!Multiplayer.IsReady) return;

            var session = Multiplayer.Session;
            session.StateChanged -= OnStateChanged;
            session.Joined -= OnJoined;
            session.Failed -= OnFailed;

            var players = Multiplayer.Players;
            players.PlayerJoined -= OnPlayersChanged;
            players.PlayerLeft -= OnPlayersChanged;
            players.PlayerUpdated -= OnPlayersChanged;

            Multiplayer.Lobby.RoomsChanged -= OnRoomsChanged;
            Multiplayer.Voice.SpeakingChanged -= OnSpeakingChanged;
            Multiplayer.Voice.ConnectionChanged -= OnVoiceConnectionChanged;
        }

        private void Build()
        {
            var canvas = _ui.AddCanvas(transform).transform;
            BuildMenu(canvas);
            BuildBrowser(canvas);
            BuildConnecting(canvas);
            BuildHud(canvas);
            BuildChat(canvas);
            BuildToast(canvas);
        }

        private void BuildMenu(Transform canvas)
        {
            var center = new Vector2(0.5f, 0.5f);
            var panel = _ui.AddPanel(canvas, "Menu", 560f, center, Vector2.zero);
            _ui.AddTitle(panel, title);

            _nickname = _ui.AddInput(panel, "Nickname", MaxNicknameLength);
            _nickname.text = PlayerPrefs.GetString(NicknameKey, string.Empty);

            _ui.AddButton(panel, "Quick Match", QuickMatch, primary: true);

            var createRow = _ui.AddRow(panel);
            _roomName = _ui.AddInput(createRow, "Room name (optional)", 64);
            UIFactory.Flexible(_roomName);
            UIFactory.FixedWidth(_ui.AddButton(createRow, "Create", CreateRoom), 160f);

            _ui.AddButton(panel, "Create Private Room", CreatePrivateRoom);

            var codeRow = _ui.AddRow(panel);
            _code = _ui.AddInput(codeRow, "Room code", RoomCodes.Length);
            _code.characterValidation = InputField.CharacterValidation.Alphanumeric;
            UIFactory.Flexible(_code);
            UIFactory.FixedWidth(_ui.AddButton(codeRow, "Join", JoinByCode), 160f);

            _browseButton = _ui.AddButton(panel, "Browse Rooms", OpenBrowser);
            _browseButton.gameObject.SetActive(false);

            _menu = panel.gameObject;
        }

        private void BuildBrowser(Transform canvas)
        {
            var panel = _ui.AddPanel(canvas, "Room Browser", 620f, new Vector2(0.5f, 0.5f), Vector2.zero);
            _ui.AddTitle(panel, "Rooms");
            _roomList = _ui.AddList(panel, 380f, out _);
            _ui.AddButton(panel, "Back", CloseBrowser);
            _browser = panel.gameObject;
        }

        private void BuildConnecting(Transform canvas)
        {
            var panel = _ui.AddPanel(canvas, "Connecting", 440f, new Vector2(0.5f, 0.5f), Vector2.zero);
            _connectingLabel = _ui.AddLabel(panel, "Connecting...", alignment: TextAnchor.MiddleCenter);
            _ui.AddButton(panel, "Cancel", Leave);
            _connecting = panel.gameObject;
        }

        private void BuildHud(Transform canvas)
        {
            var panel = _ui.AddPanel(canvas, "Room", 380f, new Vector2(0f, 1f), new Vector2(24f, -24f));
            _roomLabel = _ui.AddLabel(panel, string.Empty);
            _copyButton = _ui.AddButton(panel, "Copy Code", CopyCode);
            _playersHeader = _ui.AddLabel(panel, "Players", _ui.Theme.MutedText);
            _playerList = _ui.AddGroup(panel);
            _voiceRow = _ui.AddRow(panel);
            _micButton = _ui.AddButton(_voiceRow, "Mic On", ToggleMute);
            UIFactory.Flexible(_micButton);
            _talkButton = _ui.AddButton(_voiceRow, "Hold to Talk", null, primary: true);
            UIFactory.Flexible(_talkButton);
            _talkButton.gameObject.AddComponent<HoldButton>().HeldChanged += held =>
            {
                if (Multiplayer.IsReady) Multiplayer.Voice.PushToTalk = held;
            };
            _ui.AddButton(panel, "Leave", Leave);
            _hud = panel.gameObject;
        }

        private void BuildChat(Transform canvas)
        {
            var panel = _ui.AddPanel(canvas, "Chat", 520f, new Vector2(0f, 0f), new Vector2(24f, 24f));
            _chatLines = _ui.AddList(panel, 240f, out _chatScroll);

            var row = _ui.AddRow(panel);
            _chatInput = _ui.AddInput(row, "Say something...", MaxChatLength);
            _chatInput.onEndEdit.AddListener(OnChatEndEdit);
            UIFactory.Flexible(_chatInput);
            UIFactory.FixedWidth(_ui.AddButton(row, "Send", SendChat, primary: true), 120f);

            _chat = panel.gameObject;
        }

        private void BuildToast(Transform canvas)
        {
            var panel = _ui.AddPanel(canvas, "Toast", 720f, new Vector2(0.5f, 1f), new Vector2(0f, -24f), _ui.Theme.Danger);
            _toastBackground = panel.GetComponent<Image>();
            _toastLabel = _ui.AddLabel(panel, string.Empty, alignment: TextAnchor.MiddleCenter);
            _toast = panel.gameObject;
            _toast.SetActive(false);
        }

        private void Refresh()
        {
            if (_menu == null) return;

            bool ready = Multiplayer.IsReady;
            var state = ready ? Multiplayer.Session.State : SessionState.Idle;
            bool idle = state == SessionState.Idle;
            bool inRoom = state == SessionState.Connected;

            _menu.SetActive(showMenu && ready && idle && !_browsing);
            _browser.SetActive(showMenu && ready && idle && _browsing);
            _connecting.SetActive(ready && !idle && !inRoom);
            _hud.SetActive(showRoomInfo && inRoom);
            _chat.SetActive(showChat && inRoom);

            _connectingLabel.text = state == SessionState.Reconnecting ? "Reconnecting..."
                : state == SessionState.Leaving ? "Leaving..."
                : "Connecting...";

            if (!inRoom) return;
            RefreshRoom();
            RefreshVoice();
            RefreshPlayers();
        }

        private void RefreshRoom()
        {
            var session = Multiplayer.Session;
            bool hasCode = !string.IsNullOrEmpty(session.Code);
            _roomLabel.text = hasCode ? $"Room code: {session.Code}" : $"Room: {session.Name}";
            _copyButton.gameObject.SetActive(hasCode);
        }

        private void RefreshPlayers()
        {
            if (!_hooked || _playerList == null) return;

            var players = Multiplayer.Players;
            _playersHeader.text = $"Players ({players.Count})";
            UIFactory.Clear(_playerList);

            foreach (var player in players.All)
            {
                string name = player.IsLocal ? $"{player.Nickname}  (you)" : player.Nickname;
                bool talking = Multiplayer.Voice.IsSpeaking(player.Id);
                if (talking) name += "  (talking)";
                _ui.AddLabel(_playerList, name, talking ? _ui.Theme.Success : player.IsLocal ? _ui.Theme.Accent : _ui.Theme.Text);
            }
        }

        private void OnStateChanged(SessionState state) => Refresh();

        private void RefreshVoice()
        {
            if (_voiceRow == null || !_hooked) return;

            var voice = Multiplayer.Voice;
            bool visible = showVoice && voice.IsAvailable;
            _voiceRow.gameObject.SetActive(visible);
            if (!visible) return;

            _micButton.GetComponentInChildren<Text>().text = voice.IsMuted ? "Mic Off" : "Mic On";
            _micButton.interactable = voice.IsConnected;
            _talkButton.gameObject.SetActive(voice.Mode == VoiceMode.PushToTalk);
            _talkButton.interactable = voice.IsConnected && !voice.IsMuted;
        }

        private void ToggleMute()
        {
            if (!Multiplayer.IsReady) return;
            Multiplayer.Voice.IsMuted = !Multiplayer.Voice.IsMuted;
            RefreshVoice();
        }

        private void OnSpeakingChanged(int playerId, bool talking)
        {
            if (Multiplayer.Session.IsConnected) RefreshPlayers();
        }

        private void OnVoiceConnectionChanged(bool connected) => RefreshVoice();

        private void OnJoined()
        {
            _browsing = false;
            UIFactory.Clear(_chatLines);
            Refresh();
        }

        private void OnPlayersChanged(PlayerInfo player)
        {
            if (Multiplayer.Session.IsConnected) RefreshPlayers();
        }

        private void OnFailed(OneNetError error)
        {
            if (error == OneNetErrors.Session.Cancelled) return;
            ShowToast(string.IsNullOrEmpty(error.Detail) ? error.Message : $"{error.Message} ({error.Detail})", true);
        }

        private void OnRoomsChanged(IReadOnlyList<RoomInfo> rooms)
        {
            if (!_browsing) return;

            UIFactory.Clear(_roomList);
            if (rooms.Count == 0)
            {
                _ui.AddLabel(_roomList, "No rooms yet. Go back and create one.", _ui.Theme.MutedText, TextAnchor.MiddleCenter);
                return;
            }

            foreach (var room in rooms)
            {
                string roomName = room.Name;
                var button = _ui.AddButton(_roomList, $"{room.Name}    {room.PlayerCount}/{room.MaxPlayers}",
                    () => JoinRoom(roomName));
                button.interactable = room.IsOpen && !room.IsFull;
            }
        }

        private void OnChat(int senderId, string text)
        {
            if (string.IsNullOrWhiteSpace(text) || _chatLines == null) return;

            string name = Multiplayer.Players.TryGet(senderId, out var player) ? player.Nickname : $"Player {senderId}";
            if (text.Length > MaxChatLength) text = text.Substring(0, MaxChatLength);

            var line = _ui.AddLabel(_chatLines, $"{name}: {text}");
            if (player != null && player.IsLocal) line.color = _ui.Theme.Accent;

            while (_chatLines.childCount > MaxChatLines)
                DestroyImmediate(_chatLines.GetChild(0).gameObject);

            Canvas.ForceUpdateCanvases();
            _chatScroll.verticalNormalizedPosition = 0f;
        }

        private void OnChatEndEdit(string text)
        {
            // Enter keeps the field selected; clicking elsewhere moves the selection, so only Enter sends.
            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == _chatInput.gameObject) SendChat();
        }

        private void SendChat()
        {
            string text = _chatInput.text?.Trim();
            if (string.IsNullOrEmpty(text) || !Multiplayer.IsReady) return;

            var result = Multiplayer.Events.Send(chatEvent, text);
            if (result.IsFailure)
            {
                ShowToast(result.Error.Message, true);
                return;
            }

            _chatInput.text = string.Empty;
            _chatInput.ActivateInputField();
        }

        private async void QuickMatch() =>
            await Run(() => Multiplayer.Session.QuickMatchAsync(ParseProperties(matchProperties)));

        private async void CreateRoom()
        {
            string name = _roomName.text?.Trim();
            var options = new RoomOptions
            {
                Name = string.IsNullOrEmpty(name) ? $"room-{UnityEngine.Random.Range(1000, 10000)}" : name
            };

            var properties = ParseProperties(matchProperties);
            if (properties != null)
                foreach (var pair in properties) options.Properties[pair.Key] = pair.Value;

            await Run(() => Multiplayer.Session.CreateRoomAsync(options));
        }

        private async void CreatePrivateRoom() => await Run(() => Multiplayer.Session.CreatePrivateAsync());

        private async void JoinByCode() => await Run(() => Multiplayer.Session.JoinByCodeAsync(_code.text));

        private async void JoinRoom(string roomName) => await Run(() => Multiplayer.Session.JoinAsync(roomName));

        private async void Leave()
        {
            if (Multiplayer.IsReady) await Multiplayer.Session.LeaveAsync();
        }

        private async void OpenBrowser()
        {
            if (!Multiplayer.IsReady) return;

            _browsing = true;
            UIFactory.Clear(_roomList);
            _ui.AddLabel(_roomList, "Looking for rooms...", _ui.Theme.MutedText, TextAnchor.MiddleCenter);
            Refresh();

            var result = await Multiplayer.Lobby.StartBrowsingAsync();
            if (result.IsSuccess || !_browsing) return;

            _browsing = false;
            Refresh();
            ShowToast(result.Error.Message, true);
        }

        private async void CloseBrowser()
        {
            _browsing = false;
            Refresh();
            if (Multiplayer.IsReady) await Multiplayer.Lobby.StopBrowsingAsync();
        }

        private void CopyCode()
        {
            if (!Multiplayer.IsReady || string.IsNullOrEmpty(Multiplayer.Session.Code)) return;

            GUIUtility.systemCopyBuffer = Multiplayer.Session.Code;
            ShowToast("Room code copied.", false);
        }

        private async Task Run(Func<Task> action)
        {
            if (!Multiplayer.IsReady) return;

            ApplyNickname();
            try
            {
                // Failures are reported through Session.Failed, which shows the toast.
                await action();
            }
            catch (Exception e)
            {
                ShowToast(e.Message, true);
            }
        }

        private void ApplyNickname()
        {
            string nickname = _nickname.text?.Trim();
            if (string.IsNullOrEmpty(nickname)) return;

            Multiplayer.Players.SetNickname(nickname);
            PlayerPrefs.SetString(NicknameKey, nickname);
        }

        private void ShowToast(string message, bool isError)
        {
            if (_toast == null) return;

            _toastLabel.text = message;
            _toastBackground.color = isError ? _ui.Theme.Danger : _ui.Theme.Success;
            _toast.SetActive(true);
            _toast.transform.SetAsLastSibling();
            _toastUntil = Time.unscaledTime + ToastSeconds;
        }

        internal static Dictionary<string, string> ParseProperties(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string part in text.Split(','))
            {
                int split = part.IndexOf('=');
                if (split <= 0) continue;

                string key = part.Substring(0, split).Trim();
                string value = part.Substring(split + 1).Trim();
                if (key.Length > 0) result[key] = value;
            }

            return result.Count > 0 ? result : null;
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem", typeof(EventSystem));
            Type module = null;
#if ENABLE_INPUT_SYSTEM
            module = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
#endif
            go.AddComponent(module ?? typeof(StandaloneInputModule));
        }
    }
}
