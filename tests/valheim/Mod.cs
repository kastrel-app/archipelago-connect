// Stand-ins for the types of the Valheim Archipelago Randomizer that its adapter uses, with the
// mod's own names and signatures (checked against the newest version by the build; see
// `describe valheim ArchipelagoUI`). The mod has no namespace, so neither has this. Its body
// records what the adapter did. The fields are private like the mod's and only set by reflection.
#pragma warning disable CS0649, CS0169
using System.Runtime.CompilerServices;
using Kastrel.Connect.Tests;

/// <summary>The mod's IMGUI window in the main menu, with its fields and its connect button's calls.</summary>
public class ArchipelagoUI : UnityEngine.MonoBehaviour
{
    private bool _randomized;
    private string _host;
    private string _slot;
    private string _password;
    private int _port;
    private string _status;
    private bool _connecting;
    private bool _inMainMenu;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Update()
    {
        World.Use("ArchipelagoUI.Update");
    }

    private void SaveInputs()
    {
        World.Use("ArchipelagoUI.SaveInputs");
        World.Log("SaveInputs", _randomized, _host, _port, _slot, _password);
    }

    private void StartConnect()
    {
        World.Use("ArchipelagoUI.StartConnect");
        World.Log("StartConnect", _host, _port, _slot, _password);
    }
}
