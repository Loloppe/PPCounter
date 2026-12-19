using System.Collections.Generic;

namespace PPCounter.Data
{
    // GET /api/v2/leaderboards/hash/{hash}/{mode}/{difficulty}?realmId={realmId}
    public class SSLeaderboard
    {
        public long id { get; set; }
        public SSLeaderboardRealm realm { get; set; }
    }

    public class SSLeaderboardRealm
    {
        public int realmId { get; set; }
        public string leaderboardStatus { get; set; }
        public bool positiveModifiers { get; set; }
        public float stars { get; set; }
        // Not in the OpenAPI schema, but returned by the API as a JSON encoded string, e.g. "[[\"NO\",-0.05],[\"FS\",0.08]]"
        public string modifierValues { get; set; }
    }

    // GET /api/v2/realms/{realmId}/pp-curve?leaderboardId={leaderboardId}
    public class SSRealmCurve
    {
        // Base pp (pp at a curve multiplier of 1), not the pp for a 100% score
        public float? maxPP { get; set; }
        public float? maxScore { get; set; }
        public List<float[]> curve { get; set; }
        public List<float[]> positiveModifierCurve { get; set; }
    }
}
