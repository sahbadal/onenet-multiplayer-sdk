using System;
using System.Collections.Generic;

namespace OneNet
{
    public interface IPlayers
    {
        IReadOnlyCollection<PlayerInfo> All { get; }
        PlayerInfo Local { get; }
        int Count { get; }
        ISpawnPointProvider SpawnPoints { get; set; }

        event Action<PlayerInfo> PlayerJoined;
        event Action<PlayerInfo> PlayerLeft;
        event Action<PlayerInfo> PlayerUpdated;
        event Action<PlayerInfo> AvatarSpawned;
        event Action<PlayerInfo> AvatarDespawned;

        bool TryGet(int playerId, out PlayerInfo player);

        Result SetNickname(string nickname);
        Result SetProperty(string key, string value);
        Result SpawnLocalAvatar();
        Result DespawnLocalAvatar();
    }
}
