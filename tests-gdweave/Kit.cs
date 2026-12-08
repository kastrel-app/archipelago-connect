// The GDWeave kit (kits/gdweave/Kit.cs) as each adapter carries it: its own internal copy, reached
// by name, run through GDWeave's real ScriptModder.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GDWeave.Godot;
using GDWeave.Modding;
using Kastrel.Connect.Build;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    static class GdweaveKit
    {
        public static void Of(Assembly adapter)
        {
            Section(adapter.GetName().Name + ": the kit");
            var gd = adapter.GetType("Kastrel.Connect.Kit.Gd", true);
            var addLine = adapter.GetType("Kastrel.Connect.Kit.AddLine", true);
            Token G(string method, params object[] args) { return (Token)gd.GetMethod(method).Invoke(null, args); }
            Token[] Call(string method, params string[] args) { return (Token[])gd.GetMethod("Call").Invoke(null, new object[] { method, args }); }
            var mod = new ModInterface();
            var after = new[] { G("Name", "out"), G("Symbol", TokenType.ParenthesisOpen), G("Text", "x"), G("Symbol", TokenType.ParenthesisClose) };
            IScriptMod Mod(Token[] line) { return (IScriptMod)Activator.CreateInstance(addLine, mod.Logger, "res://a.gdc", "f", after, line); }
            var add = Mod(Call("call", "q"));
            IEnumerable<string> Load(IScriptMod m, List<GdScript.Token> script, string path = "res://a.gdc")
            {
                mod.Log.Clear();
                return Script.Lines(Script.Load(new List<IScriptMod> { m }, path, script, mod.Log));
            }

            // like the mod's code: the line inside an if, then more of the block, then the end of the block
            var script = Script.Of(
                "func other():",
                "\tout(\"x\")",
                "func f(a):",
                "\tif a:",
                "\t\tout(\"x\")",
                "\t\tprint(out(\"x\"))",
                "\tpass",
                "func g():",
                "\tpass");
            var added = Load(add, script);
            Same("the line comes right after, with its indentation, in that function only", new[]
            {
                "func other():", "\tout(\"x\")", "func f(a):", "\tif a:", "\t\tout(\"x\")", "\t\tcall(\"q\")", "\t\tprint(out(\"x\"))", "\tpass", "func g():", "\tpass",
            }, added);
            Same("and says so", new[] { "Information: Added a line to f in res://a.gdc." }, mod.Log);
            Same("each load of the script gets it once", added, Load(add, script));
            Same("another script stays as it is", Script.Lines(script), Load(add, script, "res://b.gdc"));
            Check("and is not even rewritten", mod.Log.Count == 0);

            Same("a script that has the line already gets it no second time", added, Load(add, Script.Of(added.ToArray())));
            Same("and says so", new[] { "Information: res://a.gdc has the line already." }, mod.Log);

            var gone = Script.Of("func f(a):", "\tif a:", "\t\tout(\"y\")", "\tpass");
            Same("the line not there: nothing changes", Script.Lines(gone), Load(add, gone));
            Same("and it warns", new[] { "Warning: f in res://a.gdc has 0 places to add to instead of one. The mod changed; connect in the game as usual." }, mod.Log);
            var twice = Script.Of("func f(a):", "\tout(\"x\")", "\tout(\"x\")");
            Same("twice: nothing changes either", Script.Lines(twice), Load(add, twice));
            Check("and it warns", mod.Log.Single().Contains("has 2 places"), string.Join(" | ", mod.Log));
            var last = Script.Of("func f(a):", "\tout(\"x\")");
            Same("the last line of the script", new[] { "func f(a):", "\tout(\"x\")", "\tcall(\"q\")" }, Load(add, last));

            // what GDScript would need escaped in its source is a constant here, kept byte for byte
            var text = "a \"quoted\" \\ back\\slash\nnew line é 漢字 🐟 {Slot}";
            var odd = Load(Mod(Call("call", text, "")), Script.Of("func f():", "\tout(\"x\")")).ToList();
            var line = Script.Load(new List<IScriptMod> { Mod(Call("call", text, "")) }, "res://a.gdc", Script.Of("func f():", "\tout(\"x\")"), mod.Log);
            Same("quotes, backslashes, new lines and any characters stay as they are", text, line.Where(t => t.Type == GdScript.Constant).Select(t => (string)t.Value).ElementAt(1));
            Same("an empty text too", "", line.Where(t => t.Type == GdScript.Constant).Select(t => (string)t.Value).ElementAt(2));
            Check("as two constants of the call", odd.Count == 3 && odd[2].StartsWith("\tcall(\""), string.Join(" | ", odd));
        }
    }
}
