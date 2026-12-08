// Stand-ins more than one game needs. All tests are one program, so a type can only be written
// once: what two mods share (Unity's UI, the Archipelago client library) is here and not in
// tests/<community>/Mod.cs.
using Kastrel.Connect.Tests;

namespace UnityEngine.EventSystems
{
    /// <summary>Unity's UI (UnityEngine.UI.dll), which is not part of the stand-in Unity.</summary>
    [FromGame]
    public abstract class UIBehaviour : MonoBehaviour
    {
    }
}

namespace UnityEngine.UI
{
    [FromGame]
    public class Selectable : EventSystems.UIBehaviour
    {
    }

    /// <summary>Unity's text field. Like the real one it cuts what is set at its character limit.</summary>
    [FromGame]
    public class InputField : Selectable
    {
        protected string m_Text = "";

        public int characterLimit { get; set; }

        public string text
        {
            get { return m_Text; }
            set { m_Text = characterLimit > 0 && value != null && value.Length > characterLimit ? value.Substring(0, characterLimit) : value; }
        }
    }
}

// The Archipelago client library, which most mods bring along in their package. The build checks
// these against every mod that has them, like the mod's own types.
namespace Archipelago.MultiClient.Net
{
    /// <summary>The library's session. Adapters only ask whether there is one and whether its socket is open.</summary>
    public class ArchipelagoSession
    {
        public Helpers.IArchipelagoSocketHelper Socket { get; private set; }
    }
}

namespace Archipelago.MultiClient.Net.Helpers
{
    public interface IArchipelagoSocketHelper
    {
        bool Connected { get; }
    }
}
