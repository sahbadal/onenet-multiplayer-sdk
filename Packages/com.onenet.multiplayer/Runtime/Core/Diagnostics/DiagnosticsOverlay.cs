using UnityEngine;

namespace OneNet
{
    [AddComponentMenu("")]
    internal sealed class DiagnosticsOverlay : MonoBehaviour
    {
        private const int WindowId = 0x4F4E45;
        private const float WindowWidth = 340f;
        private const float LabelWidth = 95f;
        private const float GraphHeight = 46f;
        private const int MaxListedObjects = 50;

        private static readonly string[] Tabs = { "Overview", "Players", "Network", "Objects", "Simulation" };
        private static readonly Color Good = new Color(0.35f, 0.85f, 0.45f);
        private static readonly Color Warn = new Color(0.95f, 0.75f, 0.25f);
        private static readonly Color Bad = new Color(0.95f, 0.35f, 0.35f);

        private DiagnosticsService _service;
        private KeyCode _key;
        private Rect _window = new Rect(10f, 10f, WindowWidth, 10f);
        private bool _positioned;
        private bool _collapsed;
        private int _tab;
        private Vector2 _objectsScroll;

        private Texture2D _background;
        private Texture2D _white;
        private GUIStyle _windowStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _mutedStyle;

        internal static DiagnosticsOverlay Create(DiagnosticsService service, KeyCode key)
        {
            var go = new GameObject("[OneNet] Diagnostics");
            DontDestroyOnLoad(go);

            var overlay = go.AddComponent<DiagnosticsOverlay>();
            overlay._service = service;
            overlay._key = key;
            return overlay;
        }

        internal void Release()
        {
            if (this != null) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_background != null) Destroy(_background);
            if (_white != null) Destroy(_white);
        }

        // IMGUI key events work with both the old and the new Input System, so no input package is needed.
        private void OnGUI()
        {
            if (_service == null) return;

            var current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == _key)
            {
                _service.OverlayVisible = !_service.OverlayVisible;
                current.Use();
            }

            if (!_service.OverlayVisible) return;

            EnsureStyles();

            float scale = UiScale();
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            float screenWidth = Screen.width / scale;
            float screenHeight = Screen.height / scale;
            if (!_positioned)
            {
                _window.x = screenWidth - WindowWidth - 10f;
                _window.y = 10f;
                _positioned = true;
            }

            // A small height lets GUILayout shrink the window to its content, for example when collapsed.
            _window.height = 10f;
            _window = GUILayout.Window(WindowId, _window, DrawWindow, $"OneNet {OneNetInfo.Version}", _windowStyle,
                GUILayout.Width(WindowWidth));
            _window.x = Mathf.Clamp(_window.x, 0f, Mathf.Max(0f, screenWidth - _window.width));
            _window.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, screenHeight - 30f));

            GUI.matrix = previousMatrix;
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(_service.StatusLine(), _mutedStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(_collapsed ? "+" : "-", GUILayout.Width(24f))) _collapsed = !_collapsed;
            if (GUILayout.Button("x", GUILayout.Width(24f))) _service.OverlayVisible = false;
            GUILayout.EndHorizontal();

            if (!_collapsed)
            {
                _tab = GUILayout.Toolbar(_tab, Tabs);
                GUILayout.Space(6f);

                switch (_tab)
                {
                    case 0: DrawOverview(); break;
                    case 1: DrawPlayers(); break;
                    case 2: DrawNetwork(); break;
                    case 3: DrawObjects(); break;
                    case 4: DrawSimulation(); break;
                }

                GUILayout.Space(4f);
                GUILayout.Label($"{_key} to hide. Drag the title bar to move.", _mutedStyle);
            }

            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
        }

        private void DrawOverview()
        {
            Row("Backend", _service.BackendId ?? "none");

            var session = _service.Session;
            if (session != null)
            {
                Row("Session", session.Name != null ? $"{session.State}  '{session.Name}'" : session.State.ToString());
                if (!string.IsNullOrEmpty(session.Code)) Row("Room code", session.Code);
                Row("Players", session.IsHost ? $"{session.Players.Count}  (you are host)" : session.Players.Count.ToString());
            }

            int ping = _service.AveragePing;
            Row("Player ping", ping < 0 ? "-" : $"{ping} ms", ping < 0 ? (Color?)null : PingColor(ping));
            int serverPing = _service.ServerPing;
            if (serverPing >= 0) Row("Server ping", $"{serverPing} ms", ServerPingColor(serverPing));
            DrawPingGraph();

            var stats = _service.Stats;
            Row("In", $"{DiagnosticsService.FormatBytes(stats.BytesReceivedPerSecond)}/s");
            Row("Out", $"{DiagnosticsService.FormatBytes(stats.BytesSentPerSecond)}/s");

            var simulation = _service.Simulation;
            if (_service.IsSimulating)
            {
                Row("Simulation", $"{simulation.LatencyMs} ms ±{simulation.JitterMs}, {simulation.PacketLossPercent:0.#}% loss", Warn);
            }
        }

        private void DrawPlayers()
        {
            var players = _service.Players;
            if (players == null || players.Count == 0)
            {
                GUILayout.Label("Not in a session.", _mutedStyle);
                return;
            }

            foreach (var player in players.All)
            {
                string name = player.IsLocal ? $"{player.Nickname} (you)" : player.Nickname;
                int ping = player.IsLocal ? -1 : _service.GetPing(player.Id);
                Row($"#{player.Id}", ping < 0 ? name : $"{name}   {ping} ms", ping < 0 ? (Color?)null : PingColor(ping));
            }
        }

        private void DrawNetwork()
        {
            var stats = _service.Stats;
            Row("In", $"{DiagnosticsService.FormatBytes(stats.BytesReceivedPerSecond)}/s   {stats.MessagesReceivedPerSecond:0} msg/s");
            Row("Out", $"{DiagnosticsService.FormatBytes(stats.BytesSentPerSecond)}/s   {stats.MessagesSentPerSecond:0} msg/s");
            Row("Received", $"{DiagnosticsService.FormatBytes(stats.BytesReceived)}  ({stats.MessagesReceived} msg)");
            Row("Sent", $"{DiagnosticsService.FormatBytes(stats.BytesSent)}  ({stats.MessagesSent} msg)");
        }

        private void DrawObjects()
        {
            var objects = _service.Objects;
            if (objects == null)
            {
                GUILayout.Label("Objects are not available.", _mutedStyle);
                return;
            }

            Row("Objects", objects.All.Count.ToString());
            if (objects.All.Count == 0) return;

            _objectsScroll = GUILayout.BeginScrollView(_objectsScroll, GUILayout.Height(160f));
            int shown = 0;
            foreach (var entity in objects.All)
            {
                if (entity == null) continue;
                if (shown++ >= MaxListedObjects)
                {
                    GUILayout.Label($"... and {objects.All.Count - MaxListedObjects} more", _mutedStyle);
                    break;
                }

                string owner = entity.IsMine ? "you" : $"#{entity.OwnerId}";
                string kind = entity.IsSceneObject ? "scene" : "spawned";
                GUILayout.Label($"{entity.NetworkId:X8}  {entity.name}  ({kind}, owner {owner})", _labelStyle);
            }
            GUILayout.EndScrollView();
        }

        private void DrawSimulation()
        {
            var simulation = _service.Simulation;
            if (simulation == null)
            {
                GUILayout.Label("Simulation is only available in the editor and development builds.", _mutedStyle);
                return;
            }

            simulation.Enabled = GUILayout.Toggle(simulation.Enabled, " Simulate a bad network");

            bool wasEnabled = GUI.enabled;
            GUI.enabled = simulation.Enabled;
            simulation.LatencyMs = Mathf.RoundToInt(Slider("Latency", simulation.LatencyMs, 0f, 1000f, "ms"));
            simulation.JitterMs = Mathf.RoundToInt(Slider("Jitter", simulation.JitterMs, 0f, 500f, "ms"));
            simulation.PacketLossPercent = Slider("Packet loss", simulation.PacketLossPercent, 0f, 100f, "%");
            GUI.enabled = wasEnabled;

            if (GUILayout.Button("Reset to settings")) simulation.ResetToSettings();
            GUILayout.Label("Only affects this client. Changes are not saved.", _mutedStyle);
        }

        private void DrawPingGraph()
        {
            var history = _service.PingHistory;
            var area = GUILayoutUtility.GetRect(WindowWidth - 24f, GraphHeight);

            var previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.06f);
            GUI.DrawTexture(area, _white);

            float max = 200f;
            foreach (float value in history)
                if (value > max) max = value;

            float barWidth = area.width / DiagnosticsService.PingHistoryLength;
            for (int i = 0; i < history.Count; i++)
            {
                float value = history[i];
                if (value < 0f) continue;

                float height = Mathf.Max(1f, area.height * Mathf.Clamp01(value / max));
                GUI.color = PingColor(Mathf.RoundToInt(value));
                GUI.DrawTexture(new Rect(area.x + i * barWidth, area.yMax - height, Mathf.Max(1f, barWidth - 1f), height), _white);
            }

            GUI.color = previousColor;
            GUI.Label(new Rect(area.x + 4f, area.y + 2f, 160f, 16f), $"ping, last 10 s (max {max:0} ms)", _mutedStyle);
        }

        private void Row(string name, string value, Color? color = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, _mutedStyle, GUILayout.Width(LabelWidth));

            var previous = GUI.contentColor;
            if (color.HasValue) GUI.contentColor = color.Value;
            GUILayout.Label(value, _labelStyle);
            GUI.contentColor = previous;

            GUILayout.EndHorizontal();
        }

        private float Slider(string name, float value, float min, float max, string unit)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, _mutedStyle, GUILayout.Width(LabelWidth));
            value = GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true));
            GUILayout.Label($"{value:0} {unit}", _labelStyle, GUILayout.Width(60f));
            GUILayout.EndHorizontal();
            return value;
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null) return;

            _background = SolidTexture(new Color(0.07f, 0.08f, 0.10f, 0.94f));
            _white = SolidTexture(Color.white);

            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                padding = new RectOffset(10, 10, 24, 10),
                border = new RectOffset(0, 0, 0, 0),
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            _windowStyle.normal.background = _background;
            _windowStyle.onNormal.background = _background;
            _windowStyle.normal.textColor = Color.white;
            _windowStyle.onNormal.textColor = Color.white;

            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            _labelStyle.normal.textColor = new Color(0.92f, 0.92f, 0.95f);

            _mutedStyle = new GUIStyle(_labelStyle) { fontSize = 11 };
            _mutedStyle.normal.textColor = new Color(0.65f, 0.67f, 0.72f);
        }

        private static Texture2D SolidTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private static Color PingColor(int ping) => ping < 150 ? Good : ping < 300 ? Warn : Bad;

        private static Color ServerPingColor(int ping) => ping < 80 ? Good : ping < 150 ? Warn : Bad;

        private static float UiScale()
        {
            float dpi = Screen.dpi;
            return dpi > 0f ? Mathf.Clamp(dpi / 110f, 1f, 3f) : 1f;
        }
    }
}
