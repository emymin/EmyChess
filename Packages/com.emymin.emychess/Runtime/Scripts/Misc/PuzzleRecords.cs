using VRC.SDKBase;
using VRC.SDK3.Persistence;

namespace Emychess.Misc
{
    /// <summary>
    /// The puzzle high scores that VRChat saves for every player, one for each difficulty. Everybody
    /// can read the ones of all players in the instance, and only write their own.
    /// </summary>
    public static class PuzzleRecords
    {
        public const int Easy = 0;
        public const int Medium = 1;
        public const int Hard = 2;
        public const int Difficulties = 3;

        private const string Key = "EmyChess.PuzzleBest.";

        public static string GetDifficultyName(int difficulty)
        {
            if (difficulty == Easy) return "Easy";
            return difficulty == Medium ? "Medium" : "Hard";
        }

        /// <summary>0 if the player has no score yet, or if it has not been loaded.</summary>
        public static int Get(VRCPlayerApi player, int difficulty)
        {
            return PlayerData.GetInt(player, Key + GetDifficultyName(difficulty));
        }

        public static void Save(int difficulty, int score)
        {
            PlayerData.SetInt(Key + GetDifficultyName(difficulty), score);
        }
    }
}
