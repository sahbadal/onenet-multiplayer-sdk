# Changelog

## [0.1.0] - Unreleased
### Added
- Package skeleton with Core, Editor, Local transport and test assemblies.
- `OneNetLog` logger with levels, module prefix, replaceable sink, and `ModuleLog` helper.
- `OneNetError` + `OneNetErrors` catalog with stable `ON-AREA-000` codes and fix hints.
- `Result` / `Result<T>` types for failures without exceptions.
- `OneNetSettings` asset, auto-created at `Assets/OneNet/`; added to Preloaded Assets only during builds.
- Project Settings page (`Project Settings > OneNet`) and `Tools > OneNet > Settings` menu.
- Auto bootstrap before first scene load; no scene object required.
- `Multiplayer` facade: `IsReady`, `OnReady`, `OnShutdown`, `WhenReady`, `Initialize`, `Shutdown`.
- Module lifecycle (`IOneNetModule`, `IOneNetTickable`) and `ServiceRegistry`.
- Backend abstraction: `INetworkBackend`, `IBackendFactory`, `BackendCapabilities`.
- `BackendRegistry` with auto-discovery via `[OneNetBackend]` and priority-based `auto` selection.
- `Multiplayer.BackendId`, `Multiplayer.Supports(...)`, `Multiplayer.GetNative<T>()`.
- Local backend: offline in-process rooms, players, host migration and targeted messages.
- Error `ON-SESSION-011` (room already exists).
- `Multiplayer.Session`: join/create/leave, private room codes, connect timeout, auto-reconnect, player list and events.
- `NetWriter` / `NetReader` binary serializer (varint, zigzag, UTF-8, Unity vectors) and `INetSerializable`.
- Internal message router with per-system channels.
- `Multiplayer.Events`: targeted sends (All/Others/Host/Player), text and typed payloads, multiple subscribers, size limit, rate limit and filter hook.
- `Multiplayer.Players`: player list, local player, nickname and properties sync, auto spawn/despawn of the player prefab.
- `NetworkPlayer` component on avatars, `SpawnPoint` component and `ISpawnPointProvider`.
- Photon Fusion 2 adapter (Shared mode): sessions, players and messaging over Fusion reliable data.
- Editor backend detector that sets `ONENET_FUSION` automatically when Fusion is installed.
- `NetworkTransform` component: owner-driven position/rotation/scale sync with snapshot interpolation, keyframes, send-rate limit, change thresholds and teleport.
- `INetworkIdentity` interface; `NetworkPlayer` implements it.
- Sync settings section (send rate, interpolation delay, keyframe interval, thresholds).
- `Multiplayer.Objects` and `NetworkEntity`: spawn/despawn registered prefabs, late-join replay, scene objects with deterministic ids.
- Ownership: request, transfer, owner-leave handling (destroy or authority takeover), authority = lowest player id.
- `NetBehaviour` base class with `OnNetworkSpawned`, `OnNetworkDespawned`, `OnOwnerChanged` and `IsMine` (works on avatars and objects).
- Objects settings section (network prefab list) and `ON-OBJECT-*` errors.
- `NetVar<T>` synced variables on `NetBehaviour`: owner-only writes, change batching, late-join replay, `Changed` events, `INetSerializable` support.
- Setup Window (`Tools > OneNet > Setup`): status cards, backend selection, validation with fixes, settings editor; opens once per project.
- Extensible validation framework (`IValidationRule`) with core rules for backend, player prefab, network prefabs, sync and scene setup.
- `Multiplayer.Lobby`: live room list (open, visible, non-full rooms) through the optional `IRoomListBackend`.
- `Session.QuickMatchAsync` with property filters and `Session.CreateRoomAsync(RoomOptions)`; reconnects return to the same room.
- Local and Fusion backends support room lists, random matchmaking and room properties.
