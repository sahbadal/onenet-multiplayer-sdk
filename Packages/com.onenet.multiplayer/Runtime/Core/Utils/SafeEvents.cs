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

        public static void Invoke<T1, T2>(Action<T1, T2> evt, T1 arg1, T2 arg2)
        {
            if (evt == null) return;
            foreach (Action<T1, T2> handler in evt.GetInvocationList())
            {
                try
                {
                    handler(arg1, arg2);
                }
                catch (Exception e)
                {
                    Log.Error($"Handler {handler.Method.Name} threw: {e}");
                }
            }
        }
    }
}
