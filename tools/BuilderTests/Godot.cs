using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Token = Kastrel.Connect.Build.GdScript.Token;

namespace Kastrel.Connect.Build.Tests
{
    /// <summary>Writes Godot 3 packs and compiled GDScript (bytecode 13) the way Godot 3.5 does, for the reader's checks.</summary>
    static class Godot
    {
        /// <summary>A compiled script of these tokens. <paramref name="constantTypes"/> overrides the Variant type written for a constant, by its index.</summary>
        public static byte[] Script(IEnumerable<Token> tokens, Dictionary<int, uint> constantTypes = null, uint version = 13)
        {
            var list = tokens.ToList();
            var identifiers = list.Where(t => t.Type == GdScript.Identifier).Select(t => (string)t.Value).Distinct().ToList();
            var constants = new List<object>();
            foreach (var t in list.Where(t => t.Type == GdScript.Constant)) if (!constants.Any(c => Equals(c, t.Value))) constants.Add(t.Value);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(0x43534447u);
            w.Write(version);
            w.Write((uint)identifiers.Count);
            w.Write((uint)constants.Count);
            w.Write(1u);
            w.Write((uint)list.Count);
            foreach (var id in identifiers)
            {
                // zero-terminated and padded to 4 bytes, all of it XORed
                var bytes = Encoding.UTF8.GetBytes(id).Concat(new byte[4 - Encoding.UTF8.GetByteCount(id) % 4]).ToArray();
                w.Write(bytes.Length);
                w.Write(bytes.Select(b => (byte)(b ^ 0xB6)).ToArray());
            }
            for (int i = 0; i < constants.Count; i++)
            {
                var c = constants[i];
                if (constantTypes != null && constantTypes.TryGetValue(i, out var type)) { w.Write(type); continue; }
                switch (c)
                {
                    case null: w.Write(0u); break;
                    case bool b: w.Write(1u); w.Write(b ? 1u : 0u); break;
                    case long l when l is >= int.MinValue and <= int.MaxValue: w.Write(2u); w.Write((int)l); break;
                    case long l: w.Write(2u | 0x10000); w.Write(l); break;
                    case double d when (float)d == d: w.Write(3u); w.Write((float)d); break;
                    case double d: w.Write(3u | 0x10000); w.Write(d); break;
                    case string s:
                        var bytes = Encoding.UTF8.GetBytes(s);
                        w.Write(4u);
                        w.Write(bytes.Length);
                        w.Write(bytes);
                        w.Write(new byte[(4 - bytes.Length % 4) % 4]);
                        break;
                }
            }
            w.Write(0L); // the line table: one pair
            foreach (var t in list)
            {
                var arg = t.Type switch
                {
                    GdScript.Identifier => identifiers.IndexOf((string)t.Value),
                    GdScript.Constant => constants.FindIndex(c => Equals(c, t.Value)),
                    _ => t.Value is int n ? n : 0,
                };
                var v = (uint)t.Type | (uint)arg << 8;
                if (v > 127) w.Write(v | 0x80); else w.Write((byte)v);
            }
            return ms.ToArray();
        }

        /// <summary>A script of one line per text, a tab of indentation each; a line that is a "func ...:" header starts a function.</summary>
        public static List<Token> Lines(params string[] lines)
        {
            var tokens = new List<Token>();
            foreach (var line in lines)
            {
                var indent = line.Length - line.TrimStart('\t').Length;
                if (tokens.Count > 0) tokens.Add(new Token(GdScript.Newline, indent));
                tokens.AddRange(GdScript.Parse(line));
            }
            tokens.Add(new Token(GdScript.Newline, 0));
            tokens.Add(new Token(GdScript.Eof));
            return tokens;
        }

        /// <summary>
        /// The scripts a mod has to have for these "requires" entries and nothing else: each function
        /// with its parameters, and in it the lines the entries name (or pass).
        /// </summary>
        public static Dictionary<string, byte[]> Scripts(IEnumerable<string> requires)
        {
            return requires.Select(GdScript.ParseEntry).Where(e => e != null).GroupBy(e => e.Script).ToDictionary(s => s.Key, s =>
            {
                var tokens = new List<Token>();
                foreach (var f in s.GroupBy(e => e.Function))
                {
                    tokens.Add(new Token(GdScript.Function));
                    tokens.AddRange(f.First().Header);
                    tokens.Add(new Token(GdScript.Colon));
                    var lines = f.Where(e => e.Line != null).Select(e => e.Line).ToList();
                    if (lines.Count == 0) lines.Add(new List<Token> { new Token(GdScript.Pass) });
                    foreach (var l in lines)
                    {
                        tokens.Add(new Token(GdScript.Newline, 1));
                        tokens.AddRange(l);
                    }
                    tokens.Add(new Token(GdScript.Newline, 0));
                }
                tokens.Add(new Token(GdScript.Eof));
                return Script(tokens);
            });
        }

        /// <summary>A Godot 3 pack of these files.</summary>
        public static byte[] Pack(Dictionary<string, byte[]> files, uint format = 1)
        {
            var paths = files.Keys.Select(p => (Path: p, Bytes: Encoding.UTF8.GetBytes(p))).ToList();
            var header = 4 + 4 + 12 + 64 + 4 + paths.Sum(p => 4 + p.Bytes.Length + 8 + 8 + 16);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(0x43504447u);
            w.Write(format);
            w.Write(3u); w.Write(5u); w.Write(3u);
            w.Write(new byte[64]);
            w.Write((uint)paths.Count);
            long offset = header;
            foreach (var (path, bytes) in paths)
            {
                w.Write(bytes.Length);
                w.Write(bytes);
                w.Write(offset);
                w.Write((long)files[path].Length);
                w.Write(new byte[16]);
                offset += files[path].Length;
            }
            foreach (var (path, _) in paths) w.Write(files[path]);
            return ms.ToArray();
        }
    }
}
