using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Token = Kastrel.Connect.Build.GdScript.Token;

namespace Kastrel.Connect.Build.Tests
{
    static partial class Checks
    {
        /// <summary>The reader of Godot packs and compiled GDScript, and the "res://" entries of requires.</summary>
        static void GdScriptReading(string temp)
        {
            Section("GDScript in Godot packs");
            var dir = Path.Combine(temp, "gdscript");
            Directory.CreateDirectory(dir);
            Exception Reading(byte[] data) { return Thrown(() => GdScript.ReadScript("x.gdc", data)); }
            bool Says(Exception e, string message) { return e is InvalidDataException && e.Message == message; }

            // what the reader gets back is what was written, every kind of constant and token
            var tokens = Godot.Lines("func f(a, b = 1):", "\tvar x = 2.5 + 3.25 if true else null", "\treturn Vector2(sin(a), \"t\\\"\\\\\\n\\t\")", "\tx >= 5000000000");
            tokens = tokens.Select(t => t.Value is double d && d == 2.5 ? new Token(GdScript.Constant, 0.1) : t).ToList();
            Check("a script reads back as written: names, null, bool, int, float, text, types, functions, indentation",
                GdScript.ReadScript("x.gdc", Godot.Script(tokens)).SequenceEqual(tokens), GdScript.Text(GdScript.ReadScript("x.gdc", Godot.Script(tokens))));
            Same("and writes as GDScript", "func f(a, b = 1):\n\tvar x = 0.1 + 3.25 if true else null\n\treturn Vector2(sin(a), \"t\\\"\\\\\\n\\t\")\n\tx >= 5000000000\n",
                GdScript.Text(tokens.Take(tokens.Count - 1)));
            Same("a name is read up to its zero, as Godot reads it", "ab",
                (string)GdScript.ReadScript("x.gdc", Godot.Script(new[] { new Token(GdScript.Identifier, "ab\0cd") }))[0].Value);

            var good = Godot.Script(new[] { new Token(GdScript.Constant, "t"), new Token(GdScript.Eof) });
            Check("not a compiled script", Says(Reading(new byte[] { 1, 2 }), "x.gdc is no compiled GDScript") && Says(Reading(new byte[8]), "x.gdc is no compiled GDScript"));
            Check("another bytecode version", Says(Reading(Godot.Script(new Token[0], version: 12)), "x.gdc: bytecode version 12 is not known (Godot 3.5 writes 13)"));
            Check("a constant GDWeave cannot read (a Vector2)",
                Says(Reading(Godot.Script(new[] { new Token(GdScript.Constant, "t") }, new Dictionary<int, uint> { [0] = 5 })), "x.gdc: a constant of Variant type 5, which GDWeave cannot read (it reads null, bool, int, float and String)"));
            var unknown = (byte[])good.Clone();
            unknown[^1] = 98;
            Check("a token Godot 3.5 does not have", Says(Reading(unknown), "x.gdc: token 98 is not known"));
            var counts = (byte[])good.Clone();
            counts[8] = 200;
            Check("counts larger than the file", Says(Reading(counts), "x.gdc is broken"));
            var index = (byte[])good.Clone();
            index[^2] = 0x82;
            index[^1] = 7;
            Check("a constant that is not there", Says(Reading(index.Concat(new byte[] { 0, 0, 0 }).ToArray()), "x.gdc is broken"));
            Check("cut short", Says(Reading(good.Take(good.Length - 1).ToArray()), "x.gdc is broken"));

            var pack = Path.Combine(dir, "mod.pck");
            File.WriteAllBytes(pack, Godot.Pack(new Dictionary<string, byte[]> { ["res://a.gdc"] = good, ["res://b.gdc"] = new byte[] { 1, 2, 3 } }));
            var files = GdScript.ReadPack(pack);
            Check("a pack's files, where they are", files.Count == 2 && files["res://b.gdc"].Size == 3 && files["res://a.gdc"].Offset + good.Length == files["res://b.gdc"].Offset);
            Exception Pack(byte[] data) { File.WriteAllBytes(pack, data); return Thrown(() => GdScript.ReadPack(pack)); }
            Check("not a pack", Says(Pack(new byte[] { 1 }), "mod.pck is no Godot pack") && Says(Pack(new byte[8]), "mod.pck is no Godot pack"));
            Check("another pack format", Says(Pack(Godot.Pack(new Dictionary<string, byte[]>(), 2)), "mod.pck: pack format 2 is not known (Godot 3 writes 1)"));
            var whole = Godot.Pack(new Dictionary<string, byte[]> { ["res://a.gdc"] = good });
            Check("cut short", Says(Pack(whole.Take(whole.Length - good.Length - 1).ToArray()), "mod.pck is broken"));
            Check("a file past its end", Says(Pack(whole.Take(whole.Length - 1).ToArray()), "mod.pck is broken"));
            var path = (byte[])whole.Clone();
            path[88 + 3] = 0x80;
            Check("a path that cannot be that long", Says(Pack(path), "mod.pck is broken"));

            Section("GDScript on one line");
            Same("words, numbers, texts and symbols", "func f ( a , \"x\\\"y\" ) -> int : return a <<= 1.5 != - 2 [ $ ] PI",
                string.Join(" ", GdScript.Parse("func f(a, \"x\\\"y\") -> int: return a <<= 1.5 != -2[$]PI").Select(GdScript.Text)));
            Check("true, false, null, a built-in type and function", GdScript.Parse("true false null String print").Select(t => t.Type).SequenceEqual(new[] { 2, 2, 2, 4, 5 }));
            foreach (var (text, message) in new[] { ("\"open", "a string without its closing quote"), ("\"open\\", "a string without its closing quote"), ("\"\\q\"", "the escape \\q is not known"), ("a @ b", "cannot read @") })
                Check("cannot read " + text, Thrown(() => GdScript.Parse(text)) is FormatException e && e.Message == message);

            foreach (var entry in new[] { "Type::Member", "res://a.gdc", "res://a.gdc::f(\"x)", "res://a.gdc::f", "res://a.gdc::(a)", "res://a.gdc::f a b", "res://a.gdc::f(a", "res://a.gdc::f(a) x", "res://a.gdc::f(a):" })
                Same("not an entry: " + entry, null, GdScript.ParseEntry(entry));
            var plain = GdScript.ParseEntry("res://s/a.gdc::f(a, b)");
            Check("a function with its parameters", plain.Script == "res://s/a.gdc" && plain.Function == "f" && GdScript.Text(plain.Header) == "f(a, b)" && plain.Line == null);
            var line = GdScript.ParseEntry("res://a.gdc::f(g(x)): out(\"y\")");
            Check("and a line of it", line.Function == "f" && GdScript.Text(line.Header) == "f(g(x))" && GdScript.Text(line.Line) == "out(\"y\")");

            Section("requires of a GDScript mod");
            var script = Godot.Lines("var top = 1", "func f(a, b):", "\tif a:", "\t\tout(\"y\")", "\tout(\"y\") + 1", "func twice():", "\tpass", "func twice():", "\tpass",
                "func g():", "\tout(\"z\")", "\tout(\"z\")", "func", "func h(", "\tpass");
            var mod = Path.Combine(dir, "mod");
            Directory.CreateDirectory(Path.Combine(mod, "deep"));
            File.WriteAllBytes(Path.Combine(mod, "a.pck"), Godot.Pack(new Dictionary<string, byte[]> { ["res://other.gdc"] = good }));
            File.WriteAllBytes(Path.Combine(mod, "deep", "b.pck"), Godot.Pack(new Dictionary<string, byte[]> { ["res://s.gdc"] = Godot.Script(script) }));
            Same("each entry the scripts do not meet, and why", new[]
            {
                "res://s.gdc::f(a) (it has func f(a, b):)",
                "res://s.gdc::nope() (no function nope)",
                "res://s.gdc::twice() (twice 2 times)",
                "res://s.gdc::f(a, b): out(\"x\") (no line out(\"x\") in f)",
                "res://s.gdc::g(): out(\"z\") (the line out(\"z\") 2 times in g)",
                "res://none.gdc::f() (no such script in the mod's .pck files)",
                "res://s.gdc::f(a, b) x (not res://script.gdc::function(parameters), with \": line\" or without)",
            }, GdScript.Check(new[]
            {
                "res://s.gdc::f(a, b)", "res://s.gdc::f(a, b): out(\"y\")", "res://s.gdc::f(a, b): out(\"y\") + 1", "res://s.gdc::f(a)", "res://s.gdc::nope()", "res://s.gdc::twice()",
                "res://s.gdc::f(a, b): out(\"x\")", "res://s.gdc::g(): out(\"z\")", "res://none.gdc::f()", "res://s.gdc::f(a, b) x",
            }, new[] { mod }));
            Same("a function whose header has no colon: what is there", new[] { "res://s.gdc::h() (it has func h()" }, GdScript.Check(new[] { "res://s.gdc::h()" }, new[] { mod }));
            File.WriteAllBytes(Path.Combine(mod, "deep", "b.pck"), new byte[] { 9 });
            Check("a pack it cannot read stops the check", Thrown(() => GdScript.Check(new[] { "res://s.gdc::f()" }, new[] { mod })) is InvalidDataException e2 && e2.Message == "b.pck is no Godot pack");
            Same("no entries, nothing read", new string[0], GdScript.Check(new string[0], new[] { mod }));
        }
    }
}
