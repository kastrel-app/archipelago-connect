// Stand-ins for the types of ArchipelagoCore, the code of the Archipelago mod for GTFO, that its
// adapter uses, with the mod's own names and signatures (checked against the newest version by the
// build; see `describe gtfo ReTFO.ArchipelagoCore.Features.StateTracker`). Their bodies do what the
// mod does with the parts the adapter touches and record it. The mod builds on TheArchive's Feature
// and on Il2CppSystem.Object, the game's here.
using System;
using Kastrel.Connect.Tests;

namespace TheArchive.Core.FeaturesAPI
{
    /// <summary>TheArchive's feature: it calls Update once a frame while the feature is enabled.</summary>
    [FromGame]
    public abstract class Feature
    {
        public virtual void Update()
        {
        }
    }
}

namespace Il2CppSystem
{
    /// <summary>The base of the mod's classes injected into IL2CPP, made with the native object's pointer.</summary>
    [FromGame]
    public class Object
    {
        public Object(IntPtr pointer)
        {
        }
    }
}

namespace ReTFO.ArchipelagoCore.FeaturesAPI
{
    public class ArchipelagoFeature : TheArchive.Core.FeaturesAPI.Feature
    {
    }
}

namespace ReTFO.ArchipelagoCore.Features
{
    /// <summary>
    /// The mod's connection, a TheArchive feature. Get gives the enabled one, which is in World.Static
    /// (null until TheArchive enabled it).
    /// </summary>
    public class StateTracker : ReTFO.ArchipelagoCore.FeaturesAPI.ArchipelagoFeature
    {
        public struct eState
        {
            private uint m_value;

            private uint HAS_AUTHORITY;

            private uint IS_CONNECTING_TO_AP;

            private uint HAS_AP_SESSION;

            public bool IsCleanState => m_value == 0;

            public bool HasAPAuthority
            {
                get
                {
                    return (m_value & HAS_AUTHORITY) == HAS_AUTHORITY;
                }
                set
                {
                    m_value = (value ? (m_value | HAS_AUTHORITY) : (m_value & ~HAS_AUTHORITY));
                }
            }

            public bool IsConnectingToAP
            {
                get
                {
                    return (m_value & IS_CONNECTING_TO_AP) == IS_CONNECTING_TO_AP;
                }
                set
                {
                    m_value = (value ? (m_value | IS_CONNECTING_TO_AP) : (m_value & ~IS_CONNECTING_TO_AP));
                }
            }

            public bool HasAPSession
            {
                get
                {
                    return (m_value & HAS_AP_SESSION) == HAS_AP_SESSION;
                }
                set
                {
                    m_value = (value ? (m_value | HAS_AP_SESSION) : (m_value & ~HAS_AP_SESSION));
                }
            }

            public eState()
            {
                HAS_AUTHORITY = 2u;
                IS_CONNECTING_TO_AP = 4u;
                HAS_AP_SESSION = 8u;
                m_value = 0u;
            }

            public eState(eState source)
            {
                HAS_AUTHORITY = 2u;
                IS_CONNECTING_TO_AP = 4u;
                HAS_AP_SESSION = 8u;
                m_value = source.m_value;
            }
        }

        /// <summary>The feature's settings, as TheArchive's settings page shows them, with the mod's defaults.</summary>
        public class Settings
        {
            public bool UseDebugMode { get; set; }

            public string ServerAddress { get; set; } = "localhost";

            public ushort Port { get; set; } = 38281;

            public string Username { get; set; } = "admin";

            public bool HasPassword { get; set; }

            public string Password { get; set; } = "Password";
        }

        /// <summary>Made when the rundown menu is set up (SetupReplication).</summary>
        private class ArchipelagoStateReplicator : Il2CppSystem.Object
        {
            public ArchipelagoStateReplicator(StateTracker owner)
                : base(IntPtr.Zero)
            {
            }
        }

        private eState m_currentState = new eState();

        private ArchipelagoStateReplicator m_stateReplicator;

        public eState CurrentState
        {
            get
            {
                return m_currentState;
            }
            set
            {
                m_currentState = value;
            }
        }

        public static Settings Config { get; set; } = null;

        public static StateTracker Get()
        {
            return World.Static<StateTracker>.Value;
        }

        /// <summary>
        /// The connect button: in debug mode a connection of its own, otherwise only from a clean
        /// state, to the address the client library makes of the settings (ParseUri of
        /// Archipelago.MultiClient.Net 6.7.1, which the mod bundles), logging in with the slot and,
        /// when Use Password is on, the password.
        /// </summary>
        public void Connect()
        {
            World.Use("StateTracker.Connect");
            if (Config.UseDebugMode)
            {
                World.Log("FakeConnect");
                CurrentState = new eState
                {
                    HasAPAuthority = true
                };
                return;
            }
            if (!CurrentState.IsCleanState)
            {
                World.Log("Cannot start new connection");
                return;
            }
            string text = Config.ServerAddress;
            if (!text.StartsWith("ws://") && !text.StartsWith("wss://"))
            {
                text = "unspecified://" + text;
            }
            if (!text.Substring(text.IndexOf("://", StringComparison.Ordinal) + 3).Contains(":"))
            {
                text += $":{Config.Port}";
            }
            World.Log("Connect", text, Config.Username, Config.HasPassword ? Config.Password : null);
            CurrentState = new eState(CurrentState)
            {
                IsConnectingToAP = true
            };
        }

        /// <summary>Once a frame, from TheArchive.</summary>
        public override void Update()
        {
            World.Use("StateTracker.Update");
        }

        /// <summary>The rundown menu was set up.</summary>
        public void SetupReplication()
        {
            if (m_stateReplicator == null)
            {
                m_stateReplicator = new ArchipelagoStateReplicator(this);
            }
        }
    }
}
