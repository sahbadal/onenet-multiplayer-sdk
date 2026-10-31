using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneNet
{
    public interface IObjects
    {
        IReadOnlyCollection<NetworkEntity> All { get; }

        event Action<NetworkEntity> Spawned;
        event Action<NetworkEntity> Despawned;
        event Action<NetworkEntity, int> OwnerChanged;

        bool TryGet(uint networkId, out NetworkEntity entity);

        Result<NetworkEntity> Spawn(GameObject prefab, Vector3 position, Quaternion rotation);
        Result Despawn(NetworkEntity entity);
        Result RequestOwnership(NetworkEntity entity);
        Result TransferOwnership(NetworkEntity entity, int playerId);
    }
}
