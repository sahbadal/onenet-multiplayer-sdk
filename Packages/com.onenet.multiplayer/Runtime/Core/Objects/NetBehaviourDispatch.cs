using UnityEngine;

namespace OneNet
{
    internal static class NetBehaviourDispatch
    {
        public static void Spawned(GameObject go)
        {
            if (go == null) return;
            foreach (var behaviour in go.GetComponentsInChildren<NetBehaviour>(true)) behaviour.InvokeSpawned();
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
