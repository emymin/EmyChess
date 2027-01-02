using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Emychess.Misc
{
    /// <summary>
    /// The result of the game, and the sign above the middle of the board that shows it to everyone
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class GameOverMessage : UdonSharpBehaviour
    {
        public const int NotOver = 0;
        public const int Checkmate = 1;
        public const int Stalemate = 2;
        public const int TimeOver = 3;
        public const int Resignation = 4;
        public const int DrawAgreed = 5;
        public const int Repetition = 6;
        public const int FiftyMoves = 7;
        public const int InsufficientMaterial = 8;
        public const int PuzzlesOver = 9;

        /// <summary>One of the results above</summary>
        [UdonSynced][HideInInspector]
        public byte gameOverState;
        [UdonSynced][HideInInspector]
        public bool winningSide;
        public ChessManager chessManager;
        [Tooltip("The sign above the middle of the board. Everyone sees it.")]
        public GameObject uiParent;
        public Text statusMessage;

        public void Start()
        {
            if (Networking.IsMaster) _Reset();
            else _Refresh();
        }

        public void _Refresh()
        {
            // It steps aside while the players look at other moves, so that it never stands in front of them.
            uiParent.SetActive(gameOverState != NotOver && chessManager.IsAtLastMove());
            statusMessage.text = GetMessage();
        }

        private string GetMessage()
        {
            switch (gameOverState)
            {
                case NotOver: return "";
                case Checkmate: return GetWinnerName() + " won by checkmate!";
                case Stalemate: return "Draw by stalemate";
                case TimeOver: return GetWinnerName() + " won on time!";
                case Resignation: return GetWinnerName() + " won by resignation!";
                case DrawAgreed: return "Draw by agreement";
                case Repetition: return "Draw by repetition";
                case FiftyMoves: return "Draw by the 50-move rule";
                case PuzzlesOver: return GetWinnerName() + " solved " + GetSolvedPuzzles();
                default: return "Draw by insufficient material";
            }
        }

        private string GetSolvedPuzzles()
        {
            string difficulty = chessManager.puzzleRush.GetDifficultyName(chessManager.puzzleDifficulty).ToLower();
            return chessManager.puzzleScore + " " + difficulty + (chessManager.puzzleScore == 1 ? " puzzle" : " puzzles");
        }

        private string GetWinnerName()
        {
            VRCPlayerApi winner = chessManager.GetPlayer(winningSide);
            if (winner != null) return winner.displayName;
            return winningSide ? "White" : "Black";
        }

        public override void OnDeserialization()
        {
            _Refresh();
            if (gameOverState != NotOver) chessManager.SetFinalResult(gameOverState, winningSide);
            // The result can arrive after the table state, and the buttons depend on both.
            chessManager._RefreshUI();
        }

        /// <summary>Ends the game with a result. The first one counts, whatever arrives later.</summary>
        public void _SetGameOverMessage(int result, bool winner)
        {
            if (gameOverState != NotOver) return;
            winningSide = winner;
            chessManager.timer._StopForGameOver();
            chessManager.SetFinalResult(result, winner);
            SetState(result);
        }

        /// <summary>
        /// Hides the game over message
        /// </summary>
        public void _Reset()
        {
            SetState(NotOver);
        }

        private void SetState(int result)
        {
            Networking.SetOwner(Networking.LocalPlayer, gameObject);
            gameOverState = (byte)result;
            _Refresh();
            RequestSerialization();
        }
    }
}
