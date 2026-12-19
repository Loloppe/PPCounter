using Newtonsoft.Json;
using PPCounter.Data;
using PPCounter.Utilities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using static PPCounter.Utilities.Structs;

namespace PPCounter.Calculators
{
    /// <summary>
    /// Calculates ScoreSaber pp for a specific realm using the ScoreSaber v2 API.
    /// Create one instance per map, so the in-game counter and the menu view don't share state.
    /// </summary>
    internal class ScoreSaberRealmCalculator
    {
        public enum Status
        {
            Ranked,
            NotRanked,
            Unavailable
        }

        private const string API_URL = "https://scoresaber.com/api/v2/";
        private const string GAME_MODE = "SoloStandard";
        // Used when the curve endpoint doesn't return a maxPP
        private const float PP_PER_STAR = 42.117208413f;

        // ScoreSaber's values at the time of writing, used if the API doesn't send any
        private static readonly Dictionary<string, float> DEFAULT_MODIFIER_VALUES = new Dictionary<string, float>
        {
            { "NO", -0.05f },
            { "NB", -0.1f },
            { "NF", -0.5f },
            { "SS", -0.3f },
            { "NA", -0.3f },
            { "FS", 0.08f },
            { "DA", 0.02f },
            { "GN", 0.04f },
        };

        private static readonly HttpClient _client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        private readonly int _realmId;

        private Dictionary<string, float> _modifierValues = DEFAULT_MODIFIER_VALUES;
        private bool _positiveModifiers;
        private float _stars;
        private float _basePP;

        private List<Point> _standardCurve;
        private List<Point> _modifierCurve;

        private List<Point> _curve;
        private float[] _slopes;
        private float _multiplier = 1f;

        public ScoreSaberRealmCalculator(int realmId)
        {
            _realmId = realmId;
        }

        public float Stars => _stars;

        public async Task<Status> GetData(SongID songID)
        {
            _curve = null;

            try
            {
                string leaderboardUrl = $"{API_URL}leaderboards/hash/{songID.id}/{GAME_MODE}/{GetDifficultyNumber(songID.difficulty)}?realmId={_realmId}";
                var (leaderboardStatus, leaderboard) = await Get<SSLeaderboard>(leaderboardUrl).ConfigureAwait(false);
                if (leaderboardStatus != Status.Ranked)
                {
                    return leaderboardStatus;
                }

                if (leaderboard?.realm?.leaderboardStatus != "RANKED")
                {
                    return Status.NotRanked;
                }

                string curveUrl = $"{API_URL}realms/{_realmId}/pp-curve?leaderboardId={leaderboard.id}";
                var (curveStatus, curve) = await Get<SSRealmCurve>(curveUrl).ConfigureAwait(false);
                if (curveStatus != Status.Ranked)
                {
                    return curveStatus;
                }

                _standardCurve = ToCurve(curve?.curve);
                if (_standardCurve == null)
                {
                    return Status.Unavailable;
                }
                _modifierCurve = ToCurve(curve.positiveModifierCurve) ?? _standardCurve;

                _positiveModifiers = leaderboard.realm.positiveModifiers;
                _stars = leaderboard.realm.stars;
                _modifierValues = ParseModifierValues(leaderboard.realm.modifierValues) ?? DEFAULT_MODIFIER_VALUES;

                // Despite its name, maxPP is the base pp (stars * pp per star), i.e. the value at a curve multiplier of 1,
                // the same as maxPP in the v1 API. The pp for a score is maxPP * curve(accuracy).
                _basePP = curve.maxPP > 0
                    ? curve.maxPP.Value
                    : _stars * PP_PER_STAR;

                SetModifiers(null);
                return _basePP > 0 ? Status.Ranked : Status.NotRanked;
            }
            catch (Exception e)
            {
                Plugin.log.Warn(e);
                Plugin.log.Warn($"Error during ScoreSaber realm {_realmId} data fetch from API for this map");
                return Status.Unavailable;
            }
        }

        /// <summary>
        /// Selects the curve and the score multiplier. Pass null to calculate without modifiers.
        /// </summary>
        public void SetModifiers(GameplayModifiers modifiers)
        {
            _curve = _positiveModifiers ? _modifierCurve : _standardCurve;
            _slopes = _curve != null ? CurveUtils.GetSlopes(_curve) : null;

            _multiplier = 1f;
            if (modifiers == null)
            {
                return;
            }

            foreach (var code in GetModifierCodes(modifiers))
            {
                if (_modifierValues.TryGetValue(code, out float value) && (value <= 0 || _positiveModifiers))
                {
                    _multiplier += value;
                }
            }
        }

        public float CalculatePP(float accuracy, bool failed = false)
        {
            if (_curve == null)
            {
                return 0;
            }

            var multiplier = _multiplier;
            if (failed)
            {
                multiplier += _modifierValues.TryGetValue("NF", out float nf) ? nf : -0.5f;
            }

            float pp = _basePP * CurveUtils.GetCurveMultiplier(_curve, _slopes, accuracy * multiplier);
            if (float.IsInfinity(pp) || float.IsNaN(pp))
            {
                pp = 0;
            }

            return pp;
        }

        private static List<string> GetModifierCodes(GameplayModifiers modifiers)
        {
            // NF is applied through CalculatePP's failed parameter, once the player actually fails
            var codes = new List<string>();

            if (modifiers.songSpeed.Equals(GameplayModifiers.SongSpeed.Faster)) codes.Add("FS");
            else if (modifiers.songSpeed.Equals(GameplayModifiers.SongSpeed.SuperFast)) codes.Add("SF");
            else if (modifiers.songSpeed.Equals(GameplayModifiers.SongSpeed.Slower)) codes.Add("SS");
            if (modifiers.disappearingArrows) codes.Add("DA");
            if (modifiers.ghostNotes) codes.Add("GN");
            if (modifiers.noArrows) codes.Add("NA");
            if (modifiers.noBombs) codes.Add("NB");
            if (modifiers.enabledObstacleType.Equals(GameplayModifiers.EnabledObstacleType.NoObstacles)) codes.Add("NO");
            if (modifiers.proMode) codes.Add("PM");
            if (modifiers.smallCubes) codes.Add("SC");
            if (modifiers.strictAngles) codes.Add("SA");
            if (modifiers.instaFail) codes.Add("IF");
            if (modifiers.energyType.Equals(GameplayModifiers.EnergyType.Battery)) codes.Add("BE");

            return codes;
        }

        private static async Task<(Status, T)> Get<T>(string url) where T : class
        {
            using HttpResponseMessage res = await _client.GetAsync(url).ConfigureAwait(false);
            if (res.StatusCode == HttpStatusCode.NotFound)
            {
                return (Status.NotRanked, null);
            }
            if (!res.IsSuccessStatusCode)
            {
                // 403 is returned while a realm is restricted
                Plugin.log.Warn($"ScoreSaber API returned {(int) res.StatusCode} for {url}");
                return (Status.Unavailable, null);
            }

            var str = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            var obj = JsonConvert.DeserializeObject<T>(str);
            return (obj != null ? Status.Ranked : Status.Unavailable, obj);
        }

        private static List<Point> ToCurve(List<float[]> points)
        {
            if (points == null)
            {
                return null;
            }

            var curve = points
                .Where(p => p != null && p.Length >= 2)
                .Select(p => new Point { x = p[0], y = p[1] })
                .OrderBy(p => p.x)
                .ToList();

            return curve.Count >= 2 ? curve : null;
        }

        private static Dictionary<string, float> ParseModifierValues(string modifierValues)
        {
            if (string.IsNullOrEmpty(modifierValues))
            {
                return null;
            }

            try
            {
                var pairs = JsonConvert.DeserializeObject<List<List<object>>>(modifierValues);
                var result = new Dictionary<string, float>();
                foreach (var pair in pairs)
                {
                    if (pair?.Count >= 2 && pair[0] is string code)
                    {
                        result[code] = Convert.ToSingle(pair[1], CultureInfo.InvariantCulture);
                    }
                }
                return result.Count > 0 ? result : null;
            }
            catch (Exception e)
            {
                Plugin.log.Warn($"Couldn't parse ScoreSaber modifier values: {e.Message}");
                return null;
            }
        }

        private static int GetDifficultyNumber(BeatmapDifficulty difficulty)
        {
            switch (difficulty)
            {
                case BeatmapDifficulty.Easy:
                    return 1;
                case BeatmapDifficulty.Normal:
                    return 3;
                case BeatmapDifficulty.Hard:
                    return 5;
                case BeatmapDifficulty.Expert:
                    return 7;
                case BeatmapDifficulty.ExpertPlus:
                    return 9;
                default:
                    throw new Exception("Unknown beatmap difficulty:" + difficulty.ToString());
            }
        }
    }
}
