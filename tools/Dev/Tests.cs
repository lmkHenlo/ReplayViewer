using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ReplayViewer.Dev
{
    /// <summary>The unit tests. Each area is one method, <c>private static void NameTests()</c>, in its own file.</summary>
    internal static partial class Tests
    {
        private static int _passed;
        private static int _failed;

        /// <summary>Runs the areas whose names start with <paramref name="filter"/> (all of them when empty).</summary>
        internal static int Run(string filter)
        {
            MethodInfo[] areas = typeof(Tests).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
                .Where(m => m.IsPrivate && m.Name.EndsWith("Tests") && m.ReturnType == typeof(void) && m.GetParameters().Length == 0)
                .Where(m => m.Name.StartsWith(filter, StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .ToArray();
            if (areas.Length == 0)
            {
                Console.Error.WriteLine($"No test area starts with '{filter}'.");
                return 2;
            }

            try
            {
                foreach (MethodInfo area in areas)
                {
                    string name = area.Name.Substring(0, area.Name.Length - "Tests".Length);
                    int passed = _passed, failed = _failed;
                    try { area.Invoke(null, null); }
                    catch (TargetInvocationException e) { Check(false, $"{name} threw {e.InnerException}"); }
                    Console.WriteLine($"{name}: {_passed - passed} passed, {_failed - failed} failed");
                }
            }
            finally
            {
                Sample.DeleteTemp();
            }

            Console.WriteLine($"{_passed} passed, {_failed} failed");
            return _failed == 0 ? 0 : 1;
        }

        internal static void Check(bool ok, string what)
        {
            if (ok)
            {
                _passed++;
                return;
            }
            _failed++;
            Console.WriteLine("FAIL: " + what);
        }
    }
}
