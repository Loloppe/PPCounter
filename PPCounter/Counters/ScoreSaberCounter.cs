using CountersPlus.Custom;
using CountersPlus.Utils;
using HMUI;
using PPCounter.Calculators;
using PPCounter.Data;
using PPCounter.Settings;
using PPCounter.Utilities;
using System.Globalization;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using Zenject;
using static PPCounter.Utilities.Structs;

namespace PPCounter.Counters
{
    internal class ScoreSaberCounter : IPPCounter
    {
        [Inject] private SSData ssData;
        [Inject] private ScoreSaberCalculator ssUtils;

        private SongID _songID;
        // Only used for realms other than the main one, which uses the cached data instead
        private ScoreSaberRealmCalculator _realmCalculator;

        private ImageView _image;
        private TMP_Text _text;

        public Task InitData(SongID songID, GameplayModifiersModelSO gameplayModifiersModelSO, GameplayModifiers gameplayModifiers, Leaderboards leaderboards)
        {
            _songID = songID;
            if (_realmCalculator != null)
            {
                _realmCalculator.SetModifiers(gameplayModifiers);
            }
            else
            {
                ssUtils.SetCurve(leaderboards.ScoreSaber, songID, gameplayModifiersModelSO, gameplayModifiers);
            }
            return Task.CompletedTask;
        }

        public void InitCounter(CanvasUtility canvasUtility, CustomConfigModel settings, int counterIndex)
        {
            float iconOffset = 0;

            if (PluginSettings.Instance.showIcons)
            {
                _image = CounterUtils.CreateIcon(canvasUtility, settings, GetIcon(), counterIndex);
                iconOffset = CounterUtils.ICON_OFFSET;
            }

            _text = canvasUtility.CreateTextFromSettings(settings, CounterUtils.GetTextOffset(counterIndex));
            _text.fontSize = 3;
        }

        public void UpdateCounter(float acc, bool failed = false)
        {
            var pp = _realmCalculator != null ? _realmCalculator.CalculatePP(acc, failed) : ssUtils.CalculatePP(_songID, acc, failed);

            var ppString = pp.ToString($"F{PluginSettings.Instance.decimalPrecision}", CultureInfo.InvariantCulture);
            _text.text = $"{ppString}pp";
        }

        public Sprite GetIcon()
        {
            return PPCounter._scoreSaberIcon;
        }

        public async Task<bool> IsActive(SongID songID)
        {
            int realm = PluginSettings.Instance.scoreSaberRealm;
            if (realm == (int) ScoreSaberRealms.Main)
            {
                _realmCalculator = null;
                return ssData.IsRanked(songID);
            }

            _realmCalculator = new ScoreSaberRealmCalculator(realm);
            return await _realmCalculator.GetData(songID) == ScoreSaberRealmCalculator.Status.Ranked;
        }
    }
}
