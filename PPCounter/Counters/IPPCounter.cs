using CountersPlus.Custom;
using CountersPlus.Utils;
using System.Threading.Tasks;
using UnityEngine;
using static PPCounter.Utilities.Structs;

namespace PPCounter.Counters
{
    internal interface IPPCounter
    {
        public Task InitData(SongID songID, GameplayModifiersModelSO gameplayModifiersModelSO, GameplayModifiers gameplayModifiers, Leaderboards leaderboards);

        public void InitCounter(CanvasUtility canvasUtility, CustomConfigModel settings, int counterIndex);

        public void UpdateCounter(float acc, bool failed = false);

        public Sprite GetIcon();

        public Task<bool> IsActive(SongID songID);
    }
}
