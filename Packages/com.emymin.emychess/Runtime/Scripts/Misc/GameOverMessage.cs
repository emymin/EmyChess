
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

namespace Emychess.Misc
{
    /// <summary>
    /// Behaviour that shows or hides the game over message above the board
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class GameOverMessage : UdonSharpBehaviour
    {
        [UdonSynced][HideInInspector]
        public byte gameOverState; //0: not over, 1 checkmate, 2 stalemate, 3 time over, 4 resignation, 5 draw agreement, 6 repetition, 7 50-move rule, 8 insufficient material
        [UdonSynced][HideInInspector]
        public bool winningSide;
        public ChessManager chessManager;
        [Tooltip("The sign above the clock. Everyone sees it.")]
        public GameObject uiParent;
        public Text statusMessage;

        public void _Refresh()
        {
            bool isGameOver = gameOverState != 0;
            uiParent.SetActive(isGameOver);
            if (isGameOver)
            {
                VRCPlayerApi winningPlayer = chessManager == null ? null : chessManager.GetPlayer(winningSide);
                string winningPlayerName = winningPlayer == null ? (winningSide ? "White" : "Black") : winningPlayer.displayName;
                string message = "";
                switch (gameOverState)
                {
                    case 1:
                        message = winningPlayerName + " won by checkmate!";
                        break;
                    case 2:
                        message = "Draw by stalemate";
                        break;
                    case 3:
                        message = winningPlayerName + " won on time!";
                        break;
                    case 4:
                        message = winningPlayerName + " won by resignation!";
                        break;
                    case 5:
                        message = "Draw by agreement";
                        break;
                    case 6:
                        message = "Draw by repetition";
                        break;
                    case 7:
                        message = "Draw by the 50-move rule";
                        break;
                    case 8:
                        message = "Draw by insufficient material";
                        break;
                    default:
                        message = "ERROR, invalid game over state";
                        break;
                }
                statusMessage.text = message;
                if (chessManager != null && chessManager.board != null) chessManager.board._AllPiecesUngrabbable();
            }
        }
        public override void OnDeserialization()
        {
            _Refresh();
            if (chessManager == null) return;
            if (gameOverState != 0) chessManager.SetFinalResult(gameOverState, winningSide);
            // The result can arrive after the table state, and the buttons depend on both.
            chessManager._RefreshUI();
        }

        /// <summary>
        /// Sets a game over message
        /// </summary>
        /// <param name="type">1 checkmate, 2 stalemate, 3 time, 4 resignation, 5 agreed draw, 6 repetition, 7 50-move rule, 8 insufficient material</param>
        /// <param name="winningSide"></param>
        public void _SetGameOverMessage(int type,bool winningSide)
        {
            // A result is terminal. Ignore duplicate timeout/drop/network events.
            if (type == 0 || gameOverState != 0) return;
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            gameOverState = (byte)type;
            this.winningSide = winningSide;
            if (chessManager != null && chessManager.timer != null) chessManager.timer._StopForGameOver();
            if (chessManager != null) chessManager.SetFinalResult(gameOverState, winningSide);
            _Refresh();
            RequestSerialization();
        }
        /// <summary>
        /// Hides the game over message
        /// </summary>
        public void _Reset()
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            gameOverState = 0;
            _Refresh();
            RequestSerialization();
        }
        public void Start()
        {
            if (Networking.IsMaster) { _Reset(); }
            else { _Refresh(); }
        }
    }

}
