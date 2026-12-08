// The GDWeave kit. Mods of GDWeave games are GDScript inside a .pck, out of reach of C# while the
// game runs, so an adapter adds a line to the mod's own script while Godot loads it, the way the
// adapters of the BepInEx 5 kit add a postfix to a method. Compiled into every adapter of this kit
// (internal, so adapters never clash).
using System.Collections.Generic;
using System.Linq;
using GDWeave.Godot;
using GDWeave.Godot.Variants;
using GDWeave.Modding;
using Serilog;

namespace Kastrel.Connect.Kit
{
    /// <summary>Tokens of GDScript, the way Godot's tokenizer makes them.</summary>
    internal static class Gd
    {
        public static Token Name(string name)
        {
            return new IdentifierToken(name);
        }

        /// <summary>A string constant. It is stored as it is, so nothing in it needs escaping.</summary>
        public static Token Text(string value)
        {
            return new ConstantToken(new StringVariant(value));
        }

        public static Token Symbol(TokenType type)
        {
            return new Token(type);
        }

        /// <summary>`method("a", "b")`.</summary>
        public static Token[] Call(string method, params string[] args)
        {
            var tokens = new List<Token> { Name(method), Symbol(TokenType.ParenthesisOpen) };
            for (int i = 0; i < args.Length; i++)
            {
                if (i > 0) tokens.Add(Symbol(TokenType.Comma));
                tokens.Add(Text(args[i]));
            }
            tokens.Add(Symbol(TokenType.ParenthesisClose));
            return tokens.ToArray();
        }
    }

    /// <summary>
    /// Adds a line to a script of the mod while Godot loads it: right after the line
    /// <c>after</c> of the function <c>function</c>, with that line's indentation. GDWeave hands
    /// every load the script as the mod shipped it. When that line is not there exactly once,
    /// nothing is added; when the line follows it already, nothing is added twice.
    /// List the function and the line in "requires" of adapter.json:
    /// "res://script.gdc::function(parameters): line".
    /// </summary>
    internal sealed class AddLine : IScriptMod
    {
        readonly ILogger log;
        readonly string script, function;
        readonly Token[] after, line;

        public AddLine(ILogger log, string script, string function, Token[] after, Token[] line)
        {
            this.log = log;
            this.script = script;
            this.function = function;
            this.after = after;
            this.line = line;
        }

        public bool ShouldRun(string path)
        {
            return path == script;
        }

        public IEnumerable<Token> Modify(string path, IEnumerable<Token> tokens)
        {
            var list = tokens.ToList();
            // the newline before each line that is exactly `after`, inside the function
            var found = new List<int>();
            var inside = false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Type == TokenType.PrFunction) inside = i + 1 < list.Count && list[i + 1] is IdentifierToken f && f.Name == function;
                else if (inside && IsLine(list, i, after)) found.Add(i);
            }
            if (found.Count != 1)
            {
                log.Warning("{Function:l} in {Script:l} has {Count} places to add to instead of one. The mod changed; connect in the game as usual.", function, script, found.Count);
                return list;
            }
            var end = found[0] + 1 + after.Length;
            if (IsLine(list, end, line))
            {
                log.Information("{Script:l} has the line already.", script);
                return list;
            }
            var result = list.Take(end).ToList();
            result.Add(new Token(TokenType.Newline, list[found[0]].AssociatedData));
            result.AddRange(line.Select(Copy));
            result.AddRange(list.Skip(end));
            log.Information("Added a line to {Function:l} in {Script:l}.", function, script);
            return result;
        }

        /// <summary>Whether the tokens from <paramref name="newline"/> on are a newline, exactly <paramref name="tokens"/>, and a newline.</summary>
        static bool IsLine(List<Token> list, int newline, Token[] tokens)
        {
            var close = newline + 1 + tokens.Length;
            if (close >= list.Count || list[newline].Type != TokenType.Newline || list[close].Type != TokenType.Newline) return false;
            for (int i = 0; i < tokens.Length; i++)
                if (!Same(list[newline + 1 + i], tokens[i])) return false;
            return true;
        }

        static bool Same(Token a, Token b)
        {
            if (a.Type != b.Type) return false;
            var name = b as IdentifierToken;
            if (name != null) return a is IdentifierToken n && n.Name == name.Name;
            var constant = b as ConstantToken;
            if (constant != null) return a is ConstantToken c && c.Value.Equals(constant.Value);
            return a.AssociatedData == b.AssociatedData;
        }

        /// <summary>A new token for each load: GDWeave writes the script's indices into the ones it gets.</summary>
        static Token Copy(Token t)
        {
            var name = t as IdentifierToken;
            if (name != null) return new IdentifierToken(name.Name);
            var constant = t as ConstantToken;
            if (constant != null) return new ConstantToken((Variant)constant.Value.Clone());
            return new Token(t.Type, t.AssociatedData);
        }
    }
}
