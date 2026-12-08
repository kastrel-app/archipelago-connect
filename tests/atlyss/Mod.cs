// Stand-ins for the types of Atlyss Archipelago, the Archipelago mod for ATLYSS, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe atlyss AtlyssArchipelagoWIP.AtlyssArchipelagoPlugin`). TryConnect reads its data
// the way the mod's does and records what it would connect with.
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using Kastrel.Connect.Tests;
using UnityEngine.UI;

namespace AtlyssArchipelagoWIP
{
    public class AtlyssArchipelagoPlugin : BepInEx.BaseUnityPlugin
    {
        public ConfigEntry<string> cfgServer;
        public ConfigEntry<string> cfgSlot;
        public ConfigEntry<string> cfgPassword;
        public InputField apServer;
        public InputField apSlot;
        public InputField apPassword;
        public bool connected;
        public bool connecting;

        private bool CanConnectNow(out string reason)
        {
            World.Use("AtlyssArchipelagoPlugin.CanConnectNow");
            var ready = World.Static<AtlyssWorld>.Value.CharacterLoaded;
            reason = ready ? null : "Player not loaded yet.";
            return ready;
        }

        private void TryConnect()
        {
            World.Use("AtlyssArchipelagoPlugin.TryConnect");
            if (connected || connecting) return;
            var tab = apServer != null && apSlot != null;
            World.Log("TryConnect", tab ? apServer.text : cfgServer.Value, tab ? apSlot.text : cfgSlot.Value, apPassword != null ? apPassword.text : cfgPassword.Value);
            connecting = true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Update()
        {
            World.Static<AtlyssWorld>.Value.Frames++;
        }
    }
}
