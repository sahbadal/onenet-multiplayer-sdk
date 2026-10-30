using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneNet
{
    public sealed class DefaultSpawnPointProvider : ISpawnPointProvider
    {
        public const float FallbackSpacing = 2f;

        public Pose GetSpawnPose(PlayerInfo player)
        {
            int index = Math.Max(0, player.Id - 1);
            var points = Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None);

            if (points.Length == 0)
                return new Pose(new Vector3(index * FallbackSpacing, 0f, 0f), Quaternion.identity);

            // Same order on every client, so a player gets the same point everywhere.
            Array.Sort(points, Compare);
            var point = points[index % points.Length].transform;
            return new Pose(point.position, point.rotation);
        }

        private static int Compare(SpawnPoint a, SpawnPoint b)
        {
            int byOrder = a.Order.CompareTo(b.Order);
            return byOrder != 0 ? byOrder : string.CompareOrdinal(a.name, b.name);
        }
    }
}
