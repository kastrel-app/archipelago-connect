// Connects SuperhotArchipelago, the Archipelago mod for SUPERHOT, to the multiworld Kastrel set,
// without the mod's ARCHIPELAGO app in the hub. The mod connects by itself as it starts, with the
// server, slot and password it keeps in MelonPreferences. The app's Connect writes those, switches
// Archipelago mode on, saves and connects (Mod.ApplyConnectionSettingsAndConnect). The adapter
// writes and saves the same with the data from Kastrel the moment the mod has read its settings,
// so the mod's own connect right after goes through Kastrel. The mod only starts listening to
// changes of those settings after that, so nothing connects twice.
using System;
using HarmonyLib;
using Kastrel.Connect.Kit;
using MelonLoader;

[assembly: MelonInfo(typeof(Kastrel.Connect.SUPERHOT.Adapter), Kastrel.Connect.MyMelonInfo.Name, Kastrel.Connect.MyMelonInfo.Version, Kastrel.Connect.MyMelonInfo.Author)]
// exactly the mod's own: MelonLoader refuses a melon whose MelonGame is not the running game
[assembly: MelonGame("SUPERHOT_Team", "SUPERHOT")]
// the mod's assembly: MelonLoader then runs every callback of the mod before this one's
[assembly: MelonAdditionalDependencies("SuperhotArchipelago")]
[assembly: HarmonyDontPatchAll]

namespace Kastrel.Connect.SUPERHOT
{
    public class Adapter : MelonMod
    {
        static Adapter self;
        static KastrelConnection target;
        readonly Later later;

        public Adapter()
        {
            later = new Later(s => LoggerInstance.Warning(s), s => LoggerInstance.Error(s));
        }

        // the kit's waiting; this adapter waits for nothing, so it stays idle
        public override void OnUpdate()
        {
            later.Tick();
        }

        // MelonLoader calls this for every melon before any melon's OnInitializeMelon, where the mod
        // reads its settings and connects
        public override void OnEarlyInitializeMelon()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                LoggerInstance.Msg("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            // a game for one player: the role does not matter
            if (!c.IsReachable(1000))
            {
                LoggerInstance.Warning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            target = c;
            var load = AccessTools.Method("SuperhotArchipelago.Core.Config:Load");
            if (load == null)
            {
                LoggerInstance.Warning("SuperhotArchipelago.Core.Config.Load not found. Connect in the game as usual.");
                return;
            }
            HarmonyInstance.Patch(load, postfix: new HarmonyMethod(typeof(Adapter), nameof(AfterLoad)));
            LoggerInstance.Msg("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        // the mod has read its settings and connects with them next
        static void AfterLoad()
        {
            try
            {
                var config = Ref.Type("SuperhotArchipelago.Core.Config");
                // the mod hands the server to ArchipelagoSessionFactory.CreateSession(server, 38281) as
                // it is; with ws:// and the port in it the client takes it as it is and does not try
                // wss first, which Kastrel's proxy does not speak
                Ref.Set(Ref.Get(config, "Server"), "Value", target.Uri);
                Ref.Set(Ref.Get(config, "Slot"), "Value", target.Slot);
                Ref.Set(Ref.Get(config, "Password"), "Value", target.Password);
                Ref.Set(Ref.Get(config, "Enabled"), "Value", true);
                Ref.Call(config, "Save");
                self.LoggerInstance.Msg("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            }
            catch (Exception e)
            {
                // thrown on, it would stop the mod's start
                self.LoggerInstance.Error("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual.");
            }
        }
    }
}
