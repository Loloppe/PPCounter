using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components.Settings;
using BeatSaberMarkupLanguage.GameplaySetup;
using IPA.Config.Stores;
using PPCounter.Calculators;
using PPCounter.Data;
using PPCounter.Settings;
using PPCounter.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Zenject;
using static PPCounter.Utilities.Structs;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]
namespace PPCounter.UI
{
    internal class PPView : IInitializable, IDisposable, INotifyPropertyChanged
    {
        private const string ACCSABER = "AccSaber";
        private const string BEATLEADER = "BeatLeader";
        private const string SCORESABER = "ScoreSaber";
        private const string NO_RESULT = "-";

        public event PropertyChangedEventHandler PropertyChanged;
        public static string hash = null;
        public static BeatmapDifficulty difficulty;

        [Inject] private readonly PPData _ppData = null;
        [Inject] private readonly SSData _ssData = null;
        [Inject] private readonly AccSaberData _accSaberData = null;
        [Inject] private readonly ScoreSaberCalculator _scoreSaberCalculator = null;
        [Inject] private readonly AccSaberCalculator _accSaberCalculator = null;

        private int _requestId = 0;

        private string _leaderboard = BEATLEADER;
        private string _speedModifier = "Normal";
        private float _accuracy = 96f;
        private string _result = NO_RESULT;

        public void Initialize()
        {
            GameplaySetup.Instance.AddTab("PPCounter", "PPCounter.UI.ppview.bsml", this, MenuType.Solo);
            PluginSettings.OnScoreSaberRealmChanged += OnRealmChanged;
        }

        public void Dispose()
        {
            PluginSettings.OnScoreSaberRealmChanged -= OnRealmChanged;
            if (GameplaySetup.Instance != null)
            {
                GameplaySetup.Instance.RemoveTab("PPCounter");
            }
        }

        [UIValue("leaderboards")]
        public List<object> Leaderboards { get; } = new List<object> { ACCSABER, BEATLEADER, SCORESABER };

        // These names are the ones BeatLeaderCalculator.SetCurve expects
        [UIValue("speed-modifiers")]
        public List<object> SpeedModifiers { get; } = new List<object> { "Slower", "Normal", "Fast", "Better Fast (BFS)", "Super Fast", "Better Super Fast (BSF)" };

        [UIValue("leaderboard")]
        public string Leaderboard
        {
            get => _leaderboard;
            set
            {
                _leaderboard = value;
                NotifyPropertyChanged(nameof(HasSpeedModifiers));
                NotifyPropertyChanged(nameof(HasRealms));
                ClearResult();

                if (value == ACCSABER)
                {
                    // Not downloaded on startup when the AccSaber counter is disabled
                    _accSaberData.GetData();
                }
            }
        }

        [UIValue("has-speed-modifiers")]
        public bool HasSpeedModifiers => _leaderboard == BEATLEADER;

        [UIValue("has-realms")]
        public bool HasRealms => _leaderboard == SCORESABER;

        [UIValue("realms")]
        public List<object> Realms => SettingsUtils.ScoreSaberRealmNames;

        [UIComponent("realm-setting")]
        private readonly DropDownListSetting _realmSetting = null;

        // Shared with the mod settings, so it also changes which realm the in-game counter uses
        [UIValue("realm")]
        public string Realm
        {
            get => SettingsUtils.GetScoreSaberRealmName(PluginSettings.Instance.scoreSaberRealm);
            set => PluginSettings.Instance.scoreSaberRealm = SettingsUtils.GetScoreSaberRealmId(value);
        }

        private void OnRealmChanged()
        {
            // The tab is only parsed once it's opened
            if (_realmSetting != null)
            {
                _realmSetting.ReceiveValue();
            }
            ClearResult();
        }

        [UIValue("speed-modifier")]
        public string SpeedModifier
        {
            get => _speedModifier;
            set
            {
                _speedModifier = value;
                ClearResult();
            }
        }

        [UIValue("accuracy")]
        public float Accuracy
        {
            get => _accuracy;
            set
            {
                _accuracy = value;
                ClearResult();
            }
        }

        [UIValue("result")]
        public string Result
        {
            get => _result;
            private set
            {
                if (_result != value)
                {
                    _result = value;
                    NotifyPropertyChanged(nameof(Result));
                }
            }
        }

        [UIAction("calculate")]
        public async void Calculate()
        {
            int requestId = ++_requestId;

            if (hash == null)
            {
                Result = "No custom map selected";
                return;
            }

            SongID songID = new SongID(hash.ToUpper(), difficulty);
            string result;

            try
            {
                switch (_leaderboard)
                {
                    case ACCSABER:
                        result = CalculateAccSaber(songID, _accuracy / 100);
                        break;
                    case SCORESABER:
                        int realm = PluginSettings.Instance.scoreSaberRealm;
                        if (realm == (int) ScoreSaberRealms.Main)
                        {
                            result = CalculateScoreSaber(songID, _accuracy / 100);
                        }
                        else
                        {
                            Result = "Loading...";
                            result = await CalculateScoreSaberRealm(songID, _accuracy / 100, realm);
                        }
                        break;
                    default:
                        Result = "Loading...";
                        result = await CalculateBeatLeader(songID, _accuracy / 100, _speedModifier);
                        break;
                }
            }
            catch (Exception e)
            {
                Plugin.log.Error(e);
                result = "Something went wrong, see the log";
            }

            // Ignore the answer if an option was changed or a new request was made in the meantime
            if (requestId == _requestId)
            {
                Result = result;
            }
        }

        private string CalculateAccSaber(SongID songID, float accuracy)
        {
            var curve = _ppData.Curves?.AccSaber;
            if (!_accSaberData.DataInit || curve == null)
            {
                return "AccSaber data isn't loaded yet";
            }

            if (!_accSaberCalculator.IsRanked(songID))
            {
                return "Not ranked on AccSaber";
            }

            _accSaberCalculator.SetCurve(curve);
            return $"{Format(_accSaberCalculator.CalculateAP(songID, accuracy))}ap";
        }

        private string CalculateScoreSaber(SongID songID, float accuracy)
        {
            var curves = _ppData.Curves?.ScoreSaber;
            if (!_ssData.DataInit || curves == null)
            {
                return "ScoreSaber data isn't loaded yet";
            }

            if (!_scoreSaberCalculator.IsRanked(songID))
            {
                return "Not ranked on ScoreSaber";
            }

            _scoreSaberCalculator.SetCurveWithoutModifiers(curves, songID);
            return $"{Format(_scoreSaberCalculator.CalculatePP(songID, accuracy))}pp";
        }

        private async Task<string> CalculateScoreSaberRealm(SongID songID, float accuracy, int realm)
        {
            // Own instance, so overlapping requests and the in-game counter don't share state
            var calculator = new ScoreSaberRealmCalculator(realm);
            var realmName = SettingsUtils.GetScoreSaberRealmName(realm);
            switch (await calculator.GetData(songID))
            {
                case ScoreSaberRealmCalculator.Status.NotRanked:
                    return $"Not ranked on ScoreSaber {realmName}";
                case ScoreSaberRealmCalculator.Status.Unavailable:
                    return $"ScoreSaber {realmName} is unavailable";
            }

            var stars = calculator.Stars.ToString("F2", CultureInfo.InvariantCulture);
            return $"{Format(calculator.CalculatePP(accuracy))}pp ({stars}⭐)";
        }

        private async Task<string> CalculateBeatLeader(SongID songID, float accuracy, string speedModifier)
        {
            // Own instance, so overlapping requests and the in-game counter don't share state
            var calculator = new BeatLeaderCalculator();
            if (!await calculator.GetData(songID))
            {
                return "No ranked BeatLeader data found";
            }

            await calculator.SetCurve(new List<string> { speedModifier });
            if (!calculator.HasCurve)
            {
                return "Couldn't load the BeatLeader curve";
            }

            var stars = calculator.GetStars().ToString("F2", CultureInfo.InvariantCulture);
            return $"{Format(calculator.CalculatePP(accuracy))}pp ({stars}⭐)";
        }

        private static string Format(float value)
        {
            return value.ToString($"F{PluginSettings.Instance.decimalPrecision}", CultureInfo.InvariantCulture);
        }

        private void ClearResult()
        {
            _requestId++;
            Result = NO_RESULT;
        }

        private void NotifyPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
