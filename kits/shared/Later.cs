// Waiting without Unity, for the kits of loaders other than BepInEx 5. Compiled into every adapter
// of those kits. Builds from .NET 3.5 on.
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Kastrel.Connect.Kit
{
    /// <summary>
    /// Runs an action after a delay once a condition holds. It has no clock or frame of its own:
    /// the adapter calls <see cref="Tick"/> from something that runs every frame on the game's main
    /// thread (the loader's update callback, or a method of the mod), and everything happens there.
    /// </summary>
    internal sealed class Later
    {
        /// <summary>Seconds since some start. The tests put their own clock here.</summary>
        internal static Func<double> Now = Clock;
        static readonly Stopwatch watch = Stopwatch.StartNew();

        static double Clock()
        {
            return watch.Elapsed.TotalSeconds;
        }

        sealed class Job
        {
            public double Next, Until;
            public Func<bool> Ready;
            public Action Action;
            public string Last;
        }

        readonly Action<string> warn, error;
        readonly List<Job> jobs = new List<Job>();

        /// <param name="warn">The loader's log for warnings.</param>
        /// <param name="error">The loader's log for errors.</param>
        public Later(Action<string> warn, Action<string> error)
        {
            this.warn = warn;
            this.error = error;
        }

        /// <summary>
        /// After <paramref name="delay"/> seconds, waits up to <paramref name="timeout"/> seconds for
        /// <paramref name="ready"/> (asked four times a second), then runs <paramref name="action"/> once.
        /// </summary>
        public void Run(double delay, double timeout, Func<bool> ready, Action action)
        {
            var start = Now() + (delay > 0 ? delay : 0);
            jobs.Add(new Job { Next = start, Until = start + timeout, Ready = ready, Action = action });
        }

        /// <summary>Call every frame. Never throws: what fails is logged.</summary>
        public void Tick()
        {
            if (jobs.Count == 0) return;
            var now = Now();
            foreach (var job in jobs.ToArray())
            {
                if (now < job.Next) continue;
                bool ok;
                try { ok = job.Ready(); }
                catch (Exception e) { ok = false; job.Last = Ref.Describe(e); }
                if (!ok)
                {
                    if (now > job.Until)
                    {
                        jobs.Remove(job);
                        warn("Gave up waiting for the game" + (job.Last == null ? "" : " (" + job.Last + ")") + ". Connect in the game as usual.");
                    }
                    else job.Next = now + 0.25;
                    continue;
                }
                jobs.Remove(job);
                try { job.Action(); }
                catch (Exception e) { error("Could not connect: " + Ref.Describe(e) + ". Connect in the game as usual."); }
            }
        }
    }
}
