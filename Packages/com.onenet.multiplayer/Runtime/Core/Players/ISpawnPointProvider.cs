using UnityEngine;

namespace OneNet
{
    public interface ISpawnPointProvider
    {
        Pose GetSpawnPose(PlayerInfo player);
    }
}
