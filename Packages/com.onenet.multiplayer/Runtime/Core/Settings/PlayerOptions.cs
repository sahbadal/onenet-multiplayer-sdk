using System;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class PlayerOptions
    {
        [Tooltip("Spawned for every player that joins. Do not place it in the scene.")]
        [SerializeField] internal GameObject playerPrefab;

        [SerializeField] internal bool autoSpawn = true;
        [SerializeField] internal bool autoDespawn = true;

        public GameObject PlayerPrefab => playerPrefab;
        public bool AutoSpawn => autoSpawn;
        public bool AutoDespawn => autoDespawn;
    }
}
