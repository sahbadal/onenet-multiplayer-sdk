# API reference

Everything starts at the static `Multiplayer` class in the `OneNet` namespace. Most calls return `Result` or `Result<T>`; check `IsSuccess`, and read `Error` (an `ON-*` code with a fix hint) on failure.

## Lifecycle

| Member | Notes |
|---|---|
| `Multiplayer.IsReady` | True once OneNet has started (automatic at game start). |
| `Multiplayer.WhenReady(Action)` | Runs now if ready, otherwise once ready. Use it in `Start`. |
| `Multiplayer.OnReady`, `OnShutdown` | Events. |
| `Multiplayer.BackendId` | `"fusion"`, `"ngo"`, `"local"` or null. |
| `Multiplayer.Supports(BackendCapabilities)` | Feature check, for example `RoomList`. |
| `Multiplayer.GetNative<T>()` | The backend's own object (`NetworkRunner`, `NetworkManager`) for advanced use. |

## Session: `Multiplayer.Session`

| Member | Notes |
|---|---|
| `JoinOrCreateAsync(name = null)` | Random name if none. |
| `CreateAsync(name = null)`, `JoinAsync(name)` | |
| `CreateRoomAsync(RoomOptions)` | `Name`, `IsVisible`, `MaxPlayers`, `Properties`. |
| `QuickMatchAsync(filters = null, createIfNone = true)` | Joins a room whose properties match `filters`. |
| `CreatePrivateAsync()` | Returns a 6-character code; the room is hidden. |
| `JoinByCodeAsync(code)` | Case-insensitive. |
| `LeaveAsync()` | |
| `State`, `IsConnected`, `Name`, `Code`, `IsHost`, `LocalPlayerId`, `Players` | |
| Events | `StateChanged`, `Joined`, `Reconnected`, `Left`, `Failed`, `PlayerJoined`, `PlayerLeft` |

## Lobby: `Multiplayer.Lobby`

`IsSupported`, `IsBrowsing`, `Rooms` (`RoomInfo`: `Name`, `PlayerCount`, `MaxPlayers`, `IsOpen`, `IsFull`, `Properties`), `StartBrowsingAsync()`, `StopBrowsingAsync()`, event `RoomsChanged`.

## Players: `Multiplayer.Players`

| Member | Notes |
|---|---|
| `All`, `Local`, `Count`, `TryGet(id, out PlayerInfo)` | `PlayerInfo`: `Id`, `IsLocal`, `Nickname`, `Properties`, `GetProperty`, `Avatar`. |
| `SetNickname(string)` | 1-32 characters; works before joining. |
| `SetProperty(key, value)` | Up to 32 properties; `null` removes. |
| `SpawnLocalAvatar()`, `DespawnLocalAvatar()` | When Auto Spawn is off. |
| `SpawnPoints` | Set your own `ISpawnPointProvider`. |
| Events | `PlayerJoined`, `PlayerLeft`, `PlayerUpdated`, `AvatarSpawned`, `AvatarDespawned` |

Components: `NetworkPlayer` (added to avatars: `Info`, `PlayerId`, `IsLocal`), `SpawnPoint` (`Order`).

## Events: `Multiplayer.Events`

```csharp
Multiplayer.Events.Send("wave");                                   // everyone, including you
Multiplayer.Events.Send("chat", "hello", EventTarget.Others);
Multiplayer.Events.Send("hit", new HitData { Damage = 10 }, EventTarget.Player(targetId));
Multiplayer.Events.Send("pos", data, EventTarget.Host, DeliveryMode.Unreliable);

IDisposable sub = Multiplayer.Events.OnText("chat", (senderId, text) => { });
Multiplayer.Events.On<HitData>("hit", (senderId, hit) => { });
Multiplayer.Events.On("wave", message => { /* message.SenderId, message.Payload */ });
sub.Dispose();   // unsubscribe, for example in OnDestroy
```

Typed payloads implement `INetSerializable` (`Serialize(NetWriter)`, `Deserialize(NetReader)`). Limits come from **Settings > Events** (payload size, events per second). `SetFilter(Func<EventMessage, bool>)` can drop incoming events.

## Objects: `Multiplayer.Objects`

| Member | Notes |
|---|---|
| `Spawn(prefab, position, rotation)` | Prefab needs `NetworkEntity` on its root and must be in **Settings > Objects > Prefabs**. Returns `Result<NetworkEntity>`. |
| `Despawn(entity)` | Owner only. |
| `RequestOwnership(entity)`, `TransferOwnership(entity, playerId)` | |
| `All`, `TryGet(networkId, out entity)` | |
| Events | `Spawned`, `Despawned`, `OwnerChanged` |

`NetworkEntity`: `NetworkId`, `OwnerId`, `IsMine`, `IsSceneObject`, `Despawn()`, `RequestOwnership()`, `TransferOwnership(id)`. Inspector: Destroy With Owner, Allow Ownership Requests. Scene objects with `NetworkEntity` are owned by the session authority (lowest player id).

## Behaviours and synced values

```csharp
public class Health : NetBehaviour
{
    private readonly NetVar<int> _hp = new NetVar<int>(100);

    protected override void OnNetworkSpawned()
    {
        _hp.Changed += (oldValue, newValue) => Debug.Log($"HP {oldValue} -> {newValue}");
    }

    public void Damage(int amount)
    {
        if (IsMine) _hp.Value -= amount;
    }
}
```

`NetBehaviour`: `IsMine`, `OwnerId`, `Identity`, `IsNetworkSpawned`, overrides `OnNetworkSpawned`, `OnNetworkDespawned`, `OnOwnerChanged(previous, next)`.

`NetVar<T>` types: `bool`, `byte`, `int`, `uint`, `long`, `float`, `double`, `string`, enums, `Vector2`, `Vector3`, `Quaternion`, `Color`, and `INetSerializable` types. Only the owner can write; late joiners receive current values.

`NetworkTransform`: Sync Position / Rotation / Scale, Use Local Space, Snap Distance, `Teleport(position, rotation)`. Rate and smoothing are in **Settings > Sync**.

## Voice: `Multiplayer.Voice`

`IsAvailable`, `IsConnected`, `Mode` (`VoiceActivation`, `PushToTalk`), `IsMuted`, `PushToTalk`, `IsTalking`, `IsSpeaking(playerId)`, `GetVolume`/`SetVolume(playerId, 0-1)`, `ConnectAsync()`, `DisconnectAsync()`, events `ConnectionChanged`, `SpeakingChanged`. Settings: **Settings > Voice** (enabled, auto connect, mute on start, push-to-talk key, spatial, max distance).

## Diagnostics: `Multiplayer.Diagnostics`

`Stats` (bytes and messages per second), `GetPing(playerId)`, `AveragePing`, `ServerPing`, `OverlayVisible`, `Simulation` (latency, jitter, packet loss; editor and development builds only).

## UI kit

`OneNet.UI.OneNetUI` component (**Tools > OneNet > Add Multiplayer UI**). Inspector: theme, title, show menu / room info / chat / voice, chat event name, match properties (`key=value, key=value`). Styling: **Create > OneNet > UI Theme**. Needs Unity UI (uGUI).
