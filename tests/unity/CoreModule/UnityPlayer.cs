using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kastrel.Connect.Tests
{
    /// <summary>Plays the part of the game's main loop: a clock the tests move, and the frames that run coroutines.</summary>
    public static class UnityPlayer
    {
        /// <summary>Seconds since the start, as Time.realtimeSinceStartup gives them.</summary>
        public static float Clock;

        /// <summary>A frame is 1/20 s here: fine enough for every wait the adapters use.</summary>
        public const float Frame = 0.05f;

        internal static readonly List<Coroutine> Running = new List<Coroutine>();
        internal static readonly List<GameObject> Created = new List<GameObject>();
        internal static readonly List<Object> Kept = new List<Object>();

        /// <summary>Lets <paramref name="seconds"/> pass, frame by frame.</summary>
        public static void Play(float seconds)
        {
            var end = Clock + seconds;
            while (Clock < end)
            {
                Clock += Frame;
                foreach (var c in Running.ToList()) c.Step();
                Running.RemoveAll(c => c.done);
            }
        }

        /// <summary>Coroutines still running.</summary>
        public static int Coroutines { get { return Running.Count(c => !c.done); } }

        /// <summary>Game objects made so far that are kept across scenes, by name.</summary>
        public static IEnumerable<string> KeptObjects { get { return Kept.Where(o => o).Select(o => o.name + " (" + o.hideFlags + ")"); } }

        /// <summary>A new game: no objects, no coroutines, the clock at 0.</summary>
        public static void Reset()
        {
            foreach (var o in Created) Object.Destroy(o);
            Running.Clear();
            Created.Clear();
            Kept.Clear();
            Clock = 0;
        }
    }
}
