using CountersPlus.Counters.Custom;
using IPA.Utilities;
using PPCounter.Counters;
using PPCounter.Data;
using PPCounter.Settings;
using PPCounter.Utilities;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Zenject;
using static PPCounter.Utilities.Structs;

namespace PPCounter
{
    public class PPCounter : BasicCustomCounter
    {
        [Inject] private RelativeScoreAndImmediateRankCounter relativeScoreAndImmediateRank;
        [Inject] private GameplayCoreSceneSetupData sceneSetupData = null;
        [Inject] private GameplayModifiers gameplayModifiers;
        [Inject] private GameEnergyCounter gameEnergyCounter;
        [Inject] private PPData ppData;

        [Inject] private List<IPPCounter> _ppCounters;
        private List<IPPCounter> _activeCounters = new List<IPPCounter>();

        private SongID songID;
        private bool init = false;
        private bool _destroyed = false;

        private bool _failed = false;

        public static Sprite _accSaberIcon;
        public static Sprite _beatLeaderIcon;
        public static Sprite _hitbloqIcon;
        public static Sprite _scoreSaberIcon;

        internal PPCounter(List<IPPCounter> ppCounters)
        {
            _ppCounters = ppCounters;
        }

        public async Task<bool> LoadSprite()
        {
            _accSaberIcon = await BeatSaberMarkupLanguage.Utilities.LoadSpriteFromAssemblyAsync("PPCounter.Images.AccSaberReloaded.png");
            _beatLeaderIcon = await BeatSaberMarkupLanguage.Utilities.LoadSpriteFromAssemblyAsync("PPCounter.Images.BeatLeader.png");
            _hitbloqIcon = await BeatSaberMarkupLanguage.Utilities.LoadSpriteFromAssemblyAsync("PPCounter.Images.Hitbloq.png");
            _scoreSaberIcon = await BeatSaberMarkupLanguage.Utilities.LoadSpriteFromAssemblyAsync("PPCounter.Images.ScoreSaber.png");

            init = true;
            return init;
        }

        public async override void CounterInit()
        {
            if (sceneSetupData == null)
                return;

            if (!init)
            {
                await LoadSprite();
            }

            gameEnergyCounter.gameEnergyDidReach0Event += OnGameEnergyDidReach0;

            var id = SongDataUtils.GetHash(sceneSetupData.beatmapKey.levelId).ToUpper();
            songID = new SongID(id, sceneSetupData.beatmapKey.difficulty);

            var gameplayModifiersModelSO = relativeScoreAndImmediateRank.GetField<GameplayModifiersModelSO, RelativeScoreAndImmediateRankCounter>("_gameplayModifiersModel");

            SortPPCounters();

            relativeScoreAndImmediateRank.relativeScoreOrImmediateRankDidChangeEvent += ScoreUpdated;

            // Start every check up front so web requests run in parallel, then add counters in preferred order as they resolve
            var activeChecks = _ppCounters.Select(c => c.IsActive(songID)).ToList();

            for (int i = 0; i < _ppCounters.Count; i++)
            {
                var ppCounter = _ppCounters[i];
                if (await activeChecks[i])
                {
                    await ppCounter.InitData(songID, gameplayModifiersModelSO, gameplayModifiers, ppData.Curves);
                    if (_destroyed)
                    {
                        return;
                    }

                    ppCounter.InitCounter(CanvasUtility, Settings, _activeCounters.Count);
                    ppCounter.UpdateCounter(relativeScoreAndImmediateRank.relativeScore, _failed);
                    _activeCounters.Add(ppCounter);

                    if (_activeCounters.Count >= PluginSettings.Instance.maxCounters)
                    {
                        break;
                    }
                }
            }
        }

        private void ScoreUpdated()
        {
            var acc = relativeScoreAndImmediateRank.relativeScore;
            foreach (var counter in _activeCounters)
            {
                counter.UpdateCounter(acc, _failed);
            }
        }

        public override void CounterDestroy()
        {
            _destroyed = true;
            relativeScoreAndImmediateRank.relativeScoreOrImmediateRankDidChangeEvent -= ScoreUpdated;
        }

        private void SortPPCounters()
        {
            List<PPCounters> preferredOrder = SettingsUtils.GetCounterOrder(PluginSettings.Instance.preferredOrder, PluginSettings.Instance.numCounters);

            _ppCounters.Sort((x, y) =>
            {
                PPCounters xCounter = (PPCounters) System.Enum.Parse(typeof(PPCounters), x.GetType().Name.Replace("Counter", ""), true);
                PPCounters yCounter = (PPCounters) System.Enum.Parse(typeof(PPCounters), y.GetType().Name.Replace("Counter", ""), true);

                int xOrder = preferredOrder.IndexOf(xCounter);
                int yOrder = preferredOrder.IndexOf(yCounter);

                return xOrder.CompareTo(yOrder);
            });
        }

        private void OnGameEnergyDidReach0()
        {
            _failed = true;
        }
    }
}
