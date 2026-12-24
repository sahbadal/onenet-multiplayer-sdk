# Troubleshooting

Every OneNet error has a stable code and a fix hint, for example `ON-SESSION-006: The room does not exist or is closed. Fix: ...`. Setup problems also appear in **Tools > OneNet > Setup > Validation**, most with a one-click fix.

## Common problems

| Symptom | Fix |
|---|---|
| Two players never see each other | Set a fixed region in Settings > Session (both must match). |
| Remote players don't move | Add `NetworkTransform` to the player prefab; move only when `IsMine`. |
| Spawned object only appears locally | Add `NetworkEntity` to the prefab root and list it in Settings > Objects > Prefabs. Spawn with `Multiplayer.Objects.Spawn`, not `Instantiate`. |
| `NetVar` change is ignored with a warning | Only the owner can write. Check `IsMine`. |
| A second game window freezes when unfocused | Enable Run In Background (the Validation tab offers a fix). |
| Editor lags behind a build while testing | Edit > Preferences > General > Interaction Mode > No Throttling. |
| Voice: "Regions mismatch" | Make the Voice app's region filter include your OneNet region. |
| Voice buttons missing | Voice needs Fusion plus Photon Voice, and Settings > Voice > Enabled. |

## Runtime error codes

| Code | Meaning |
|---|---|
| ON-CORE-001 | Used before OneNet was ready. Use `Multiplayer.WhenReady`. |
| ON-CORE-002 | No backend is active. |
| ON-CORE-003 | Settings asset missing; open the Setup window once. |
| ON-CORE-004 | Invalid argument; see the detail text. |
| ON-CORE-005 | Not supported by the current backend. |
| ON-SESSION-001 | A session is already active or starting. |
| ON-SESSION-002 | Not in a session. |
| ON-SESSION-003 | Invalid session name or room code. |
| ON-SESSION-004 | Connecting timed out. |
| ON-SESSION-005 | Room is full. |
| ON-SESSION-006 | Room not found. |
| ON-SESSION-007 | Could not connect. |
| ON-SESSION-008 | Authentication failed. |
| ON-SESSION-009 | Cancelled. |
| ON-SESSION-010 | Disconnected (detail has the reason). |
| ON-SESSION-011 | Room name already taken. |
| ON-PLAYER-001 | Player prefab not assigned. |
| ON-PLAYER-002 | Unknown player id. |
| ON-RPC-001 | Empty event name. |
| ON-RPC-002 | Event payload too large. |
| ON-RPC-003 | Events can't be sent (not in a session). |
| ON-RPC-004 | Too many events per second. |
| ON-OBJECT-001 | Prefab not in the network prefab list. |
| ON-OBJECT-002 | Prefab has no `NetworkEntity` on its root. |
| ON-OBJECT-003 | Only the owner can do that. |
| ON-OBJECT-004 | Object is not spawned on the network. |
| ON-OBJECT-005 | Object doesn't allow ownership requests. |
| ON-VOICE-001 | Voice not available (disabled or no backend for this network backend). |
| ON-VOICE-002 | Voice could not connect. |

Codes starting with `ON-SETUP-` come from the Validation tab and explain themselves there.

## Getting help

Run **Tools > OneNet > Copy Project Report** and attach it to your bug report. It contains your backend, key settings and current validation issues, and no App IDs.
