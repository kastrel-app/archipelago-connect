using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Kastrel.Connect.Build.Tests
{
    /// <summary>Thunderstore's package API on this computer: the newest version of each package, and its zip.</summary>
    sealed class Thunderstore : IDisposable
    {
        readonly HttpListener listener = new HttpListener();
        public readonly string Url;
        public readonly Dictionary<string, (string Version, Func<byte[]> Zip)> Packages = new Dictionary<string, (string, Func<byte[]>)>();
        public int Downloads;

        public Thunderstore()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            Url = "http://localhost:" + port + "/";
            listener.Prefixes.Add(Url);
            listener.Start();
            Task.Run(Serve);
        }

        async Task Serve()
        {
            while (listener.IsListening)
            {
                HttpListenerContext c;
                try { c = await listener.GetContextAsync(); }
                catch (Exception) { return; }
                try { Answer(c); }
                catch (Exception e) { c.Response.StatusCode = 500; Console.WriteLine("thunderstore stand-in: " + e.Message); }
                c.Response.Close();
            }
        }

        void Answer(HttpListenerContext c)
        {
            var path = c.Request.Url.AbsolutePath;
            var api = Regex.Match(path, "^/api/experimental/package/([^/]+)/([^/]+)/$");
            var versioned = Regex.Match(path, "^/api/experimental/package/([^/]+)/([^/]+)/([^/]+)/$");
            var download = Regex.Match(path, "^/download/(.+)$");
            // a version asked for by number: the stand-in has only the newest one
            if (versioned.Success && Packages.TryGetValue(versioned.Groups[1].Value + "-" + versioned.Groups[2].Value, out var p) && p.Version == versioned.Groups[3].Value)
            {
                var json = "{\"version_number\":\"" + p.Version + "\",\"download_url\":\"" + Url + "download/" + versioned.Groups[1].Value + "-" + versioned.Groups[2].Value + "\"}";
                Send(c, Encoding.UTF8.GetBytes(json));
            }
            else if (api.Success && Packages.TryGetValue(api.Groups[1].Value + "-" + api.Groups[2].Value, out p))
            {
                var json = "{\"latest\":{\"version_number\":\"" + p.Version + "\",\"download_url\":\"" + Url + "download/" + api.Groups[1].Value + "-" + api.Groups[2].Value + "\"}}";
                Send(c, Encoding.UTF8.GetBytes(json));
            }
            else if (download.Success && Packages.TryGetValue(download.Groups[1].Value, out p))
            {
                Downloads++;
                Send(c, p.Zip());
            }
            else
            {
                c.Response.StatusCode = 404;
            }
        }

        static void Send(HttpListenerContext c, byte[] body)
        {
            c.Response.ContentLength64 = body.Length;
            c.Response.OutputStream.Write(body, 0, body.Length);
        }

        /// <summary>A package zip holding these files.</summary>
        public static byte[] Zip(params string[] files)
        {
            return Zip(files.Select(f => ("plugins/" + Path.GetFileName(f), File.ReadAllBytes(f))));
        }

        /// <summary>A package zip holding these entries, by their path in it.</summary>
        public static byte[] Zip(IEnumerable<(string Name, byte[] Data)> entries)
        {
            var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                foreach (var (name, data) in entries)
                    using (var s = zip.CreateEntry(name).Open()) s.Write(data, 0, data.Length);
            return ms.ToArray();
        }

        public void Dispose()
        {
            listener.Stop();
            listener.Close();
        }
    }
}
