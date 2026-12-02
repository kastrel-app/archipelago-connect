// The parts of Unity the adapters use, with Unity's own names and signatures, working outside the
// game. What Unity does natively is done here in the simplest way that behaves the same for them.
using System;
using System.Collections;
using System.Collections.Generic;
using Kastrel.Connect.Tests;

namespace UnityEngine
{
    [Flags]
    public enum HideFlags
    {
        None = 0,
        HideInHierarchy = 1,
        HideInInspector = 2,
        DontSaveInEditor = 4,
        NotEditable = 8,
        DontSaveInBuild = 16,
        DontUnloadUnusedAsset = 32,
        DontSave = 52,
        HideAndDontSave = 61,
    }

    /// <summary>A Unity object: compares equal to null once destroyed, as in the game.</summary>
    public class Object
    {
        internal bool destroyed;

        public string name { get; set; }

        public HideFlags hideFlags { get; set; }

        public static void DontDestroyOnLoad(Object target)
        {
            if (target == null) throw new NullReferenceException();
            UnityPlayer.Kept.Add(target);
        }

        /// <summary>A destroyed game object takes its components with it.</summary>
        public static void Destroy(Object obj)
        {
            if ((object)obj != null) obj.destroyed = true;
        }

        static bool Alive(Object o)
        {
            if ((object)o == null || o.destroyed) return false;
            return !(o is Component c) || (object)c.gameObject == null || !c.gameObject.destroyed;
        }

        public static implicit operator bool(Object exists)
        {
            return Alive(exists);
        }

        public static bool operator ==(Object x, Object y)
        {
            var a = Alive(x);
            var b = Alive(y);
            if (!a || !b) return a == b;
            return ReferenceEquals(x, y);
        }

        public static bool operator !=(Object x, Object y)
        {
            return !(x == y);
        }

        public override bool Equals(object other)
        {
            return other is Object o ? this == o : other == null && !Alive(this);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
    }

    public class Behaviour : Component
    {
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine)
        {
            if (routine == null) throw new NullReferenceException("routine is null");
            var c = new Coroutine(this, routine);
            UnityPlayer.Running.Add(c);
            // Unity runs a coroutine up to its first yield right away
            c.Step();
            return c;
        }
    }

    public sealed class GameObject : Object
    {
        readonly List<Component> components = new List<Component>();

        public GameObject(string name)
        {
            this.name = name;
            UnityPlayer.Created.Add(this);
        }

        public T AddComponent<T>() where T : Component
        {
            var c = (T)Activator.CreateInstance(typeof(T), true);
            c.gameObject = this;
            components.Add(c);
            return c;
        }
    }

    public class YieldInstruction
    {
    }

    public sealed class Coroutine : YieldInstruction
    {
        readonly MonoBehaviour owner;
        readonly IEnumerator routine;
        internal bool done;

        internal Coroutine(MonoBehaviour owner, IEnumerator routine)
        {
            this.owner = owner;
            this.routine = routine;
        }

        /// <summary>One frame: resumes the routine unless what it yielded still waits.</summary>
        internal void Step()
        {
            if (done) return;
            if (!owner || (owner.gameObject is GameObject go && !go)) { done = true; return; }
            if (routine.Current is CustomYieldInstruction wait && wait.keepWaiting) return;
            done = !routine.MoveNext();
        }
    }

    public abstract class CustomYieldInstruction : IEnumerator
    {
        public abstract bool keepWaiting { get; }

        public object Current { get { return null; } }

        public bool MoveNext()
        {
            return keepWaiting;
        }

        public virtual void Reset()
        {
        }
    }

    public class WaitForSecondsRealtime : CustomYieldInstruction
    {
        double until = -1;

        public float waitTime { get; set; }

        public WaitForSecondsRealtime(float time)
        {
            waitTime = time;
        }

        public override bool keepWaiting
        {
            get
            {
                if (until < 0) until = Time.realtimeSinceStartup + waitTime;
                var wait = Time.realtimeSinceStartup < until;
                if (!wait) Reset();
                return wait;
            }
        }

        public override void Reset()
        {
            until = -1;
        }
    }

    public sealed class Time
    {
        public static float realtimeSinceStartup { get { return UnityPlayer.Clock; } }
    }
}
