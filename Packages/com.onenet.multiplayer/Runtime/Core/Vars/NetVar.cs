using System;
using System.Collections.Generic;

namespace OneNet
{
    public abstract class NetVar
    {
        internal NetVarBinding Binding { get; set; }

        public bool IsBound => Binding != null;

        internal abstract void WriteValue(NetWriter writer);
        internal abstract void ReadValue(NetReader reader);
    }

    public sealed class NetVar<T> : NetVar
    {
        private static readonly ModuleLog Log = new ModuleLog("NetVar");

        private T _value;

        public NetVar(T initialValue = default)
        {
            if (!NetSerializer<T>.IsSupported)
            {
                throw new NotSupportedException(
                    $"NetVar<{typeof(T).Name}> is not supported. Use a primitive, string, enum, Vector2, Vector3, " +
                    "Quaternion, Color, or a type that implements INetSerializable with a parameterless constructor.");
            }

            _value = initialValue;
        }

        public event Action<T, T> Changed;

        public T Value
        {
            get => _value;
            set
            {
                if (Binding != null && !Binding.CanWrite)
                {
                    Log.Warning(OneNetErrors.Objects.NotOwner.With($"NetVar<{typeof(T).Name}> on '{Binding.Name}'").ToString());
                    return;
                }

                if (EqualityComparer<T>.Default.Equals(_value, value)) return;

                var previous = _value;
                _value = value;
                Binding?.MarkDirty();
                SafeEvents.Invoke(Changed, previous, value);
            }
        }

        public static implicit operator T(NetVar<T> netVar) => netVar._value;

        internal override void WriteValue(NetWriter writer) => NetSerializer<T>.Write(writer, _value);

        internal override void ReadValue(NetReader reader)
        {
            var value = NetSerializer<T>.Read(reader);
            if (EqualityComparer<T>.Default.Equals(_value, value)) return;

            var previous = _value;
            _value = value;
            SafeEvents.Invoke(Changed, previous, value);
        }

        public override string ToString() => _value?.ToString() ?? "null";
    }
}
