namespace Cyclis.Core
{
    /// <summary>All gameplay numbers live here.</summary>
    public static class Tuning
    {
        // 48 cells around, 12 deep. Together they set the hub: here 21% of the radius.
        public static readonly BoardSize Board = new BoardSize(48, 12);

        // The fall speed eases from the start toward the limit and never reaches it.
        // The limit is what a player with a top 10% reaction time can survive (tools/DifficultySim).
        public const double FallSpeed = 1.85;        // rings per second at the start
        public const double FallSpeedLimit = 14.0;
        public const double FallSpeedRings = 16.0;   // higher is gentler: half of the limit comes after about this many rings

        // Warm-up: a limit on the speed that rises with the time played, in the same shape as the curve:
        // WarmUpSpeed at the start, WarmUpEndSpeed after WarmUpEnd seconds. Then it lets go over WarmUpRelease seconds.
        public const double WarmUpSpeed = 1.3;        // rings per second: about 8 s from the hub to the wall
        public const double WarmUpEnd = 180;          // seconds of play
        public const double WarmUpEndSpeed = 3.48;
        public const double WarmUpRelease = 30;       // seconds to ease up to the curve, so the speed does not jump

        public const double SoftDropSpeed = 16.6;
        public const double LockDelay = 0.5;         // time to slide after touching down
        public const int MaxLockResets = 15;         // moves that restart the lock delay
        public const double MoveDelay = 0.17 / 1.5;  // hold time before a move repeats
        public const double MoveReturn = 0.17;       // the same, when going back to a key that stayed down: longer than fingers overlap
        public const double MoveRepeat = 0.03 / 1.5; // time between repeats
        public const int RingsPerLevel = 4;
        public const double ClearTime = 0.35;        // pause while full rings flash
        public static readonly int[] RingScore = { 0, 100, 300, 500, 800 };
        public const int PieceScore = 10;

        // The world top 10 checks scores with these rules (server/src/rules.js). Raise it when a rule above changes
        // how scores are made, there as well, and the world list starts over.
        public const string ScoreBoard = "1";
    }
}
