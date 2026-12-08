// Stand-ins for the types of SuperhotArchipelago, the Archipelago mod for SUPERHOT, that its adapter
// uses, with the mod's own names and signatures (checked against the newest version by the build;
// see `describe superhot SuperhotArchipelago.Core.Config`). Their bodies record what the adapter did.
using Kastrel.Connect.Tests;
using MelonLoader;

namespace SuperhotArchipelago.Core
{
    /// <summary>The mod's melon.</summary>
    public class Mod : MelonMod
    {
        /// <summary>
        /// The mod's start: it reads its settings and connects with them (TryConnect) when
        /// Archipelago mode is on and server and slot are set, with no password for an empty one.
        /// </summary>
        public override void OnInitializeMelon()
        {
            Config.Load();
            if (Config.Enabled.Value && Config.Server.Value != "" && Config.Slot.Value != "")
                World.Log("Connect", Config.Server.Value, Config.Slot.Value, Config.Password.Value == "" ? null : Config.Password.Value);
        }
    }

    /// <summary>The mod's settings, the [SuperhotArchipelago] section of UserData/MelonPreferences.cfg (here SuperhotSettings).</summary>
    public static class Config
    {
        public static MelonPreferences_Entry<string> Server { get; private set; }

        public static MelonPreferences_Entry<string> Slot { get; private set; }

        public static MelonPreferences_Entry<string> Password { get; private set; }

        public static MelonPreferences_Entry<bool> Enabled { get; private set; }

        public static void Load()
        {
            Server = new MelonPreferences_Entry<string> { Value = SuperhotSettings.Server };
            Slot = new MelonPreferences_Entry<string> { Value = SuperhotSettings.Slot };
            Password = new MelonPreferences_Entry<string> { Value = SuperhotSettings.Password };
            Enabled = new MelonPreferences_Entry<bool> { Value = SuperhotSettings.Enabled };
        }

        public static void Save()
        {
            World.Use("Config.Save");
            World.Log("Config.Save");
            SuperhotSettings.Server = Server.Value;
            SuperhotSettings.Slot = Slot.Value;
            SuperhotSettings.Password = Password.Value;
            SuperhotSettings.Enabled = Enabled.Value;
        }
    }
}
