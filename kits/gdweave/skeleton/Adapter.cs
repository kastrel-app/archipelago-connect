// Connects {{mod}} to the multiworld Kastrel set.
// TODO: say how the mod connects (which script, which function, what it is called with) and when
// the added line runs. Every name used here goes into "requires" in adapter.json, so the build
// finds it in the mod's .pck.
using System.Globalization;
using GDWeave;
using GDWeave.Godot;
using Kastrel.Connect.Kit;

namespace {{namespace}}
{
    public sealed class Adapter : IMod
    {
        public Adapter(IModInterface mod)
        {
            KastrelConnection c;
            if (!KastrelConnect.TryGet(out c))
            {
                mod.Logger.Information("Not started by Kastrel with Archipelago on. Nothing to do.");
                return;
            }
            // C# does not run again once the game is up, so this is the only moment to look
            if (!c.IsReachable(1000))
            {
                mod.Logger.Warning("Kastrel is not running. Connect in the game as usual.");
                return;
            }
            // TODO: the line the new one goes after; it must be there exactly once in the function
            var after = new[] { Gd.Name("TODO"), Gd.Symbol(TokenType.ParenthesisOpen), Gd.Symbol(TokenType.ParenthesisClose) };
            // TODO: what the mod's own Connect button calls, with the same types (text stays text)
            var connect = Gd.Call("call_deferred", "TODO", c.Host, c.Port.ToString(CultureInfo.InvariantCulture), c.Slot, c.Password);
            mod.RegisterScriptMod(new AddLine(mod.Logger, "res://TODO.gdc", "TODO", after, connect));
            mod.Logger.Information("Ready to connect through {Host:l}:{Port} as {Slot:l}.", c.Host, c.Port, c.Slot);
        }

        public void Dispose()
        {
        }
    }
}
