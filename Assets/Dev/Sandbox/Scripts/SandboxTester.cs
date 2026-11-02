using System.Collections.Generic;
using OneNet;
using UnityEngine;

public class SandboxTester : MonoBehaviour
{
    [SerializeField] private string roomName = "sandbox";

    [Tooltip("Leave empty to use 'Editor' in the editor and a random name in builds.")]
    [SerializeField] private string nicknameOverride;

    [SerializeField] private bool joinOnStart;
    [SerializeField] private GameObject boxPrefab;

    private string _nickname;
    private string _status = "Waiting for OneNet...";

    private void Start()
    {
        _nickname = !string.IsNullOrEmpty(nicknameOverride)
            ? nicknameOverride
            : Application.isEditor ? "Editor" : $"Build-{Random.Range(100, 1000)}";

        Multiplayer.WhenReady(() =>
        {
            Multiplayer.Players.SetNickname(_nickname);
            Multiplayer.Session.StateChanged += state => _status = $"Session: {state}";
            Multiplayer.Session.Failed += error => Debug.LogWarning($"[Sandbox] {error}");
            Multiplayer.Players.PlayerJoined += player => Debug.Log($"[Sandbox] Joined: {player}");
            Multiplayer.Players.PlayerLeft += player => Debug.Log($"[Sandbox] Left: {player}");
            Multiplayer.Events.OnText("chat", (sender, text) => Debug.Log($"[Sandbox] Player {sender}: {text}"));
            Multiplayer.Lobby.RoomsChanged += rooms => Debug.Log($"[Sandbox] Room list: {rooms.Count} room(s)");

            _status = "Ready";
            if (joinOnStart) Join();
        });
    }

    private async void Join()
    {
        var result = await Multiplayer.Session.JoinOrCreateAsync(roomName);
        Debug.Log($"[Sandbox] Join: {result}");
    }

    private async void JoinRoom(string name)
    {
        var result = await Multiplayer.Session.JoinAsync(name);
        Debug.Log($"[Sandbox] Join {name}: {result}");
    }

    private async void QuickMatch()
    {
        var filters = new Dictionary<string, string> { ["mode"] = "sandbox" };
        var result = await Multiplayer.Session.QuickMatchAsync(filters);
        Debug.Log($"[Sandbox] Quick match: {result}, room: {Multiplayer.Session.Name}");
    }

    private async void Browse()
    {
        var result = await Multiplayer.Lobby.StartBrowsingAsync();
        Debug.Log($"[Sandbox] Browse: {result}");
    }

    private async void Leave() => await Multiplayer.Session.LeaveAsync();

    private void SpawnBox()
    {
        var position = new Vector3(Random.Range(-4f, 4f), 0.5f, Random.Range(2f, 6f));
        var result = Multiplayer.Objects.Spawn(boxPrefab, position, Quaternion.identity);
        if (result.IsFailure) Debug.LogWarning($"[Sandbox] Spawn failed: {result.Error}");
    }

    private void TakeAllBoxes()
    {
        foreach (var entity in new List<NetworkEntity>(Multiplayer.Objects.All))
            if (!entity.IsMine && !entity.IsSceneObject) entity.RequestOwnership();
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 300, 560), GUI.skin.box);
        GUILayout.Label($"{_nickname}  |  {_status}");

        if (!Multiplayer.IsReady)
        {
            GUILayout.EndArea();
            return;
        }

        var session = Multiplayer.Session;
        GUILayout.Label($"Backend: {Multiplayer.BackendId}");
        GUILayout.Label($"Room: {session.Name ?? "-"}   Players: {Multiplayer.Players.Count}   Objects: {Multiplayer.Objects.All.Count}");

        if (!session.IsConnected)
        {
            roomName = GUILayout.TextField(roomName);
            if (GUILayout.Button("Join Or Create")) Join();
            if (GUILayout.Button("Quick Match (mode=sandbox)")) QuickMatch();

            var lobby = Multiplayer.Lobby;
            if (lobby.IsSupported && !lobby.IsBrowsing && GUILayout.Button("Browse Rooms")) Browse();
            if (lobby.IsBrowsing)
            {
                GUILayout.Label($"Rooms ({lobby.Rooms.Count}):");
                foreach (var room in lobby.Rooms)
                    if (GUILayout.Button($"Join {room}")) JoinRoom(room.Name);
            }
        }
        else
        {
            if (GUILayout.Button("Send Chat")) Multiplayer.Events.Send("chat", $"Hello from {_nickname}");
            if (GUILayout.Button("Set Random Color"))
                Multiplayer.Players.SetProperty("color", ColorUtility.ToHtmlStringRGB(Random.ColorHSV()));
            if (boxPrefab != null && GUILayout.Button("Spawn Box")) SpawnBox();
            if (GUILayout.Button("Take All Boxes")) TakeAllBoxes();
            if (GUILayout.Button("Leave")) Leave();
        }

        GUILayout.Label("WASD move, H lose health, F3 diagnostics");
        foreach (var player in Multiplayer.Players.All)
            GUILayout.Label($"- {player}  {player.GetProperty("color", "")}");

        GUILayout.EndArea();
    }
}
