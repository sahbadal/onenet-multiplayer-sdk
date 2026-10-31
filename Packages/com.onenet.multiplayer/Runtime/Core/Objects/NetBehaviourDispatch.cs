using UnityEngine;

namespace OneNet
{
    internal static class NetBehaviourDispatch
    {
        // The index of each behaviour must match on every client, so the same hierarchy order is used everywhere.
        public static void Spawned(GameObject go)
        {
            if (go == null) return;
            var behaviours = go.GetComponentsInChildren<NetBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++) behaviours[i].InvokeSpawned(i);
        }

        public static void Despawned(GameObject go)
        {
            if (go == null) return;
            foreach (var behaviour in go.GetComponentsInChildren<NetBehaviour>(true)) behaviour.InvokeDespawned();
        }

        public static void OwnerChanged(GameObject go, int previousOwner, int newOwner)
        {
            if (go == null) return;
            foreach (var behaviour in go.GetComponentsInChildren<NetBehaviour>(true))
                behaviour.InvokeOwnerChanged(previousOwner, newOwner);
        }
    }
}
