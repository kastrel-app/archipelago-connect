// The Unity base types of the mods' injected classes. In the game they come from the interop
// assemblies BepInEx generates per game on its first start, so the build has nothing to compare
// them with: [FromGame]. They live here, in the tests' own DLL, and not in an assembly named like
// Unity's: BepInEx.Unity.IL2CPP refers to UnityEngine.CoreModule itself and would then load these.
using System;
using Kastrel.Connect.Tests;

namespace UnityEngine
{
    /// <summary>
    /// Every class a mod injects into IL2CPP (ClassInjector) has a constructor taking the native
    /// object's pointer, which it hands on to its base. Nothing here runs Unity.
    /// </summary>
    [FromGame]
    public class Object
    {
        public Object(IntPtr pointer)
        {
        }
    }

    [FromGame]
    public class Component : Object
    {
        public Component(IntPtr pointer) : base(pointer)
        {
        }
    }

    [FromGame]
    public class Behaviour : Component
    {
        public Behaviour(IntPtr pointer) : base(pointer)
        {
        }
    }

    [FromGame]
    public class MonoBehaviour : Behaviour
    {
        public MonoBehaviour(IntPtr pointer) : base(pointer)
        {
        }
    }
}
