// Kastrel Archipelago Connect, protocol 1.
// https://github.com/kastrel-app/archipelago-connect
//
// Copy this file into your mod. It has no dependencies and builds from C# 7.3 and .NET 3.5 on.
//
//     KastrelConnection c;
//     if (KastrelConnect.TryGet(out c) && c.IsReachable(500))
//         Connect(c.Host, c.Port, c.Slot, c.Password);   // otherwise show your usual connect dialog
//
// MIT License
//
// Copyright (c) 2026 Kastrel contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy of this software
// and associated documentation files (the "Software"), to deal in the Software without
// restriction, including without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
// Software is furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all copies or
// substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
// BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
// DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace Kastrel.Connect
{
    /// <summary>Where the game should connect, as Kastrel set it for this start.</summary>
    internal sealed class KastrelConnection
    {
        /// <summary>Protocol version of the file.</summary>
        public int Protocol;
        /// <summary>Address to connect to. Usually Kastrel's proxy on this computer.</summary>
        public string Host = "";
        public int Port;
        /// <summary>The player's slot name. The proxy logs in with the right one in any case.</summary>
        public string Slot = "";
        /// <summary>Almost always empty: the proxy adds the real password itself.</summary>
        public string Password = "";
        /// <summary>The Archipelago game name, e.g. "Lethal Company".</summary>
        public string Game = "";
        /// <summary>"host" or "join".</summary>
        public string Role = "";
        /// <summary>
        /// Where the multiworld itself is, if Kastrel said so (empty otherwise). For handing the
        /// connection on to players who do not use Kastrel; never connect to it yourself.
        /// </summary>
        public string ServerHost = "";
        public int ServerPort;
        /// <summary>The file this was read from.</summary>
        public string File = "";

        public bool IsHost { get { return Role != "join"; } }

        /// <summary>The address as a WebSocket URI, e.g. "ws://127.0.0.1:38281".</summary>
        public string Uri { get { return "ws://" + Host + ":" + Port.ToString(CultureInfo.InvariantCulture); } }

        /// <summary>True when something listens at Host:Port, i.e. Kastrel and its proxy are running.</summary>
        public bool IsReachable(int timeoutMs)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var wait = client.BeginConnect(Host, Port, null, null);
                    if (!wait.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                    client.EndConnect(wait);
                    return client.Connected;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    internal static class KastrelConnect
    {
        public const int Protocol = 1;
        /// <summary>Path of the file below the profile folder.</summary>
        public static readonly string RelativePath = Path.Combine(Path.Combine("_state", "kastrel-local"), "archipelago-connect.json");

        /// <summary>
        /// Finds the connection Kastrel set for this start, searching upwards from the folder of this
        /// assembly (the mod sits inside the profile). False when the game was not started by
        /// Kastrel with Archipelago on, or the file is unreadable or of a newer protocol.
        /// </summary>
        public static bool TryGet(out KastrelConnection connection)
        {
            string start = null;
            try { start = Path.GetDirectoryName(typeof(KastrelConnect).Assembly.Location); }
            catch (Exception) { }
            return TryGet(start, out connection);
        }

        /// <summary>Like <see cref="TryGet(out KastrelConnection)"/>, searching upwards from <paramref name="startDirectory"/>.</summary>
        public static bool TryGet(string startDirectory, out KastrelConnection connection)
        {
            connection = null;
            try
            {
                var dir = string.IsNullOrEmpty(startDirectory) ? null : new DirectoryInfo(startDirectory);
                for (; dir != null; dir = dir.Parent)
                {
                    var file = Path.Combine(dir.FullName, RelativePath);
                    if (!System.IO.File.Exists(file)) continue;
                    connection = Parse(System.IO.File.ReadAllText(file, Encoding.UTF8));
                    if (connection != null) connection.File = file;
                    return connection != null;
                }
            }
            catch (Exception)
            {
                connection = null;
            }
            return false;
        }

        /// <summary>Reads the file's text. Null when it is not a usable protocol 1 file.</summary>
        public static KastrelConnection Parse(string json)
        {
            var values = MiniJson.ReadObject(json);
            if (values == null) return null;
            var c = new KastrelConnection();
            c.Protocol = Int(values, "protocol");
            c.Host = Str(values, "host");
            c.Port = Int(values, "port");
            c.Slot = Str(values, "slot");
            c.Password = Str(values, "password");
            c.Game = Str(values, "game");
            c.Role = Str(values, "role");
            c.ServerHost = Str(values, "serverHost");
            c.ServerPort = Int(values, "serverPort");
            if (c.ServerPort <= 0 || c.ServerPort > 65535) { c.ServerHost = ""; c.ServerPort = 0; }
            if (c.Protocol != Protocol || c.Host.Length == 0 || c.Port <= 0 || c.Port > 65535) return null;
            return c;
        }

        static string Str(Dictionary<string, object> v, string key)
        {
            object o;
            return v.TryGetValue(key, out o) && o is string ? (string)o : "";
        }

        static int Int(Dictionary<string, object> v, string key)
        {
            object o;
            if (!v.TryGetValue(key, out o) || !(o is double)) return 0;
            var d = (double)o;
            return d >= int.MinValue && d <= int.MaxValue && Math.Floor(d) == d ? (int)d : 0;
        }

        /// <summary>Just enough JSON for one flat object; nested values are skipped.</summary>
        static class MiniJson
        {
            public static Dictionary<string, object> ReadObject(string s)
            {
                if (s == null) return null;
                int i = 0;
                try
                {
                    Space(s, ref i);
                    var o = Value(s, ref i) as Dictionary<string, object>;
                    Space(s, ref i);
                    return i == s.Length ? o : null;
                }
                catch (FormatException)
                {
                    return null;
                }
            }

            static void Space(string s, ref int i)
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n' || s[i] == '﻿')) i++;
            }

            static char Peek(string s, int i)
            {
                if (i >= s.Length) throw new FormatException();
                return s[i];
            }

            static object Value(string s, ref int i)
            {
                Space(s, ref i);
                var ch = Peek(s, i);
                if (ch == '{')
                {
                    var o = new Dictionary<string, object>();
                    i++;
                    Space(s, ref i);
                    if (Peek(s, i) == '}') { i++; return o; }
                    while (true)
                    {
                        Space(s, ref i);
                        var key = Text(s, ref i);
                        Space(s, ref i);
                        if (Peek(s, i) != ':') throw new FormatException();
                        i++;
                        o[key] = Value(s, ref i);
                        Space(s, ref i);
                        ch = Peek(s, i++);
                        if (ch == '}') return o;
                        if (ch != ',') throw new FormatException();
                    }
                }
                if (ch == '[')
                {
                    i++;
                    Space(s, ref i);
                    if (Peek(s, i) == ']') { i++; return null; }
                    while (true)
                    {
                        Value(s, ref i);
                        Space(s, ref i);
                        ch = Peek(s, i++);
                        if (ch == ']') return null;
                        if (ch != ',') throw new FormatException();
                    }
                }
                if (ch == '"') return Text(s, ref i);
                if (Word(s, ref i, "true")) return true;
                if (Word(s, ref i, "false")) return false;
                if (Word(s, ref i, "null")) return null;
                int start = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                double d;
                if (i == start || !double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    throw new FormatException();
                return d;
            }

            static bool Word(string s, ref int i, string w)
            {
                if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
                i += w.Length;
                return true;
            }

            static string Text(string s, ref int i)
            {
                if (Peek(s, i) != '"') throw new FormatException();
                i++;
                var b = new StringBuilder();
                while (true)
                {
                    var ch = Peek(s, i++);
                    if (ch == '"') return b.ToString();
                    if (ch != '\\') { b.Append(ch); continue; }
                    ch = Peek(s, i++);
                    switch (ch)
                    {
                        case '"': case '\\': case '/': b.Append(ch); break;
                        case 'b': b.Append('\b'); break;
                        case 'f': b.Append('\f'); break;
                        case 'n': b.Append('\n'); break;
                        case 'r': b.Append('\r'); break;
                        case 't': b.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw new FormatException();
                            b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw new FormatException();
                    }
                }
            }
        }
    }
}
