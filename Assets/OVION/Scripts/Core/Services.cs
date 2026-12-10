using System;
using System.Collections.Generic;

namespace Ovion
{
    /// <summary>
    /// Minimal service locator. Systems register themselves when a session starts so that
    /// loosely coupled code (UI, spells, AI) can find them without scene searches.
    /// </summary>
    public static class Services
    {
        private static readonly Dictionary<Type, object> Map = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            Map[typeof(T)] = service;
        }

        public static void Unregister<T>(T service) where T : class
        {
            if (Map.TryGetValue(typeof(T), out var existing) && ReferenceEquals(existing, service))
                Map.Remove(typeof(T));
        }

        public static T Get<T>() where T : class
        {
            return Map.TryGetValue(typeof(T), out var s) ? s as T : null;
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            service = Get<T>();
            return service != null;
        }

        public static void Clear() => Map.Clear();
    }
}
