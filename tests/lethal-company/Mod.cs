// Stand-ins for the APLC types the Lethal Company adapter uses. Names, signatures and parameter
// names are APLC's own: the build compares them with the newest APLC (`describe lethal-company
// APLC.ChatHandler` shows the real ones). They hold only what the adapter touches; their bodies
// record what it did.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

namespace APLC
{
    public class APLCNetworking : Unity.Netcode.NetworkBehaviour
    {
        public static APLCNetworking Instance
        {
            get { World.Use("APLCNetworking.Instance"); return World.Static<APLCNetworking>.Value; }
            set { World.Static<APLCNetworking>.Value = value; }
        }

        public void SendConnection(ConnectionInfo info)
        {
            World.Log("SendConnection", info.URL, info.Port, info.Slot, info.Password);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void SendConnectionServerRpc(string url, int port, string slot, string password, string gameName)
        {
            World.Log("SendConnectionServerRpc", url, port, slot, password, gameName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void SendConnectionClientRpc(string url, int port, string slot, string password, string gameName)
        {
            World.Log("SendConnectionClientRpc", url, port, slot, password, gameName);
        }
    }

    public class ChatHandler
    {
        public static void SetConnectionInfo(string url, int port, string slot, string password)
        {
            World.Use("ChatHandler.SetConnectionInfo");
            World.Log("SetConnectionInfo", url, port, slot, password);
        }
    }

    public struct ConnectionInfo
    {
        public string URL;
        public int Port;
        public string Slot;
        public string Password;

        public ConnectionInfo(string url, int port, string slot, string password)
        {
            URL = url;
            Port = port;
            Slot = slot;
            Password = password;
        }
    }

    public class MwState
    {
        public MwState(ConnectionInfo connectionInfo)
        {
            World.Log("MwState", connectionInfo.URL, connectionInfo.Port, connectionInfo.Slot, connectionInfo.Password);
        }
    }

    public class MultiworldHandler
    {
        public static MultiworldHandler Instance;
    }
}

namespace Unity.Netcode
{
    /// <summary>Unity's networking, which APLC's and the game's objects are built on.</summary>
    [FromGame]
    public class NetworkBehaviour : UnityEngine.MonoBehaviour
    {
        public bool IsServer { get; set; }
    }
}

/// <summary>The game's own types the adapter reads (Lethal Company's Assembly-CSharp).</summary>
[FromGame]
public class Terminal : Unity.Netcode.NetworkBehaviour
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    void Start()
    {
        World.Log("Terminal.Start");
    }
}

[FromGame]
public class GameNetworkManager : UnityEngine.MonoBehaviour
{
    public static GameNetworkManager Instance;
    public string currentSaveFileName;
}

[FromGame]
public class StartOfRound : Unity.Netcode.NetworkBehaviour
{
    public static StartOfRound Instance;
}

/// <summary>Easy Save 3, the game's save files: here a dictionary per file.</summary>
[FromGame]
public static class ES3
{
    public static readonly Dictionary<string, Dictionary<string, object>> Files = new Dictionary<string, Dictionary<string, object>>();

    public static T Load<T>(string key, string filePath, T defaultValue)
    {
        Dictionary<string, object> file;
        object value;
        return Files.TryGetValue(filePath, out file) && file.TryGetValue(key, out value) ? (T)value : defaultValue;
    }

    public static void Save<T>(string key, T value, string filePath)
    {
        Dictionary<string, object> file;
        if (!Files.TryGetValue(filePath, out file)) Files[filePath] = file = new Dictionary<string, object>();
        file[key] = value;
        World.Log("ES3.Save", key, value, filePath);
    }

    public static bool FileExists(string filePath)
    {
        return Files.ContainsKey(filePath);
    }
}
