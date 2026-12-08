using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GDWeave;
using GDWeave.Godot;
using GDWeave.Godot.Variants;
using GDWeave.Modding;
using Kastrel.Connect.Build;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using static Kastrel.Connect.Tests.Checks;

namespace Kastrel.Connect.Tests
{
    /// <summary>What GDWeave hands a mod: its log (Serilog, as GDWeave's) and the list of script mods.</summary>
    sealed class ModInterface : IModInterface, ILogEventSink
    {
        public readonly List<string> Log = new List<string>();
        public readonly List<IScriptMod> ScriptMods = new List<IScriptMod>();

        public ModInterface()
        {
            Logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(this).CreateLogger();
        }

        public ILogger Logger { get; }
        public string[] LoadedMods { get { return new[] { "mwmw.Archipelago" }; } }
        public T ReadConfig<T>() where T : class, new() { throw new NotSupportedException("adapters keep no config"); }
        public void WriteConfig<T>(T config) where T : class { throw new NotSupportedException("adapters keep no config"); }
        public void RegisterScriptMod(IScriptMod mod) { ScriptMods.Add(mod); }
        public void Emit(LogEvent e) { Log.Add(e.Level + ": " + e.RenderMessage()); }
    }

    /// <summary>
    /// One adapter started the way GDWeave starts a mod in a new game: Kastrel's connection file in
    /// the profile (or none), then the constructor that takes the IModInterface. The scripts the
    /// game loads afterwards go through the script mods it registered (<see cref="Load"/>).
    /// </summary>
    sealed class AdapterRun
    {
        readonly ModInterface mod = new ModInterface();
        readonly string community;
        public List<string> Log { get { return mod.Log; } }
        public List<IScriptMod> ScriptMods { get { return mod.ScriptMods; } }

        /// <summary>The profile the adapter sits in, as far as it looks: the tests' own folder.</summary>
        static string State { get { return Path.Combine(AppContext.BaseDirectory, "_state"); } }

        public AdapterRun(Type adapter, string community, string connectionJson)
        {
            this.community = community;
            Stop();
            if (connectionJson != null)
            {
                var file = Path.Combine(State, "kastrel-local", "archipelago-connect.json");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, connectionJson);
            }
            var ctor = adapter.GetConstructor(new[] { typeof(IModInterface) }) ?? throw new MissingMethodException(adapter.FullName + " has no constructor GDWeave calls");
            try { ctor.Invoke(new object[] { mod }); }
            catch (System.Reflection.TargetInvocationException e) when (e.InnerException != null) { throw e.InnerException; }
            // a script the adapter changes has to be one its entries describe, or nothing checks it against the mod
            var scripts = Script.Entries(community).Select(e => e.Script).Distinct().ToList();
            foreach (var m in ScriptMods)
                Check("the script it changes is named in adapter.json \"requires\"", scripts.Any(m.ShouldRun), string.Join(", ", scripts));
        }

        /// <summary>The game ended: Kastrel's file goes.</summary>
        public static void Stop()
        {
            if (Directory.Exists(State)) Directory.Delete(State, true);
        }

        /// <summary>A connection file as Kastrel writes it.</summary>
        public static string Connection(int port, string role = "host", string slot = "Mag", string password = "secret")
        {
            string Json(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\""; }
            return "{\"protocol\":1,\"host\":\"127.0.0.1\",\"port\":" + port + ",\"slot\":" + Json(slot) + (password == null ? "" : ",\"password\":" + Json(password))
                + ",\"game\":\"WEBFISHING\",\"role\":\"" + role + "\"}";
        }

        /// <summary>The script as the mod's entries describe it, loaded by the game.</summary>
        public List<GdScript.Token> Load(string path)
        {
            return Load(path, Script.Fixture(community, path));
        }

        public List<GdScript.Token> Load(string path, List<GdScript.Token> script)
        {
            return Script.Load(ScriptMods, path, script, Log);
        }
    }

    /// <summary>Scripts for the tests, made with GDWeave's own GodotScriptFile and read back with the build's reader.</summary>
    static class Script
    {
        /// <summary>The repository, from where the tests run.</summary>
        static string Repo
        {
            get
            {
                for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                    if (Directory.Exists(Path.Combine(d.FullName, "games")) && Directory.Exists(Path.Combine(d.FullName, "kits"))) return d.FullName;
                throw new DirectoryNotFoundException("not inside the repository");
            }
        }

        /// <summary>The GDScript entries of "requires" in the game's adapter.json.</summary>
        public static List<GdScript.Entry> Entries(string community)
        {
            var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(Repo, "games", community, "adapter", "adapter.json")));
            return json["requires"].AsArray().Select(r => (string)r).Where(r => r.StartsWith("res://", StringComparison.Ordinal))
                .Select(r => GdScript.ParseEntry(r) ?? throw new FormatException("not a GDScript entry: " + r)).ToList();
        }

        /// <summary>
        /// The stand-in of a script of the mod: its functions the entries name, each with exactly the
        /// header and the lines they name (or pass). The build finds each of these in the newest
        /// version of the mod, so the adapter gets here what it gets there, as far as it looks.
        /// </summary>
        public static List<GdScript.Token> Fixture(string community, string path)
        {
            var tokens = new List<GdScript.Token>();
            var entries = Entries(community).Where(e => e.Script == path).ToList();
            foreach (var function in entries.Select(e => e.Function).Distinct())
            {
                var mine = entries.Where(e => e.Function == function).ToList();
                tokens.Add(new GdScript.Token(GdScript.Function));
                tokens.AddRange(mine[0].Header);
                tokens.Add(new GdScript.Token(GdScript.Colon));
                var lines = mine.Where(e => e.Line != null).Select(e => e.Line).ToList();
                if (lines.Count == 0) lines.Add(new List<GdScript.Token> { new GdScript.Token(GdScript.Pass) });
                foreach (var line in lines)
                {
                    tokens.Add(new GdScript.Token(GdScript.Newline, 1));
                    tokens.AddRange(line);
                }
                tokens.Add(new GdScript.Token(GdScript.Newline, 0));
            }
            tokens.Add(new GdScript.Token(GdScript.Eof));
            return tokens;
        }

        /// <summary>A script written out, one line per text, tabs for the indentation.</summary>
        public static List<GdScript.Token> Of(params string[] lines)
        {
            var tokens = new List<GdScript.Token>();
            for (int i = 0; i < lines.Length; i++)
            {
                var text = lines[i].TrimStart('\t');
                if (i > 0) tokens.Add(new GdScript.Token(GdScript.Newline, lines[i].Length - text.Length));
                tokens.AddRange(GdScript.Parse(text));
            }
            tokens.Add(new GdScript.Token(GdScript.Newline, 0));
            tokens.Add(new GdScript.Token(GdScript.Eof));
            return tokens;
        }

        /// <summary>Its lines, tabs for the indentation. A sequence, so that Same compares the lines one by one.</summary>
        public static IEnumerable<string> Lines(List<GdScript.Token> script)
        {
            var lines = new List<string>();
            var line = new List<GdScript.Token>();
            var indent = 0;
            foreach (var t in script.Append(new GdScript.Token(GdScript.Newline, 0)))
            {
                if (t.Type != GdScript.Newline) { if (t.Type != GdScript.Eof) line.Add(t); continue; }
                if (line.Count > 0) lines.Add(new string('\t', indent) + GdScript.Text(line));
                line.Clear();
                indent = (int)t.Value;
            }
            return lines;
        }

        /// <summary>The compiled script, written by GDWeave's GodotScriptFile.</summary>
        public static byte[] Compile(List<GdScript.Token> script)
        {
            var header = new byte[24];
            BitConverter.GetBytes(GodotScriptFile.Magic).CopyTo(header, 0);
            BitConverter.GetBytes(GodotScriptFile.Version).CopyTo(header, 4);
            var file = new GodotScriptFile(new BinaryReader(new MemoryStream(header)));
            foreach (var t in script)
            {
                switch (t.Type)
                {
                    case GdScript.Identifier:
                        var name = (string)t.Value;
                        if (!file.Identifiers.Contains(name)) file.Identifiers.Add(name);
                        file.Tokens.Add(new Token(TokenType.Identifier, (uint)file.Identifiers.IndexOf(name)));
                        break;
                    case GdScript.Constant:
                        Variant v = t.Value switch
                        {
                            null => new NilVariant(),
                            bool b => new BoolVariant(b),
                            long l => new IntVariant(l),
                            double d => new RealVariant(d),
                            _ => new StringVariant((string)t.Value),
                        };
                        if (!file.Constants.Any(c => c.Equals(v))) file.Constants.Add(v);
                        file.Tokens.Add(new Token(TokenType.Constant, (uint)file.Constants.FindIndex(c => c.Equals(v))));
                        break;
                    case GdScript.Newline:
                        // as Godot writes it: an indentation of 0 in one byte
                        file.Tokens.Add(new Token(TokenType.Newline, (int)t.Value == 0 ? null : (uint?)(int)t.Value));
                        break;
                    case GdScript.BuiltInType:
                    case GdScript.BuiltInFunc:
                        file.Tokens.Add(new Token((TokenType)t.Type, (uint)(int)t.Value));
                        break;
                    default:
                        file.Tokens.Add(new Token((TokenType)t.Type));
                        break;
                }
            }
            return Write(file);
        }

        static byte[] Write(GodotScriptFile file)
        {
            var output = new MemoryStream();
            file.Write(new BinaryWriter(output));
            return output.ToArray();
        }

        /// <summary>
        /// What GDWeave does when Godot loads a compiled script (Hooks.SetCodeBufferDetour): parse
        /// it, run the script mods, write it back. Returns the script Godot gets, read by the build's reader.
        /// </summary>
        public static List<GdScript.Token> Load(List<IScriptMod> mods, string path, List<GdScript.Token> script, List<string> log)
        {
            var data = Compile(script);
            var file = new GodotScriptFile(new BinaryReader(new MemoryStream(data)));
            var ran = false;
            try { ran = new ScriptModder(mods).Run(file, path); }
            catch (Exception e) { log.Add("Error: Failed to run mod on " + path + ": " + e.Message); }
            return GdScript.ReadScript(path, ran ? Write(file) : data);
        }
    }
}
