using UnityEngine;

namespace OneNet
{
    internal static class OneNetBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitialize()
        {
            if (!OneNetSettings.GetOrDefault().General.AutoInitialize) return;
            Multiplayer.Initialize();
        }
    }
}
