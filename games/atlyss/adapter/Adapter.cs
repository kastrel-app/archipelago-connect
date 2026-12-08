// Connects Atlyss Archipelago, the Archipelago mod for ATLYSS, to the multiworld Kastrel set,
// without its tab in the settings and without F5. The mod connects on F5, and only once a
// character is in the world. A moment after one came in, if the mod is neither connected nor
// connecting, this fills in the data from Kastrel and does what F5 does. The mod itself
// disconnects when the player goes back to the main menu, so the next character is connected
// again. Every player's game connects for itself, also when joining somebody's server.
using System;
using BepInEx;
using HarmonyLib;
using Kastrel.Connect.Kit;
using UnityEngine;

namespace Kastrel.Connect.ATLYSS
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("com.blitz.atlyss.ap", BepInDependency.DependencyFlags.HardDependency)]
    public class Adapter : BaseUnityPlugin
    {
        static Adapter self;
        static KastrelConnection target;
        /// <summary>When to look at the mod again: twice a second is enough.</summary>
        static float look;
        /// <summary>No character was in the world at the last look, so the next one gets connected.</summary>
        static bool away;

        void Awake()
        {
            self = this;
            look = 0f;
            away = true;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                Logger.LogInfo("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            var update = AccessTools.Method("AtlyssArchipelagoWIP.AtlyssArchipelagoPlugin:Update");
            if (update == null)
            {
                Logger.LogWarning("AtlyssArchipelagoPlugin.Update not found. Connect in the game as usual.");
                return;
            }
            new Harmony(MyPluginInfo.PLUGIN_GUID).Patch(update, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
            Logger.LogInfo("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        /// <summary>The mod's own test for F5: a character is in the world and its chat is up.</summary>
        static bool InWorld(object plugin)
        {
            return (bool)Ref.Call(plugin, "CanConnectNow", new object[] { null });
        }

        /// <summary>After the mod's Update, which is also where it reads F5.</summary>
        static void After(object __instance)
        {
            if (target == null) return;
            var now = Time.realtimeSinceStartup;
            if (now < look) return;
            look = now + 0.5f;
            bool there;
            try { there = InWorld(__instance); }
            catch (Exception e)
            {
                // once is enough: nothing more is tried in this game
                target = null;
                self.Logger.LogError("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
                return;
            }
            if (!there || !away)
            {
                away = !there;
                return;
            }
            away = false;
            Later.Run(self.Logger, 2f, 20f, () => InWorld(__instance), () => Connect(__instance));
        }

        static void Connect(object plugin)
        {
            if (target == null) return; // given up in the meantime
            if ((bool)Ref.Get(plugin, "connected") || (bool)Ref.Get(plugin, "connecting"))
            {
                self.Logger.LogInfo("The mod is connected already.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.Logger.LogWarning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.Logger.LogInfo("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // ws:// spelled out: the mod hands the server text to the client as it is, and without a
            // scheme the client would try wss first, which Kastrel's proxy does not speak
            Fill(plugin, "cfgServer", "apServer", target.Uri);
            Fill(plugin, "cfgSlot", "apSlot", target.Slot);
            Fill(plugin, "cfgPassword", "apPassword", target.Password);
            // the mod keeps passwords out of its config file: TryConnect reads this one, then it goes again
            try { Ref.Call(plugin, "TryConnect"); }
            finally { Ref.Set(Ref.Get(plugin, "cfgPassword"), "Value", ""); }
        }

        /// <summary>The mod reads the fields of its settings tab once that tab was opened, and its config until then.</summary>
        static void Fill(object plugin, string config, string field, string value)
        {
            Ref.Set(Ref.Get(plugin, config), "Value", value);
            var input = Ref.Get(plugin, field);
            if (Ref.Alive(input)) Ref.Set(input, "text", value);
        }
    }
}
