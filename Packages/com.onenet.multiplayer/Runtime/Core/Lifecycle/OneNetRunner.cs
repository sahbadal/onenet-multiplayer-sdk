using UnityEngine;

namespace OneNet
{
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-10000)]
    internal sealed class OneNetRunner : MonoBehaviour
    {
        private bool _released;

        internal static OneNetRunner Create()
        {
            var go = new GameObject("[OneNet]");
            DontDestroyOnLoad(go);
            return go.AddComponent<OneNetRunner>();
        }

        internal void Release()
        {
            _released = true;
            if (this != null) Destroy(gameObject);
        }

        private void Update() => Multiplayer.Tick(Time.deltaTime);

        private void OnApplicationQuit() => Multiplayer.Shutdown();

        // If the runner is destroyed by hand, stop the runtime instead of leaving it without ticks.
        private void OnDestroy()
        {
            if (!_released) Multiplayer.Shutdown();
        }
    }
}
