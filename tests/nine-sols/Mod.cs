// Stand-ins for the types of the Archipelago Randomizer for Nine Sols that its adapter uses, with
// the mod's own names and signatures (checked against the newest version by the build; see
// `describe nine-sols ArchipelagoRandomizer.ConnectionAndPopups`). Their bodies record what the
// adapter did.
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Kastrel.Connect.Tests;

namespace ArchipelagoRandomizer
{
    public class ConnectionAndPopups
    {
        public enum ConnectionPopup
        {
            None,
            InputConnectionInfo,
            ChangeConnectionInfo,
            Connecting,
            ConnectionError,
            RoomIdMismatchWarning
        }

        public static ConnectionPopup currentPopup;
        public static string InputPopup_Server;
        public static string InputPopup_Slot;
        public static string InputPopup_Password;

        /// <summary>A new save was picked: the mod opens its window and waits for the connect button.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Task<APRandomizerSaveData> GetConnectionInfoFromUser(APRandomizerSaveData apSaveData)
        {
            World.Log("GetConnectionInfoFromUser");
            currentPopup = ConnectionPopup.InputConnectionInfo;
            return new TaskCompletionSource<APRandomizerSaveData>().Task;
        }

        /// <summary>A save that exists was picked: the mod connects with what the save holds.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Task ResumePreviousConnection(APRandomizerSaveData apSaveData)
        {
            var d = apSaveData.apConnectionData;
            World.Log("ResumePreviousConnection", d?.hostname, d?.port, d?.slotName, d?.password, d?.roomId);
            return Task.CompletedTask;
        }

        public static void ConnectButtonClicked()
        {
            World.Use("ConnectionAndPopups.ConnectButtonClicked");
            World.Log("ConnectButtonClicked", InputPopup_Server, InputPopup_Slot, InputPopup_Password);
            currentPopup = ConnectionPopup.None;
        }
    }

    public class APRandomizerSaveData
    {
        public APConnectionData apConnectionData = new APConnectionData();
    }

    public class APConnectionData
    {
        public string hostname = "";
        public int port;
        public string slotName = "";
        public string password = "";
        public string roomId;
    }
}
