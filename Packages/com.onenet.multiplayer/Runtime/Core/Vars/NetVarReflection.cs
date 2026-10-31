using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OneNet
{
    internal static class NetVarReflection
    {
        private const BindingFlags FieldFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<Type, FieldInfo[]> Cache = new Dictionary<Type, FieldInfo[]>();

        // Null fields stay in the list so every client gets the same index for each NetVar.
        public static List<NetVar> Collect(object target)
        {
            var type = target.GetType();
            if (!Cache.TryGetValue(type, out var fields))
            {
                fields = FindFields(type);
                Cache[type] = fields;
            }

            var result = new List<NetVar>(fields.Length);
            foreach (var field in fields) result.Add(field.GetValue(target) as NetVar);
            return result;
        }

        private static FieldInfo[] FindFields(Type type)
        {
            // Base classes first, so adding a field to a subclass never shifts the base class indexes.
            var chain = new List<Type>();
            for (var current = type; current != null && current != typeof(NetBehaviour); current = current.BaseType)
                chain.Insert(0, current);

            var fields = new List<FieldInfo>();
            foreach (var current in chain)
            {
                fields.AddRange(current.GetFields(FieldFlags)
                    .Where(field => typeof(NetVar).IsAssignableFrom(field.FieldType))
                    .OrderBy(field => field.Name, StringComparer.Ordinal));
            }

            return fields.ToArray();
        }
    }
}
