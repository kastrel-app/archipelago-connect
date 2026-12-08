// What the adapters and the mods' stand-ins use of MelonLoader, with its own names and signatures.
// Only the bodies are the tests' own: nothing here needs MelonLoader's native side. MelonRun
// (tests/MelonHarness.cs) does what MelonLoader does with a melon.
using System;
using System.Collections.Generic;

namespace MelonLoader
{
    public abstract class MelonBase
    {
        /// <summary>Set by MelonLoader before the first callback (MelonRun does it here).</summary>
        public MelonLogger.Instance LoggerInstance { get; internal set; }

        /// <summary>Set by MelonLoader before the first callback, with the id "assembly:melon name".</summary>
        public HarmonyLib.Harmony HarmonyInstance { get; internal set; }

        public abstract string MelonTypeName { get; }

        /// <summary>While MelonLoader registers the melon, before any melon's OnInitializeMelon.</summary>
        public virtual void OnEarlyInitializeMelon() { }

        /// <summary>When the game starts, in load order.</summary>
        public virtual void OnInitializeMelon() { }

        /// <summary>After Unity's first Start.</summary>
        public virtual void OnLateInitializeMelon() { }

        /// <summary>Every frame, from Unity's Update on the main thread.</summary>
        public virtual void OnUpdate() { }
    }

    public abstract class MelonTypeBase<T> : MelonBase where T : MelonTypeBase<T>
    {
        public sealed override string MelonTypeName { get { return "Mod"; } }
    }

    public abstract class MelonMod : MelonTypeBase<MelonMod>
    {
        public virtual void OnSceneWasLoaded(int buildIndex, string sceneName) { }

        public virtual void OnSceneWasInitialized(int buildIndex, string sceneName) { }
    }

    public class MelonLogger
    {
        /// <summary>A melon's log. Here it keeps what was written, as "Msg: text", "Warning: text", "Error: text".</summary>
        public class Instance
        {
            internal readonly List<string> Lines = new List<string>();

            public Instance(string name)
            {
            }

            public void Msg(string txt)
            {
                Lines.Add("Msg: " + txt);
            }

            public void Warning(string txt)
            {
                Lines.Add("Warning: " + txt);
            }

            public void Error(string txt)
            {
                Lines.Add("Error: " + txt);
            }
        }
    }

    [AttributeUsage(AttributeTargets.Assembly)]
    public class MelonInfoAttribute : Attribute
    {
        public MelonInfoAttribute(Type type, string name, string version, string author, string downloadLink = null)
        {
            SystemType = type;
            Name = name;
            Version = version;
            Author = author;
        }

        public Type SystemType { get; internal set; }
        public string Name { get; internal set; }
        public string Version { get; internal set; }
        public string Author { get; internal set; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public class MelonGameAttribute : Attribute
    {
        public MelonGameAttribute(string developer = null, string name = null)
        {
            Developer = developer;
            Name = name;
        }

        public string Developer { get; internal set; }
        public string Name { get; internal set; }
    }

    [AttributeUsage(AttributeTargets.Assembly)]
    public class MelonAdditionalDependenciesAttribute : Attribute
    {
        public MelonAdditionalDependenciesAttribute(params string[] assemblyNames)
        {
            AssemblyNames = assemblyNames;
        }

        public string[] AssemblyNames { get; internal set; }
    }

    /// <summary>Without it MelonLoader runs Harmony's PatchAll over the melon's assembly.</summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public class HarmonyDontPatchAllAttribute : Attribute
    {
        public HarmonyDontPatchAllAttribute()
        {
        }
    }

    /// <summary>A category of MelonPreferences. MelonLoader makes these (MelonPreferences.CreateCategory).</summary>
    public class MelonPreferences_Category
    {
        internal MelonPreferences_Category()
        {
        }
    }

    public abstract class MelonPreferences_Entry
    {
        internal MelonPreferences_Entry()
        {
        }
    }

    /// <summary>A setting. The real one also tells listeners when Value changes; the stand-ins of the mods have none listening.</summary>
    public class MelonPreferences_Entry<T> : MelonPreferences_Entry
    {
        internal MelonPreferences_Entry()
        {
        }

        public T Value { get; set; }
    }
}
