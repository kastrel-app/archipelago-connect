// Connects {{mod}} to the multiworld Kastrel set.
// List every mod member used through Ref in adapter.json "requires".
using HarmonyLib;
using Kastrel.Connect.Kit;
using MelonLoader;

[assembly: MelonInfo(typeof({{namespace}}.Adapter), Kastrel.Connect.MyMelonInfo.Name, Kastrel.Connect.MyMelonInfo.Version, Kastrel.Connect.MyMelonInfo.Author)]
// exactly the mod's own: MelonLoader refuses a melon whose MelonGame is not the running game
[assembly: MelonGame("TODO: the mod's MelonGame developer", "TODO: and game name")]
// the mod's assembly name: MelonLoader then runs every callback of the mod before this one's
[assembly: MelonAdditionalDependencies("TODO: the mod's assembly name")]
[assembly: HarmonyDontPatchAll]

namespace {{namespace}}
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

        public override void OnInitializeMelon()
        {
            self = this;
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                LoggerInstance.Msg("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            target = c;
            var trigger = AccessTools.Method("TODO.Type:Method");
            if (trigger == null)
            {
                LoggerInstance.Warning("Trigger not found. Connect in the game as usual.");
                return;
            }
            HarmonyInstance.Patch(trigger, postfix: new HarmonyMethod(typeof(Adapter), nameof(After)));
        }

        // the waiting runs here, on the game's main thread, every frame
        public override void OnUpdate()
        {
            later.Tick();
        }

        static void After()
        {
            self.later.Run(1, 20, () => true, Connect);
        }

        static void Connect()
        {
            if (!target.IsReachable(1000)) return;
            // TODO: call the mod's connect function with target.Host, target.Port, target.Slot, target.Password
        }
    }
}
