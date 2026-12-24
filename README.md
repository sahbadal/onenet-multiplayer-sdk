# OneNet Multiplayer

One multiplayer API for Unity, whatever networking backend you use. Write your game once against `Multiplayer`, then run it on Photon Fusion 2, Netcode for GameObjects, or fully offline, without changing game code.

## Features

- **Zero setup**: OneNet starts by itself; settings are created automatically; a Setup window checks your project and fixes common mistakes.
- **Sessions**: join or create, quick match with filters, private rooms with codes, room browser, auto reconnect.
- **Players**: player list, nicknames, custom properties, automatic avatar spawning at spawn points.
- **Sync**: `NetworkTransform` with interpolation, `NetVar<T>` synced variables, network objects with ownership.
- **Events**: send text or typed data to everyone, others, the host or one player.
- **Voice**: mute, push-to-talk, speaking indicators, spatial voice (Photon Voice on Fusion).
- **UI kit**: menu, room browser, room panel, chat and error messages in one component.
- **Tools**: F3 diagnostics window with ping and lag simulation, one-click multi-player testing.

## Requirements

- Unity 2022.3 or newer.
- At least one backend for online play: Photon Fusion 2 (2.1+) or Netcode for GameObjects. Without one, OneNet runs on its offline Local backend.

## Quick start

1. Add the package to your project.
2. Open **Tools > OneNet > Setup**. Pick a backend and follow the Validation tab until it is green.
3. Add **Tools > OneNet > Add Multiplayer UI** to your scene, or call the API yourself:

```csharp
using OneNet;
using UnityEngine;

public class Lobby : MonoBehaviour
{
    private void Start()
    {
        Multiplayer.WhenReady(async () =>
        {
            Multiplayer.Players.SetNickname("Alice");
            var result = await Multiplayer.Session.QuickMatchAsync();
            if (result.IsFailure) Debug.LogWarning(result.Error);
        });
    }
}
```

4. Press **Tools > OneNet > Test With Multiple Players > Build & Play** to play with two players on one machine.

Or import **Samples > Quick Start** from the Package Manager for a ready-made scene.

## Documentation

- [Getting started](Packages/com.onenet.multiplayer/Documentation~/index.md)
- [API reference](Packages/com.onenet.multiplayer/Documentation~/api.md)
- [Backends: Fusion, Photon Voice, Netcode for GameObjects, Local](Packages/com.onenet.multiplayer/Documentation~/backends.md)
- [Troubleshooting and error codes](Packages/com.onenet.multiplayer/Documentation~/troubleshooting.md)

Reporting a problem? **Tools > OneNet > Copy Project Report** copies your OneNet setup and validation results.

## License

MIT. See [LICENSE](LICENSE).
