// Stand-ins for the types of the White Knuckle Archipelago mod (WKRando) that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe white-knuckle WKRando.ArchipelagoClient`). Their bodies record what the adapter did.
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

namespace WKRando
{
    public class Plugin : BepInEx.BaseUnityPlugin
    {
        public static bool Loaded;
    }

    public class ArchipelagoClient
    {
        public static bool Connecting;

        public static bool Connected;

        public static Task<object> Connect(string server = null, string user = null, string pass = null)
        {
            // async in the mod: what goes wrong comes back in the task
            try { World.Use("ArchipelagoClient.Connect"); }
            catch (Exception e) { return Task.FromException<object>(e); }
            World.Log("Connect", server, user, pass);
            Connected = true;
            return Task.FromResult<object>(null);
        }
    }
}

/// <summary>White Knuckle's run manager (the game's Assembly-CSharp).</summary>
[FromGame]
public class CL_GameManager : UnityEngine.MonoBehaviour
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    void Awake()
    {
        World.Log("CL_GameManager.Awake");
    }
}
