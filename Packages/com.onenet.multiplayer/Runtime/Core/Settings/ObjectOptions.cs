using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneNet
{
    [Serializable]
    public sealed class ObjectOptions
    {
        [Tooltip("Prefabs that can be spawned with Multiplayer.Objects.Spawn. Each needs a NetworkEntity on its root and a unique name.")]
        [SerializeField] internal List<GameObject> prefabs = new List<GameObject>();

        public IReadOnlyList<GameObject> Prefabs => prefabs;

        internal void Sanitize()
        {
            prefabs ??= new List<GameObject>();
        }
    }
}
