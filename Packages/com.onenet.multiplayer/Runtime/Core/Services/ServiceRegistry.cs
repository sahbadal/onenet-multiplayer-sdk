using System;
using System.Collections.Generic;

namespace OneNet
{
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            if (_services.ContainsKey(typeof(T)))
                throw new InvalidOperationException($"Service {typeof(T).Name} is already registered.");

            _services.Add(typeof(T), service);
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var value))
            {
                service = (T)value;
                return true;
            }

            service = null;
            return false;
        }

        public T Get<T>() where T : class
        {
            if (TryGet<T>(out var service)) return service;
            throw new InvalidOperationException($"Service {typeof(T).Name} is not registered.");
        }

        public bool Contains<T>() where T : class => _services.ContainsKey(typeof(T));

        internal void Clear() => _services.Clear();
    }
}
