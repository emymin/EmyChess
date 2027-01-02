using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

namespace Emychess.Misc
{
    /// <summary>
    /// Puzzle mode: one player solves random puzzles of one difficulty until the time for a puzzle is up.
    /// </summary>
    /// <remarks>
    /// Only the solver's own copy of this does anything. What everybody sees is synced by <see cref="ChessManager"/>.
    /// The puzzles come from the Lichess database, https://database.lichess.org/#puzzles, which anyone may use (CC0).
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PuzzleRush : UdonSharpBehaviour
    {
        public ChessManager chessManager;
        [Tooltip("Seconds for a puzzle. Solving it gives all of them back, a wrong move does not.")]
        public float duration = 30f;
        [Tooltip("Seconds until the opponent answers or the next puzzle appears.")]
        public float pause = 0.4f;
        /// <summary>
        /// One puzzle per line, with the first four columns of the Lichess database: id, position, moves and rating.
        /// The first move is the one of the opponent. The list goes from easy to hard, and each difficulty has a third of it.
        /// Hidden, because the inspector cuts off a text of this length.
        /// </summary>
        [HideInInspector] public string puzzles;

        public const int Easy = 0;
        public const int Medium = 1;
        public const int Hard = 2;
        private const int Difficulties = 3;

        private const string BestScoreKey = "EmyChess.PuzzleBest.";
        private bool restored;
        private int[] bestScores = new int[Difficulties];
        private string[] list;
        /// <summary>How many puzzles of each difficulty the player has seen, so that none comes back before all others were shown.</summary>
        private int[] shownPuzzles = new int[Difficulties];
        private string[] moves;
        private int nextMove;
        /// <summary>The solver has moved, and after the pause it goes on with the opponent's answer or the next puzzle.</summary>
        private bool waiting;
        private bool puzzleOver;

        public string GetDifficultyName(int difficulty)
        {
            if (difficulty == Easy) return "Easy";
            return difficulty == Medium ? "Medium" : "Hard";
        }

        /// <summary>Starts a run with the first puzzle.</summary>
        public void _Begin()
        {
            if (list == null) list = puzzles.Split('\n');
            ShowNextPuzzle();
        }

        private void ShowNextPuzzle()
        {
            string[] columns = DrawPuzzle(chessManager.puzzleDifficulty).Split(',');
            waiting = false;
            moves = columns[2].Split(' ');
            nextMove = 1;
            chessManager._ShowPuzzle(columns[1], moves[0]);
        }

        /// <summary>Draws a random puzzle like a card: it swaps places with the next one of the list, and the ones before that are used up.</summary>
        private string DrawPuzzle(int difficulty)
        {
            int start = list.Length * difficulty / Difficulties;
            int end = list.Length * (difficulty + 1) / Difficulties;
            int next = start + shownPuzzles[difficulty] % (end - start);
            int drawn = Random.Range(next, end);
            string puzzle = list[drawn];
            list[drawn] = list[next];
            list[next] = puzzle;
            shownPuzzles[difficulty]++;
            return puzzle;
        }

        /// <summary>Compares a move of the solver with the solution. A puzzle can have several checkmates, and each of them is right.</summary>
        /// <param name="move">Both squares and the letter of a promotion, such as e2e4 or e7e8q</param>
        public void _JudgeMove(string move, bool checkmate)
        {
            bool right = checkmate || move == moves[nextMove];
            bool solved = right && (checkmate || nextMove == moves.Length - 1);
            nextMove++;
            puzzleOver = solved || !right;
            if (puzzleOver) chessManager._CountPuzzle(solved);
            if (solved) KeepBestScore();
            waiting = true;
            SendCustomEventDelayedSeconds(nameof(_GoOn), pause);
        }

        public void _GoOn()
        {
            // The time may be up by now, or another run may have begun.
            if (!waiting || !chessManager.IsSolving()) return;
            if (puzzleOver)
            {
                ShowNextPuzzle();
                return;
            }
            waiting = false;
            nextMove++;
            chessManager._PlayOpponentMove(moves[nextMove - 1]);
        }

        #region High scores
        /// <summary>The most puzzles of this difficulty the local player has solved in one run, on this table or on any other of this world.</summary>
        public int GetBestScore(int difficulty)
        {
            if (restored) bestScores[difficulty] = Mathf.Max(bestScores[difficulty], GetSavedScore(difficulty));
            return bestScores[difficulty];
        }

        private void KeepBestScore()
        {
            int difficulty = chessManager.puzzleDifficulty;
            if (chessManager.puzzleScore <= GetBestScore(difficulty)) return;
            bestScores[difficulty] = chessManager.puzzleScore;
            if (restored) SaveScore(difficulty);
        }

        private int GetSavedScore(int difficulty)
        {
            return PlayerData.GetInt(Networking.LocalPlayer, BestScoreKey + GetDifficultyName(difficulty));
        }

        private void SaveScore(int difficulty)
        {
            PlayerData.SetInt(BestScoreKey + GetDifficultyName(difficulty), bestScores[difficulty]);
        }

        /// <summary>From now on the saved high scores can be read. Saves the ones the player was fast enough to beat already.</summary>
        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            restored = true;
            for (int difficulty = 0; difficulty < Difficulties; difficulty++)
            {
                if (bestScores[difficulty] > GetSavedScore(difficulty)) SaveScore(difficulty);
            }
        }
        #endregion
    }
}
