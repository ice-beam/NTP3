/*
    NTP3DI
    Copyright (C) 2020-2026 boris.mitrin@gmail.com

    Permission is hereby granted, free of charge, to any person obtaining
    a copy of this software and associated documentation files 
    (the "Software"), to deal in the Software without restriction, including
    without limitation therights to use, copy, modify, merge, publish,
    distribute, sublicense, and/or sell copies of the Software, and to permit
    persons to whom the Software is furnished to do so, subject to
    the following conditions:

    The above copyright notice and this permission notice shall be included in
    all copies or substantial portions of the Software.

    THE SOFTWARE IS PROVIDED “AS IS”, WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL
    THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING 
    FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER 
    DEALINGS IN THE SOFTWARE.
*/
using System;
#if NET35
using System.Collections.Generic;
#else
using System.Collections.Concurrent;
#endif

namespace NTP3.DI
{
    public class DependencyContainer
    {
#if NET35
        // .NET 3.5 has no System.Collections.Concurrent: emulate the used subset with a lock.
        private static readonly object SyncRoot = new object();

        private static readonly Dictionary<Type, object> ObjectRepository = new Dictionary<Type, object>();

        private static readonly Dictionary<Type, Func<object>> FactoryRepository =
            new Dictionary<Type, Func<object>>();

        private static bool TryAddFactory(Type type, Func<object> factory)
        {
            lock (SyncRoot)
            {
                if (FactoryRepository.ContainsKey(type))
                {
                    return false;
                }
                FactoryRepository.Add(type, factory);
                return true;
            }
        }

        private static bool TryGetFactory(Type type, out Func<object> factory)
        {
            lock (SyncRoot)
            {
                return FactoryRepository.TryGetValue(type, out factory);
            }
        }

        private static object GetOrAddInstance(Type type, Func<object> factory)
        {
            lock (SyncRoot)
            {
                if (ObjectRepository.TryGetValue(type, out object existing))
                {
                    return existing;
                }
            }

            // Like ConcurrentDictionary.GetOrAdd, run the factory outside the lock; first stored value wins.
            object created = factory();
            lock (SyncRoot)
            {
                if (ObjectRepository.TryGetValue(type, out object existing))
                {
                    return existing;
                }
                ObjectRepository.Add(type, created);
                return created;
            }
        }
#else
        private static readonly ConcurrentDictionary<Type, object> ObjectRepository = new ConcurrentDictionary<Type, object>();

        private static readonly ConcurrentDictionary<Type, Func<object>> FactoryRepository =
            new ConcurrentDictionary<Type, Func<object>>();

        private static bool TryAddFactory(Type type, Func<object> factory) => FactoryRepository.TryAdd(type, factory);

        private static bool TryGetFactory(Type type, out Func<object> factory) => FactoryRepository.TryGetValue(type, out factory);

        private static object GetOrAddInstance(Type type, Func<object> factory) => ObjectRepository.GetOrAdd(type, _ => factory());
#endif

        public static void Register<T>(Func<T> factory) where T : class
        {
            // Wrap explicitly: Func<T> is not covariant (assignable to Func<object>) before .NET 4.0.
            if (!TryAddFactory(typeof(T), () => factory()))
            {
                throw new InvalidOperationException($"Factory for {typeof(T).Name} has been registered already");
            }
        }

        public static T GetInstance<T>() where T : class
        {
            if (!TryGetFactory(typeof(T), out Func<object> factory))
            {
                throw new InvalidOperationException($"Factory for {typeof(T).Name} has not been registered yet");
            }
            return (T)GetOrAddInstance(typeof(T), factory);
        }
    }
}
