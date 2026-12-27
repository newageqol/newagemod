using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace NewAgeShared
{
    internal sealed class Fit
    {
        private const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        private const int TypeRefs = 0x01000000;
        private const int MemberRefs = 0x0A000000;
        private const int MethodSpecs = 0x2B000000;
        private const int Most = 0x00FFFFFF;

        private readonly Dictionary<int, string> _gone = new Dictionary<int, string>();

        internal Fit(Assembly mod)
        {
            Walk(mod.ManifestModule, TypeRefs, (module, token) => module.ResolveType(token));
            Walk(mod.ManifestModule, MemberRefs, (module, token) => module.ResolveMember(token));
            if (_gone.Count > 0) Walk(mod.ManifestModule, MethodSpecs, (module, token) => module.ResolveMethod(token));
        }

        internal ICollection<string> Gone => _gone.Values;

        internal static Type[] Types(Assembly mod)
        {
            try { return mod.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); }
        }

        internal string Lacks(Type type)
        {
            if (_gone.Count == 0) return null;
            foreach (var method in type.GetMethods(Own)) { string what = Lacks(method); if (what != null) return what; }
            foreach (var maker in type.GetConstructors(Own)) { string what = Lacks(maker); if (what != null) return what; }
            foreach (var inner in type.GetNestedTypes(Own)) { string what = Lacks(inner); if (what != null) return what; }
            return null;
        }

        private void Walk(Module module, int table, Action<Module, int> look)
        {
            for (int row = 1; row < Most; row++)
            {
                try { look(module, table | row); }
                catch (ArgumentOutOfRangeException) { return; }
                catch (MissingMemberException e) { _gone[table | row] = e.Message; }
                catch (TypeLoadException e) { _gone[table | row] = e.Message; }
                catch (System.IO.FileNotFoundException e) { _gone[table | row] = e.Message; }
                catch (Exception) { }
            }
        }

        private string Lacks(MethodBase method)
        {
            byte[] code;
            try { code = method.GetMethodBody()?.GetILAsByteArray(); }
            catch (Exception e) { return e.Message; }
            if (code == null) return null;
            for (int i = 0; i + 4 < code.Length; i++)
                if (_gone.TryGetValue(BitConverter.ToInt32(code, i + 1), out string what)) return what;
            return null;
        }
    }
}
