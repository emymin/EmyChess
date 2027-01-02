using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

namespace Emychess.Misc
{
    /// <summary>
    /// Puzzle mode: one player solves as many puzzles as possible before the time is up. Each one is harder than the last.
    /// </summary>
    /// <remarks>
    /// Only the solver's own copy of this does anything. What everybody sees is synced by <see cref="ChessManager"/>.
    /// The puzzles come from the Lichess database, https://database.lichess.org/#puzzles, which anyone may use (CC0).
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PuzzleRush : UdonSharpBehaviour
    {
        public ChessManager chessManager;
        [Tooltip("Seconds of one run.")]
        public float duration = 60f;
        [Tooltip("Seconds until the opponent answers or the next puzzle appears.")]
        public float pause = 0.4f;
        [Tooltip("The list goes from easy to hard. The first puzzle of a run is one of this many, the second one of the next, and so on.")]
        public int puzzlesPerLevel = 40;
        /// <summary>
        /// One puzzle per line, with the first four columns of the Lichess database: id, position, moves and rating.
        /// The first move is the one of the opponent. Hidden, because the inspector cuts off a text of this length.
        /// </summary>
        [HideInInspector] public string puzzles;

        private const string BestScoreKey = "EmyChess.PuzzleBest.v1";
        private bool restored;
        private int bestScore;
        private string[] list;
        private int shownPuzzles;
        private string[] moves;
        private int nextMove;
        /// <summary>The solver has moved, and after the pause it goes on with the opponent's answer or the next puzzle.</summary>
        private bool waiting;
        private bool puzzleOver;

        /// <summary>Starts a run with the first puzzle.</summary>
        public void _Begin()
        {
            if (list == null) list = puzzles.Split('\n');
            shownPuzzles = 0;
            ShowNextPuzzle();
        }

        private void ShowNextPuzzle()
        {
            int level = Mathf.Min(shownPuzzles, list.Length / puzzlesPerLevel - 1);
            string[] columns = list[level * puzzlesPerLevel + Random.Range(0, puzzlesPerLevel)].Split(',');
            shownPuzzles++;
            waiting = false;
            moves = columns[2].Split(' ');
            nextMove = 1;
            chessManager._ShowPuzzle(columns[1], moves[0]);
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

        #region High score
        /// <summary>The most puzzles the local player has solved in one run, on this table or on any other of this world.</summary>
        public int GetBestScore()
        {
            if (restored) bestScore = Mathf.Max(bestScore, PlayerData.GetInt(Networking.LocalPlayer, BestScoreKey));
            return bestScore;
        }

        private void KeepBestScore()
        {
            if (chessManager.puzzleScore <= GetBestScore()) return;
            bestScore = chessManager.puzzleScore;
            if (restored) PlayerData.SetInt(BestScoreKey, bestScore);
        }

        /// <summary>From now on the saved high score can be read. Saves the new one if the player was faster and has beaten it already.</summary>
        public override void OnPlayerRestored(VRCPlayerApi player)
        {
            if (!Utilities.IsValid(player) || !player.isLocal) return;
            restored = true;
            if (bestScore > PlayerData.GetInt(player, BestScoreKey)) PlayerData.SetInt(BestScoreKey, bestScore);
        }
        #endregion
    }
}
