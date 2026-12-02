// dotnet run --project tools/BuilderTests
//     Checks the Builder. The whole builds take a few minutes: they build a copy of this repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Kastrel.Connect.Build.Tests
{
    static partial class Checks
    {
        static int failed;

        static int Main()
        {
            var temp = Path.Combine(Path.GetTempPath(), "kastrel-builder-checks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var cwd = Environment.CurrentDirectory;
            try
            {
                Helpers(temp);
                SignatureReading();
                StandInComparison();
                Members(temp);
                Hashes(temp);
                Scaffold(temp);
                using (var store = new Thunderstore())
                {
                    Program.Thunderstore = store.Url;
                    Downloads(temp, store);
                    Builds(temp, store);
                }
            }
            finally
            {
                Environment.CurrentDirectory = cwd;
                try { Directory.Delete(temp, true); } catch (Exception e) { Console.WriteLine("could not clean up " + temp + ": " + e.Message); }
            }
            Console.WriteLine();
            Console.WriteLine(failed == 0 ? "all checks passed" : failed + " checks failed");
            return failed == 0 ? 0 : 1;
        }

        static void Section(string title)
        {
            Console.WriteLine();
            Console.WriteLine("== " + title);
        }

        static void Check(string name, bool ok, string detail = null)
        {
            Console.WriteLine((ok ? "ok   " : "FAIL ") + name + (ok || detail == null ? "" : "\n     " + detail));
            if (!ok) failed++;
        }

        static void Same<T>(string name, T expected, T actual)
        {
            Check(name, EqualityComparer<T>.Default.Equals(expected, actual), "expected " + expected + ", got " + actual);
        }

        static void Same(string name, IEnumerable<string> expected, IEnumerable<string> actual)
        {
            var e = expected.ToList();
            var a = actual.ToList();
            Check(name, e.SequenceEqual(a), "expected [" + string.Join(" | ", e) + "]\n     got      [" + string.Join(" | ", a) + "]");
        }

        static Exception Thrown(Action a)
        {
            try { a(); return null; }
            catch (AggregateException e) { return e.InnerException; }
            catch (Exception e) { return e; }
        }

        /// <summary>What <paramref name="f"/> wrote to the console, out and error, while it ran.</summary>
        static string Output(Func<int> f, out int result)
        {
            var (o, e) = (Console.Out, Console.Error);
            var w = new StringWriter();
            Console.SetOut(w);
            Console.SetError(w);
            try { result = f(); }
            finally { Console.SetOut(o); Console.SetError(e); }
            var text = w.ToString();
            Console.Write(text.Length > 4000 ? text[..2000] + "\n[...]\n" + text[^2000..] : text);
            return text;
        }

        static int Run(params string[] args)
        {
            return Program.Main(args).GetAwaiter().GetResult();
        }

        /// <summary>This repository, from where the checks run.</summary>
        static string Repo
        {
            get
            {
                for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                    if (Directory.Exists(Path.Combine(d.FullName, "games")) && Directory.Exists(Path.Combine(d.FullName, "tools", "Builder"))) return d.FullName;
                throw new DirectoryNotFoundException("not inside the repository");
            }
        }

        /// <summary>A copy of what a build reads: games, kit, lib, tests, the Builder's sources and the tools manifest.</summary>
        static string CopyRepo(string to)
        {
            foreach (var part in new[] { "games", "kit", "lib", "tests", Path.Combine("tools", "Builder"), ".config" })
                Copy(Path.Combine(Repo, part), Path.Combine(to, part));
            return to;
        }

        static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
            foreach (var d in Directory.GetDirectories(from))
                if (Path.GetFileName(d) is not ("bin" or "obj")) Copy(d, Path.Combine(to, Path.GetFileName(d)));
        }

        static JsonObject Json(string file)
        {
            return JsonNode.Parse(File.ReadAllText(file)).AsObject();
        }

        static void Helpers(string temp)
        {
            Section("small parts");
            Check("versions compare by number", Program.Compare("1.0.10", "1.0.9") > 0 && Program.Compare("1.2.0", "1.10.0") < 0 && Program.Compare("2.0.0", "2.0.0") == 0);
            Same("the next patch version", "1.0.10", Program.NextPatch("1.0.9"));
            Same("an option's value", "x", Program.Option(new[] { "build", "--published", "x" }, "--published"));
            Check("a missing option, or one without value", Program.Option(new[] { "build" }, "--published") == null && Program.Option(new[] { "--published" }, "--published") == null);

            var root = Path.Combine(temp, "root");
            Directory.CreateDirectory(Path.Combine(root, "games", "x", "adapter"));
            Directory.CreateDirectory(Path.Combine(root, "lib"));
            Environment.CurrentDirectory = Path.Combine(root, "games", "x");
            Same("the repository is found from inside it", root, Program.FindRoot());
            Environment.CurrentDirectory = temp;
            Check("outside of it the build says so", Thrown(() => Program.FindRoot()) is Program.Problem p && p.Message.Contains("inside the archipelago-connect repository"));
            var text = Output(() => Run("build"), out var code);
            Check("and the command ends with that message and code 2", code == 2 && text.Contains("inside the archipelago-connect repository"), text);

            File.WriteAllText(Path.Combine(root, "games", "x", "adapter", "adapter.json"), "{\"name\":\"Some_Name\"}");
            Same("an adapter's package name", "Kastrel-Some_Name", Program.TryName(Path.Combine(root, "games", "x", "adapter")));
            Same("none without adapter.json", null, Program.TryName(Path.Combine(root, "games")));
        }
    }
}
