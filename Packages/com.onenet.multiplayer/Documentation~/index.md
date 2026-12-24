# Getting started

## 1. Pick a backend

Open **Tools > OneNet > Setup > Backend**. OneNet finds installed backends by itself:

| Backend | Use it for | Install |
|---|---|---|
| Photon Fusion 2 | Online play through Photon Cloud, matchmaking, voice | Asset Store, then App Id Fusion in Photon App Settings |
| Netcode for GameObjects | Host/client on LAN or a known IP | Package Manager > Netcode for GameObjects |
| Local | Offline testing in one process | Built in |

`auto` picks the best available one (Fusion, then NGO, then Local). See [backends.md](backends.md) for details.

## 2. Make the player prefab

1. Create a prefab for your player (a capsule is fine).
2. Add **Network Transform** to sync its movement.
3. Put your scripts on it, deriving from `NetBehaviour`.
4. Assign it in **Tools > OneNet > Settings > Player > Player Prefab**.

OneNet spawns one copy per player at `SpawnPoint` objects in the scene (or in a row if there are none).

```csharp
using OneNet;
using UnityEngine;

public class Mover : NetBehaviour
{
    private void Update()
    {
        if (!IsMine) return;   // only the owner moves its avatar
        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");
        transform.position += new Vector3(x, 0f, z) * (5f * Time.deltaTime);
    }
}
```

## 3. Join a session

Use the UI kit (**Tools > OneNet > Add Multiplayer UI**) or the API:

```csharp
await Multiplayer.Session.JoinOrCreateAsync("my-room");
await Multiplayer.Session.QuickMatchAsync();
var code = await Multiplayer.Session.CreatePrivateAsync();   // share code.Value
await Multiplayer.Session.JoinByCodeAsync("AB3K7Q");
await Multiplayer.Session.LeaveAsync();
```

## 4. Sync game state

- Movement: `NetworkTransform`.
- Values: `NetVar<T>` fields on a `NetBehaviour` (health, score, team). Only the owner can change them.
- One-off actions: `Multiplayer.Events.Send("jump")`.
- Extra objects (pickups, projectiles): a prefab with `NetworkEntity`, listed in **Settings > Objects > Prefabs**, spawned with `Multiplayer.Objects.Spawn`.

## 5. Test

- **Tools > OneNet > Test With Multiple Players**: builds the open scene and runs 2-4 players on one machine.
- Press **F3** in play mode for the diagnostics window (players, ping, traffic, objects, lag simulation).
- Fix everything the **Validation** tab reports.

Next: [API reference](api.md).
