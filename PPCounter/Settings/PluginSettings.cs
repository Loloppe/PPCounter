using IPA.Config.Stores;
using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]
namespace PPCounter.Settings
{
    internal class PluginSettings
    {
        public static Action OnAccSaberEnabled;
        // Lets every menu showing the realm refresh when it's changed from another one
        public static Action OnScoreSaberRealmChanged;

        public static PluginSettings Instance { get; set; }
        public virtual bool showIcons { get; set; } = true;
        public virtual bool scoreSaberEnabled { get; set; } = true;
        // Realm id used by the ScoreSaber API, see ScoreSaberRealms
        private int _scoreSaberRealm = (int) ScoreSaberRealms.Main;
        public virtual int scoreSaberRealm
        {
            get => _scoreSaberRealm;
            set
            {
                if (_scoreSaberRealm != value)
                {
                    _scoreSaberRealm = value;
                    OnScoreSaberRealmChanged?.Invoke();
                }
            }
        }
        public virtual bool beatLeaderEnabled { get; set; } = true;
        private bool _accSaberEnabled = true;
        public virtual bool accSaberEnabled
        {
            get => _accSaberEnabled;
            set
            {
                _accSaberEnabled = value;
                if (value)
                {
                    OnAccSaberEnabled?.Invoke();
                }
            }
        }

        // Default Enum ordering
        public virtual long preferredOrder { get; set; } = 123;
        public virtual int numCounters { get; set; } = Enum.GetValues(typeof(PPCounters)).Length;

        public virtual int maxCounters { get; set; } = 5;

        public virtual int decimalPrecision { get; set; } = 2;
        public virtual bool relativeGain { get; set; } = false;
        public virtual bool relativeGainInline { get; set; } = false;
        public virtual bool relativeGainColor { get; set; } = false;
    }

    internal enum ScoreSaberRealms
    {
        Main = 1,
        PPv3 = 2
    }

    internal enum PPCounters
    {
        ScoreSaber = 1,
        BeatLeader = 2,
        AccSaber = 3
    }
}