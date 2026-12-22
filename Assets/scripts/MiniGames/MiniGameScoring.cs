namespace MiniGames
{
    // The points of the minigames: the same for all of them, not set by each minigame
    public static class MiniGameScoring
    {
        // Per world unit traveled
        public const float PerDistanceUnit = 1;
        // Collecting the grabbable object
        public const int Grabbable = 50;
        // Collecting the power-up (runner: it can't be hit for a while)
        public const int PowerUp = 100;
        // Doing a dash
        public const int Dash = 250;
        // Going through a character with the dash
        public const int DashHit = 25;
        // Destroying an enemy (shooter)
        public const int EnemyDestroyed = 30;
        // Finding a pair (memotest): the faster, the more points. The seconds since the last pair found (or since the
        // cards were turned), + MistakeSeconds per mistake in them.
        // Points = max(PairMin, PairMax - PairLostPerSecond * seconds). Ex: 1 s = 90, 4 s = 60, 9 s or more = 10
        public const int PairMax = 100;
        public const int PairMin = 10;
        public const float PairLostPerSecond = 10;
        // Catching a good one (falling assets)
        public const int Caught = 10;
        // Each 2 cards turned that are not a pair (memotest)
        public const float MistakeSeconds = 3;
        // A sequence repeated right (simon): per step of it (a sequence of 4: 200). Much more than the touches
        public const int SequenceStep = 50;
        // Each right touch of the sequence (simon): the faster after the one before (or after the sequence was shown),
        // the more points. At once = SequenceTapMax, after SequenceTapSlowSeconds or more = SequenceTapMin
        public const int SequenceTapMax = 20;
        public const int SequenceTapMin = 2;
        public const float SequenceTapSlowSeconds = 2;
        // A piece put in its place (puzzle), and the bonus of solving it: like a pair of the memotest, by the seconds
        // it took (PairFound, times SolvedFactor)
        public const int PiecePlaced = 10;
        public const int SolvedFactor = 3;
        // Touching a good one before it hides (peekaboo): the faster, the more points. By the part of the time it is
        // out that has passed: at once = PeekedMax, just before hiding = PeekedMin
        public const int PeekedMax = 50;
        public const int PeekedMin = 5;
        // Flying (flyer): per tenth of a second
        public const int PerTenthFlown = 1;
        // Each grabbable of a bonus zone (flyer): there are many
        public const int BonusGrabbable = 10;
        // Knocking down a character (demolition), a block falling, and each shot left when all of them are down
        public const int TargetDown = 100;
        public const int BlockDown = 10;
        public const int ShotLeft = 200;
        // Each grabbable the thrown figure touches in the sky (demolition): there are many
        public const int SkyGrabbable = 20;

        // A piece stacked right (tower): the faster after the options appeared, the more points. At once =
        // TowerPieceMax, after TowerPieceSlowSeconds or more = TowerPieceMin. Times the multiplier of the streak
        // (StreakMultiplier)
        public const int TowerPieceMax = 30;
        public const int TowerPieceMin = 5;
        public const float TowerPieceSlowSeconds = 3;
        // Streak (tower, balance tower): every StreakStep right ones in a row, the points multiply one more (x2, x3...),
        // up to StreakMax. A mistake starts it again
        public const int StreakStep = 3;
        public const int StreakMax = 4;
        // A tower completed: per piece of it
        public const int TowerDonePerPiece = 20;
        // Balance tower: each item that stays on the tower (times StreakMultiplier); a perfect drop (centered on the
        // one under it) adds BalancePerfect; each level of height reached (one item tall) adds BalancePerLevel
        public const int BalanceItem = 20;
        public const int BalancePerfect = 30;
        public const int BalancePerLevel = 15;

        public static int PairFound(float seconds, int mistakes)
        {
            float total = seconds + mistakes * MistakeSeconds;
            return UnityEngine.Mathf.Max(PairMin, UnityEngine.Mathf.RoundToInt(PairMax - PairLostPerSecond * total));
        }

        // seconds: since the touch before (or since the sequence was shown)
        public static int SequenceTap(float seconds) =>
            UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Lerp(SequenceTapMax, SequenceTapMin,
                UnityEngine.Mathf.Clamp01(seconds / SequenceTapSlowSeconds)));

        // seconds: since the options appeared. streak: right pieces in a row before this one
        public static int TowerPiece(float seconds, int streak) =>
            UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Lerp(TowerPieceMax, TowerPieceMin,
                UnityEngine.Mathf.Clamp01(seconds / TowerPieceSlowSeconds))) * StreakMultiplier(streak);

        // streak: right ones in a row before this one
        public static int StreakMultiplier(int streak) =>
            UnityEngine.Mathf.Min(StreakMax, 1 + UnityEngine.Mathf.Max(0, streak) / StreakStep);

        public static int BalanceItemPoints(int streak) => BalanceItem * StreakMultiplier(streak);

        // elapsed01: the part of the time out that had passed when it was touched (0..1)
        public static int Peeked(float elapsed01) =>
            UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Lerp(PeekedMax, PeekedMin, UnityEngine.Mathf.Clamp01(elapsed01)));
    }
}
