using System;

namespace OneNet
{
    internal static class SafeEvents
    {
        private static readonly ModuleLog Log = new ModuleLog("Events");

        public static void Invoke(Action evt)
        {
            if (evt == null) return;
            foreach (Action handler in evt.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch (Exception e)
                {
                    Log.Error($"Handler {handler.Method.Name} threw: {e}");
                }
            }
        }

        public static void Invoke<T>(Action<T> evt, T arg)
        {
            if (evt == null) return;
            foreach (Action<T> handler in evt.GetInvocationList())
            {
                try
                {
                    handler(arg);
                }
                catch (Exception e)
                {
                    Log.Error($"Handler {handler.Method.Name} threw: {e}");
                }
            }
        }
    }
}
