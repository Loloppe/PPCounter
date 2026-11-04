using CountersPlus.Custom;
using CountersPlus.Utils;
using PPCounter.Utilities;
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace PPCounter.Counters
{
    internal class HitbloqCounter : IPPCounter
    {
        public Sprite GetIcon()
        {
            return PPCounter._hitbloqIcon;
        }

        public Task<bool> IsActive(Structs.SongID songID)
        {
            return Task.FromResult(false);
        }

        public Task InitData(Structs.SongID songID, GameplayModifiersModelSO gameplayModifiersModelSO, GameplayModifiers gameplayModifiers, Structs.Leaderboards leaderboards)
        {
            throw new NotImplementedException();
        }

        public void InitCounter(CanvasUtility canvasUtility, CustomConfigModel settings, int counterIndex)
        {
            throw new NotImplementedException();
        }

        public void UpdateCounter(float acc, bool failed = false)
        {
            throw new NotImplementedException();
        }
    }
}
