using System;
using System.Collections.Generic;

namespace OneNet
{
    internal sealed class RateLimiter
    {
        private readonly Func<int> _limitPerSecond;
        private readonly Dictionary<int, Window> _windows = new Dictionary<int, Window>();

        public RateLimiter(Func<int> limitPerSecond)
        {
            _limitPerSecond = limitPerSecond;
        }

        public bool TryAcquire(int key, float now)
        {
            if (!_windows.TryGetValue(key, out var window) || now - window.Start >= 1f)
                window = new Window(now, 0);

            if (window.Count >= _limitPerSecond())
            {
                _windows[key] = window;
                return false;
            }

            _windows[key] = new Window(window.Start, window.Count + 1);
            return true;
        }

        public void Clear() => _windows.Clear();

        private readonly struct Window
        {
            public readonly float Start;
            public readonly int Count;

            public Window(float start, int count)
            {
                Start = start;
                Count = count;
            }
        }
    }
}
