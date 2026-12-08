// Every adapter beside the tests gets the checks of what it carries along (tests/shared/Kit.cs):
// its kit and the reader of Kastrel's file.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    public class KitBehaviour : UnityEngine.MonoBehaviour
    {
    }

    static class Shared
    {
        public static void Run()
        {
            var adapters = Directory.GetFiles(AppContext.BaseDirectory, "Kastrel.*.dll")
                .Select(f => Assembly.Load(AssemblyName.GetAssemblyName(f)))
                .OrderBy(a => a.GetName().Name, StringComparer.Ordinal)
                .ToList();
            Check("every adapter is here", adapters.Count >= 2, string.Join(", ", adapters));
            foreach (var adapter in adapters)
            {
                var r = KitChecks.Ref(adapter);
                // the kits in kits/ wait on their own clock; the BepInEx 5 kit waits on Unity's (the games' tests run that) and knows Unity's objects
                if (adapter.GetType("Kastrel.Connect.Kit.Later", true).GetMethod("Tick") != null) KitChecks.Later(adapter);
                else Alive(r);
                KitChecks.ConnectFile(adapter);
            }
        }

        static void Alive(Type r)
        {
            object Call(params object[] args) { return r.GetMethod("Alive").Invoke(null, args); }
            var behaviour = new KitBehaviour();
            Check("Alive: something", (bool)Call(new object()));
            Check("nothing is not alive", !(bool)Call(new object[] { null }));
            Check("a Unity object is alive", (bool)Call(behaviour));
            UnityEngine.Object.Destroy(behaviour);
            Check("until it is destroyed", !(bool)Call(behaviour));
        }
    }
}
