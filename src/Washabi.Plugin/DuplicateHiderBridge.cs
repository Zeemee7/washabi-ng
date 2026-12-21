using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Playnite.SDK.Models;

namespace Washabi.Plugin
{
    internal static class DuplicateHiderBridge
    {
        public static Type FindPluginType()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = null;
                try
                {
                    type = assembly.GetType("DuplicateHider.DuplicateHiderPlugin", false);
                }
                catch
                {
                    // Ignore assemblies that cannot be inspected.
                }

                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

        public static object GetInstance(Type pluginType)
        {
            if (pluginType == null)
            {
                return null;
            }

            var property = pluginType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property?.GetValue(null);
        }

        public static List<Game> GetCopies(object pluginInstance, Game game)
        {
            var fallback = new List<Game> { game };
            if (pluginInstance == null)
            {
                return fallback;
            }

            try
            {
                var method = pluginInstance.GetType()
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(candidate =>
                        candidate.Name == "GetCopies" &&
                        candidate.GetParameters().Length == 1);
                if (method == null)
                {
                    return fallback;
                }

                var result = method.Invoke(pluginInstance, new object[] { game }) as IEnumerable;
                if (result == null)
                {
                    return fallback;
                }

                var copies = new List<Game>();
                foreach (var item in result)
                {
                    if (item is Game copy && !copies.Any(existing => existing.Id == copy.Id))
                    {
                        copies.Add(copy);
                    }
                }

                return copies.Count > 0 ? copies : fallback;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
