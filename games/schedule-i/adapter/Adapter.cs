// Connects Narcopelago, the Archipelago mod for Schedule I, to the multiworld Kastrel set, without
// the mod's panel in the main menu. Whenever the main menu has loaded and the mod has no open
// connection, it calls what the panel's Connect button ends in, ConnectionHandler.HandleConnect,
// with the data from Kastrel. When the connection drops during a game the mod saves and goes back
// to the main menu, so it is connected again from there.
using HarmonyLib;
using Kastrel.Connect.Kit;
using MelonLoader;

[assembly: MelonInfo(typeof(Kastrel.Connect.ScheduleI.Adapter), Kastrel.Connect.MyMelonInfo.Name, Kastrel.Connect.MyMelonInfo.Version, Kastrel.Connect.MyMelonInfo.Author)]
// exactly the mod's own: MelonLoader refuses a melon whose MelonGame is not the running game
[assembly: MelonGame("TVGS", "Schedule I")]
// the mod's assembly: MelonLoader then runs every callback of the mod before this one's
[assembly: MelonAdditionalDependencies("Narcopelago")]
[assembly: HarmonyDontPatchAll]

namespace Kastrel.Connect.ScheduleI
{
    public class Adapter : MelonMod
    {
        static Adapter self;
        static KastrelConnection target;
        /// <summary>Until when the last call of HandleConnect may still be under way, on the kit's clock.</summary>
        static double connectingUntil;
        readonly Later later;

        public Adapter()
        {
            later = new Later(s => LoggerInstance.Warning(s), s => LoggerInstance.Error(s));
        }

        public override void OnInitializeMelon()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                LoggerInstance.Msg("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            // every player connects (the mod's README: everyone with the same slot), so the role does not matter
            target = c;
            var scene = AccessTools.Method("Narcopelago.Core:OnSceneWasLoaded");
            if (scene == null)
            {
                LoggerInstance.Warning("Narcopelago.Core.OnSceneWasLoaded not found. Connect in the game as usual.");
                return;
            }
            HarmonyInstance.Patch(scene, postfix: new HarmonyMethod(typeof(Adapter), nameof(AfterScene)));
            LoggerInstance.Msg("Ready to connect through " + c.Host + ":" + c.Port + " as " + c.Slot + ".");
        }

        // the waiting runs here, on the game's main thread, every frame
        public override void OnUpdate()
        {
            later.Tick();
        }

        // the mod's own scene callback; in "Menu" the mod builds its panel
        static void AfterScene(string sceneName)
        {
            if (sceneName != "Menu") return;
            self.later.Run(1.5, 20, ModReady, Connect);
        }

        // the mod's OnInitializeMelon made its settings, which HandleConnect saves to after a login
        static bool ModReady()
        {
            return Ref.Get(Ref.Type("Narcopelago.NarcopelagoConfig"), "Category") != null;
        }

        static void Connect()
        {
            var handler = Ref.Type("Narcopelago.ConnectionHandler");
            // the mod keeps its last session, also after the connection dropped
            var session = Ref.Get(handler, "CurrentSession");
            if (session != null && Ref.Get<bool>(Ref.Get(session, "Socket"), "Connected"))
            {
                self.LoggerInstance.Msg("The mod is connected already.");
                return;
            }
            if (Later.Now() < connectingUntil)
            {
                self.LoggerInstance.Msg("The mod is still connecting.");
                return;
            }
            if (!target.IsReachable(1000))
            {
                self.LoggerInstance.Warning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            self.LoggerInstance.Msg("Connecting to " + target.Host + ":" + target.Port + " as " + target.Slot + ".");
            // HandleConnect keeps no state while it runs: it gives the socket 10 seconds, then logs
            // in (the client library gives up on that after 4 seconds), and only sets CurrentSession
            // when that worked. So after 15 seconds it is over either way.
            connectingUntil = Later.Now() + 15;
            // the mod hands host and port to ArchipelagoSessionFactory.CreateSession(host, port),
            // which keeps a ws:// in front and adds ":port"; without a scheme the client would try
            // wss first, which Kastrel's proxy does not speak
            Ref.Call(handler, "HandleConnect", "ws://" + target.Host, target.Port, target.Slot, target.Password);
        }
    }
}
