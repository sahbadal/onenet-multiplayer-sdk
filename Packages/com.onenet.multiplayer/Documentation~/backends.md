# Backends

Game code never changes between backends. Choose one in **Tools > OneNet > Setup > Backend**; `auto` picks the highest available (Fusion 100, NGO 50, Local 0).

## Photon Fusion 2

1. Import Photon Fusion 2 (2.1 or newer) from the Asset Store.
2. Create a Fusion app in the Photon Dashboard and paste it into **App Id Fusion** (Tools > Fusion > Realtime Settings).
3. OneNet adds `ONENET_FUSION` by itself and its adapter compiles. Nothing else to configure.

Notes:
- Shared mode. Small messages go as Fusion RPCs (real unreliable delivery); large ones use Fusion data streaming.
- Set a fixed region in **Settings > Session > Region** (for example `asia`, `eu`, `us`). With `auto`, two players can land in different regions and never meet. The Validation tab reminds you.
- Player-to-player ping includes the relay, so it is roughly twice the server ping shown in the F3 window.

## Photon Voice (with Fusion)

1. **Tools > Fusion > Fusion Hub > Addons > Photon Voice > Install**.
2. Create a Voice app in the Photon Dashboard and paste it into **App Id Voice**.
3. Turn on **Settings > Voice > Enabled**. OneNet adds `ONENET_PHOTON_VOICE` by itself.
4. If **Network Project Config > Assemblies To Weave** lists `PhotonVoice.Fusion` with a red "does not allow unsafe code" mark, remove that entry. OneNet does not need it.
5. The Voice app's **Regions Filter** in the dashboard must include the region you set in OneNet. A "Regions mismatch" error means they differ.

Voice is linked to OneNet players, not Fusion NetworkObjects, so any avatar works.

## Netcode for GameObjects

1. Install **Netcode for GameObjects** from the Package Manager.
2. **Setup > Backend > Netcode for GameObjects > Use**.

How it maps:
- One player hosts; everyone else joins that host. `JoinOrCreate` and Quick Match try to join for a moment and host if nobody answers.
- Address: a session name like `192.168.1.20:7777` connects there. Otherwise `NgoAddress.Host` and `NgoAddress.Port` are used (default `127.0.0.1:7777`).
- Clients talk through the host, which stamps the real sender on every message.
- Max players is enforced with connection approval. NGO scene management is turned off; load scenes yourself.
- Not available on NGO yet: room browser, room codes across the internet, voice.

## Local

Offline, in one process. Used automatically when no other backend is available and by OneNet's own tests. Supports rooms, host migration and the room browser.

## Writing an adapter

Implement `INetworkBackend` (optionally `IRoomListBackend`, `IServerRttProvider`) and an `IBackendFactory` marked with `[OneNetBackend]` and `[Preserve]`. Voice backends implement `IVoiceBackend` and `IVoiceBackendFactory` with `[OneNetVoiceBackend]`.
