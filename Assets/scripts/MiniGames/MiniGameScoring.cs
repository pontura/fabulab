namespace MiniGames
{
    // The points of the minigames: the same for all of them, not set by each minigame
    public static class MiniGameScoring
    {
        // Per world unit traveled
        public const float PerDistanceUnit = 1;
        // Collecting the grabbable object
        public const int Grabbable = 50;
        // Doing a dash
        public const int Dash = 10;
        // Going through a character with the dash
        public const int DashHit = 25;
        // Destroying an enemy (shooter)
        public const int EnemyDestroyed = 30;
    }
}
