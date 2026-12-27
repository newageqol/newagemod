using System;
using System.Reflection;
using HarmonyLib;
using NewAgeShared;

namespace NewAgeQoL
{
    internal static class Patches
    {
        internal static void Apply(string guid, Assembly mod)
        {
            try
            {
                var harmony = new Harmony(guid);
                var fit = new Fit(mod);
                foreach (var type in Fit.Types(mod))
                {
                    try
                    {
                        string lacks = fit.Lacks(type);
                        bool patch = type.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0;
                        if (!patch)
                        {
                            if (lacks != null && !type.IsNested) Health.Lost(type, lacks);
                            continue;
                        }
                        if (lacks != null) throw new MissingMemberException(lacks);
                        harmony.CreateClassProcessor(type).Patch();
                        Health.Patched();
                    }
                    catch (Exception e)
                    {
                        Health.Unpatched(type, e);
                        Journal.Log.LogError("Harmony: " + type.Name + " — " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                Health.Unpatched(null, e);
                Journal.Log.LogError("Harmony: " + e);
            }
        }
    }
}
