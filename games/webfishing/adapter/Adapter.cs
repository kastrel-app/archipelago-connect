// Connects the Archipelago mod for WEBFISHING (mwmw-Archipelago) to the multiworld Kastrel set.
// The mod is GDScript. Whenever a world loads, its main.gd puts an AP button and a connect menu
// into the pause menu, and the menu's Connect button calls its connect_to_server. The adapter adds
// one line to main.gd right after that: a deferred call of connect_to_server with the data from
// Kastrel, so the mod connects as if the button was pressed, once per world. Leaving the world
// disconnects, as the mod does anyway.
using System.Globalization;
using GDWeave;
using GDWeave.Godot;
using Kastrel.Connect.Kit;

namespace Kastrel.Connect.WEBFISHING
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
            // main.gd _on_node_added: the pause menu has the mod's button and menu now
            var added = new[] { Gd.Name("out"), Gd.Symbol(TokenType.ParenthesisOpen), Gd.Text("Added UI"), Gd.Symbol(TokenType.ParenthesisClose) };
            // what the Connect button calls (ap_connect_menu.gd:33): connect_to_server(url, port,
            // slot_name, password), the port as text like the menu's field. Deferred, so the rest
            // of _on_node_added loads the save's checked locations first.
            var connect = Gd.Call("call_deferred", "connect_to_server", c.Host, c.Port.ToString(CultureInfo.InvariantCulture), c.Slot, c.Password);
            mod.RegisterScriptMod(new AddLine(mod.Logger, "res://mods/mwmw.Archipelago/main.gdc", "_on_node_added", added, connect));
            mod.Logger.Information("Ready to connect through {Host:l}:{Port} as {Slot:l}.", c.Host, c.Port, c.Slot);
        }

        public void Dispose()
        {
        }
    }
}
