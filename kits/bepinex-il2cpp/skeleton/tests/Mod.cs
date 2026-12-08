// Stand-ins for the {{mod}} types the adapter uses, with the mod's own names, signatures and
// parameter names (`dotnet run --project tools/Builder -- describe {{community}} <Namespace.Type>`).
// One for every entry of "requires" in adapter.json. Mark the game's own types [FromGame]. The
// mod's plugin derives from the real BepInEx.Unity.IL2CPP.BasePlugin, its MonoBehaviours from
// UnityEngine.MonoBehaviour (tests-il2cpp/Unity.cs) with the (IntPtr) constructor they have.
using Kastrel.Connect.Tests;
