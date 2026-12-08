// Shared by the builder and the GDWeave tests (tests-gdweave links this file).
// Reads Godot 3 packs (.pck) and the compiled GDScript in them (.gdc, bytecode 13 of Godot 3.5),
// for the "requires" entries of adapters whose mod is GDScript. Reads only, and stops at anything
// it does not know.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Kastrel.Connect.Build;

static class GdScript
{
    /// <summary>
    /// A token as Godot's GDScript tokenizer makes it. <see cref="Type"/> is Godot 3.5's number of
    /// the token (GDWeave's TokenType). <see cref="Value"/> is the name of an identifier, the value
    /// of a constant (null, bool, long, double or string), the number of a built-in type or
    /// function, or the indentation that follows a newline.
    /// </summary>
    public sealed record Token(int Type, object? Value = null);

    public const int Identifier = 1, Constant = 2, BuiltInType = 4, BuiltInFunc = 5, Pass = 45, Function = 48,
        ParenthesisOpen = 80, ParenthesisClose = 81, Colon = 86, Newline = 89, Eof = 96;

    // how each token is written, by number; # for those written otherwise
    static readonly string[] Spelling = ("# # # self # # in == != < <= > >= and or not + - * / % << >> = += -= *= /= %= <<= >>= &= |= ^= & | ^ ~ "
        + "if elif else for while break continue pass return match func class class_name extends is onready tool static export setget const var as void enum preload assert yield signal breakpoint "
        + "remote sync master slave puppet remotesync mastersync puppetsync [ ] { } ( ) , ; . ? : $ -> # PI TAU _ INF NAN # # #").Split(' ');

    static readonly string[] Types = ("# bool int float String Vector2 Rect2 Vector3 Transform2D Plane Quat AABB Basis Transform Color NodePath RID Object "
        + "Dictionary Array PoolByteArray PoolIntArray PoolRealArray PoolStringArray PoolVector2Array PoolVector3Array PoolColorArray").Split(' ');

    static readonly string[] Functions = ("sin cos tan sinh cosh tanh asin acos atan atan2 sqrt fmod fposmod posmod floor ceil round abs sign pow log exp "
        + "is_nan is_inf is_equal_approx is_zero_approx ease decimals step_decimals stepify lerp lerp_angle inverse_lerp range_lerp smoothstep move_toward "
        + "dectime randomize randi randf rand_range seed rand_seed deg2rad rad2deg linear2db db2linear polar2cartesian cartesian2polar wrapi wrapf max min "
        + "clamp nearest_po2 weakref funcref convert typeof type_exists char ord str print printt prints printerr printraw print_debug push_error push_warning "
        + "var2str str2var var2bytes bytes2var range load inst2dict dict2inst validate_json parse_json to_json hash Color8 ColorN print_stack get_stack "
        + "instance_from_id len is_instance_valid deep_equal").Split(' ');

    // ------------------------------------------------------------------------------------ reading

    /// <summary>The files of a Godot 3 pack by path ("res://..."): where each starts in the pack and how long it is.</summary>
    public static Dictionary<string, (long Offset, long Size)> ReadPack(string file)
    {
        var name = Path.GetFileName(file);
        using var stream = File.OpenRead(file);
        var r = new BinaryReader(stream);
        try
        {
            if (stream.Length < 4 || r.ReadUInt32() != 0x43504447) throw new InvalidDataException(name + " is no Godot pack");
            var format = r.ReadUInt32();
            if (format != 1) throw new InvalidDataException(name + ": pack format " + format + " is not known (Godot 3 writes 1)");
            stream.Position += 3 * 4 + 16 * 4; // engine version, reserved
            var count = r.ReadUInt32();
            var files = new Dictionary<string, (long, long)>();
            for (uint i = 0; i < count; i++)
            {
                var length = r.ReadInt32();
                if (length < 0 || length > 4096) throw new InvalidDataException(name + " is broken");
                var path = Encoding.UTF8.GetString(r.ReadBytes(length)).TrimEnd('\0');
                var offset = r.ReadInt64();
                var size = r.ReadInt64();
                r.ReadBytes(16); // md5
                if (offset < 0 || size < 0 || offset + size > stream.Length) throw new InvalidDataException(name + " is broken");
                files[path] = (offset, size);
            }
            return files;
        }
        catch (EndOfStreamException)
        {
            throw new InvalidDataException(name + " is broken");
        }
    }

    /// <summary>The tokens of a compiled GDScript. <paramref name="name"/> is for messages.</summary>
    public static List<Token> ReadScript(string name, byte[] data)
    {
        var r = new BinaryReader(new MemoryStream(data));
        try
        {
            if (data.Length < 4 || r.ReadUInt32() != 0x43534447) throw new InvalidDataException(name + " is no compiled GDScript");
            var version = r.ReadUInt32();
            if (version != 13) throw new InvalidDataException(name + ": bytecode version " + version + " is not known (Godot 3.5 writes 13)");
            uint ni = r.ReadUInt32(), nc = r.ReadUInt32(), lines = r.ReadUInt32(), count = r.ReadUInt32();
            // each takes 4 bytes at least
            if (ni > data.Length / 4 || nc > data.Length / 4 || lines > data.Length / 8 || count > data.Length) throw new InvalidDataException(name + " is broken");
            var identifiers = new string[ni];
            var constants = new object?[nc];
            for (int i = 0; i < identifiers.Length; i++)
            {
                var bytes = r.ReadBytes(r.ReadInt32());
                for (int j = 0; j < bytes.Length; j++) bytes[j] ^= 0xB6;
                // as Godot reads it: up to the first zero, whatever pads it after that
                var end = Array.IndexOf(bytes, (byte)0);
                identifiers[i] = Encoding.UTF8.GetString(bytes, 0, end < 0 ? bytes.Length : end);
            }
            for (int i = 0; i < constants.Length; i++)
            {
                // what GDWeave reads; with anything else it leaves the script as it is, and no adapter runs
                var header = r.ReadUInt32();
                var wide = (header & 0x10000) != 0;
                constants[i] = (header & ~0x10000u) switch
                {
                    0 => null,
                    1 => r.ReadUInt32() != 0,
                    2 => wide ? r.ReadInt64() : (long)r.ReadInt32(),
                    3 => wide ? r.ReadDouble() : (double)r.ReadSingle(),
                    4 => ReadText(r),
                    var other => throw new InvalidDataException(name + ": a constant of Variant type " + other + ", which GDWeave cannot read (it reads null, bool, int, float and String)"),
                };
            }
            r.ReadBytes((int)lines * 8);
            var tokens = new List<Token>();
            for (uint i = 0; i < count; i++)
            {
                uint token = r.ReadByte();
                if ((token & 0x80) != 0) token = (token | (uint)r.ReadByte() << 8 | (uint)r.ReadByte() << 16 | (uint)r.ReadByte() << 24) & ~0x80u;
                int type = (int)(token & 0xFF), arg = (int)(token >> 8);
                tokens.Add(type switch
                {
                    Identifier => new Token(type, identifiers[arg]),
                    Constant => new Token(type, constants[arg]),
                    BuiltInType or BuiltInFunc or Newline => new Token(type, arg),
                    < 98 => new Token(type),
                    _ => throw new InvalidDataException(name + ": token " + type + " is not known"),
                });
            }
            return tokens;
        }
        catch (Exception e) when (e is EndOfStreamException or IndexOutOfRangeException or OverflowException or ArgumentException)
        {
            throw new InvalidDataException(name + " is broken");
        }
    }

    static string ReadText(BinaryReader r)
    {
        var length = r.ReadInt32();
        var text = Encoding.UTF8.GetString(r.ReadBytes(length));
        r.ReadBytes((4 - length % 4) % 4);
        return text;
    }

    // ------------------------------------------------------------------------------------ writing

    /// <summary>A token as GDScript writes it.</summary>
    public static string Text(Token t) => t.Type switch
    {
        Identifier => (string)t.Value!,
        Constant => t.Value switch
        {
            null => "null",
            bool b => b ? "true" : "false",
            double d => d.ToString("0.0###############", CultureInfo.InvariantCulture),
            string s => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\t", "\\t") + "\"",
            var v => Convert.ToString(v, CultureInfo.InvariantCulture)!,
        },
        BuiltInType => Types[(int)t.Value!],
        BuiltInFunc => Functions[(int)t.Value!],
        Newline => "\n" + new string('\t', (int)(t.Value ?? 0)),
        _ => Spelling[t.Type],
    };

    /// <summary>Tokens as GDScript, a space between two unless a bracket, comma, period or colon is next to it.</summary>
    public static string Text(IEnumerable<Token> tokens)
    {
        var s = new StringBuilder();
        Token? last = null;
        foreach (var t in tokens)
        {
            if (last != null && last.Type is not (ParenthesisOpen or 76 or 84 or Newline) && t.Type is not (ParenthesisOpen or ParenthesisClose or 76 or 77 or 82 or 84 or Colon or Newline)) s.Append(' ');
            s.Append(Text(t));
            last = t;
        }
        return s.ToString();
    }

    /// <summary>The tokens of a piece of GDScript on one line. Throws a FormatException at anything it cannot read.</summary>
    public static List<Token> Parse(string text)
    {
        var tokens = new List<Token>();
        for (int i = 0; i < text.Length;)
        {
            var c = text[i];
            if (c is ' ' or '\t') { i++; continue; }
            if (c == '"')
            {
                var s = new StringBuilder();
                for (i++; ; i++)
                {
                    if (i >= text.Length) throw new FormatException("a string without its closing quote");
                    if (text[i] == '"') break;
                    if (text[i] != '\\') { s.Append(text[i]); continue; }
                    if (++i >= text.Length) throw new FormatException("a string without its closing quote");
                    s.Append(text[i] switch { '\\' => '\\', '"' => '"', 'n' => '\n', 't' => '\t', var x => throw new FormatException("the escape \\" + x + " is not known") });
                }
                tokens.Add(new Token(Constant, s.ToString()));
                i++;
                continue;
            }
            var start = i;
            if (char.IsDigit(c))
            {
                while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.')) i++;
                var number = text[start..i];
                // an int stays an int, as in Godot's constants: a requires line with 1 must not look for 1.0
                tokens.Add(new Token(Constant, number.Contains('.') ? double.Parse(number, CultureInfo.InvariantCulture) : (object)long.Parse(number, CultureInfo.InvariantCulture)));
                continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                var word = text[start..i];
                tokens.Add(word switch
                {
                    "true" or "false" => new Token(Constant, word == "true"),
                    "null" => new Token(Constant),
                    _ when Array.IndexOf(Spelling, word) is var k and >= 0 => new Token(k),
                    _ when Array.IndexOf(Types, word) is var k and > 0 => new Token(BuiltInType, k),
                    _ when Array.IndexOf(Functions, word) is var k and >= 0 => new Token(BuiltInFunc, k),
                    _ => new Token(Identifier, word),
                });
                continue;
            }
            // the longest symbol that fits
            var symbol = Enumerable.Range(0, Spelling.Length).Where(k => Spelling[k] != "#" && !char.IsLetter(Spelling[k][0]) && Spelling[k] != "_" && string.CompareOrdinal(text, i, Spelling[k], 0, Spelling[k].Length) == 0)
                .OrderByDescending(k => Spelling[k].Length).Select(k => (int?)k).FirstOrDefault()
                ?? throw new FormatException("cannot read " + c);
            tokens.Add(new Token(symbol));
            i += Spelling[symbol].Length;
        }
        return tokens;
    }

    // ------------------------------------------------------------------------------------ requires

    /// <summary>
    /// An entry of "requires" for a GDScript mod: "res://path.gdc::function(parameters)", the
    /// function with exactly these parameters, and optionally ": line", a line of it that has to be
    /// there exactly once, alone on its line.
    /// </summary>
    public sealed record Entry(string Script, string Function, List<Token> Header, List<Token>? Line);

    /// <summary>The entry, or null when it is not written that way.</summary>
    public static Entry? ParseEntry(string entry)
    {
        var sep = entry.IndexOf("::", StringComparison.Ordinal);
        if (!entry.StartsWith("res://", StringComparison.Ordinal) || sep < 0) return null;
        List<Token> tokens;
        try { tokens = Parse(entry[(sep + 2)..]); }
        catch (FormatException) { return null; }
        if (tokens.Count < 3 || tokens[0].Type != Identifier || tokens[1].Type != ParenthesisOpen) return null;
        int close = -1, depth = 0;
        for (int i = 1; i < tokens.Count && close < 0; i++)
        {
            if (tokens[i].Type == ParenthesisOpen) depth++;
            else if (tokens[i].Type == ParenthesisClose && --depth == 0) close = i;
        }
        if (close < 0) return null;
        var header = tokens.Take(close + 1).ToList();
        if (close == tokens.Count - 1) return new Entry(entry[..sep], (string)tokens[0].Value!, header, null);
        if (tokens[close + 1].Type != Colon || close + 2 == tokens.Count) return null;
        return new Entry(entry[..sep], (string)tokens[0].Value!, header, tokens.Skip(close + 2).ToList());
    }

    /// <summary>The functions of a script: the header from "func" to its colon, and the tokens up to the next function.</summary>
    public static List<(string Name, List<Token> Header, List<Token> Body)> FunctionsOf(List<Token> script)
    {
        var starts = Enumerable.Range(0, script.Count).Where(i => script[i].Type == Function).Append(script.Count).ToList();
        var functions = new List<(string, List<Token>, List<Token>)>();
        for (int f = 0; f + 1 < starts.Count; f++)
        {
            var all = script.GetRange(starts[f], starts[f + 1] - starts[f]);
            if (all.Count < 2 || all[1].Type != Identifier) continue;
            int end = 1, depth = 0;
            while (end < all.Count && !(depth == 0 && all[end].Type == Colon) && all[end].Type != Newline)
            {
                if (all[end].Type == ParenthesisOpen) depth++;
                if (all[end].Type == ParenthesisClose) depth--;
                end++;
            }
            if (end < all.Count && all[end].Type == Colon) end++;
            functions.Add(((string)all[1].Value!, all.Take(end).ToList(), all.Skip(end).ToList()));
        }
        return functions;
    }

    /// <summary>How often <paramref name="line"/> stands alone on a line of <paramref name="tokens"/>.</summary>
    public static int Count(List<Token> tokens, List<Token> line)
    {
        var n = 0;
        for (int i = 0; i + line.Count + 1 < tokens.Count; i++)
            if (tokens[i].Type == Newline && tokens[i + line.Count + 1].Type == Newline && Same(tokens.GetRange(i + 1, line.Count), line)) n++;
        return n;
    }

    /// <summary>The same tokens, whatever the indentation after a newline.</summary>
    public static bool Same(List<Token> a, List<Token> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.Type == p.Second.Type && (p.First.Type == Newline || Equals(p.First.Value, p.Second.Value)));

    /// <summary>
    /// The entries of "requires" that start with res:// and that the scripts in the .pck files
    /// below <paramref name="dirs"/> do not meet, each with the reason. Throws an
    /// InvalidDataException at a pack or script it cannot read.
    /// </summary>
    public static List<string> Check(IEnumerable<string> requires, IEnumerable<string> dirs)
    {
        var packs = dirs.SelectMany(d => Directory.EnumerateFiles(d, "*.pck", SearchOption.AllDirectories)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        var tables = new Dictionary<string, Dictionary<string, (long Offset, long Size)>>();
        var scripts = new Dictionary<string, List<Token>?>();
        var missing = new List<string>();
        foreach (var r in requires)
        {
            var e = ParseEntry(r);
            if (e == null)
            {
                missing.Add(r + " (not res://script.gdc::function(parameters), with \": line\" or without)");
                continue;
            }
            if (!scripts.TryGetValue(e.Script, out var script))
            {
                foreach (var pack in packs)
                {
                    if (!tables.TryGetValue(pack, out var table)) tables[pack] = table = ReadPack(pack);
                    if (!table.TryGetValue(e.Script, out var at)) continue;
                    using var stream = File.OpenRead(pack);
                    stream.Position = at.Offset;
                    var bytes = new byte[at.Size];
                    stream.ReadExactly(bytes);
                    script = ReadScript(e.Script, bytes);
                    break;
                }
                scripts[e.Script] = script;
            }
            var problem = script == null ? "no such script in the mod's .pck files" : Problem(script, e);
            if (problem != null) missing.Add(r + " (" + problem + ")");
        }
        return missing;
    }

    static string? Problem(List<Token> script, Entry e)
    {
        var functions = FunctionsOf(script).Where(f => f.Name == e.Function).ToList();
        if (functions.Count != 1) return functions.Count == 0 ? "no function " + e.Function : e.Function + " " + functions.Count + " times";
        var (_, header, body) = functions[0];
        if (!Same(header, e.Header.Prepend(new Token(Function)).Append(new Token(Colon)).ToList())) return "it has " + Text(header);
        if (e.Line == null) return null;
        var n = Count(body, e.Line);
        return n == 1 ? null : n == 0 ? "no line " + Text(e.Line) + " in " + e.Function : "the line " + Text(e.Line) + " " + n + " times in " + e.Function;
    }
}
