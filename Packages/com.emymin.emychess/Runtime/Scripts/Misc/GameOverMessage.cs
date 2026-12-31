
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
        public Text titleMessage;
        public Text statusMessage;
        public GameObject uiParent;
        public Text secondaryTitleMessage;
        public Text secondaryStatusMessage;
        public GameObject secondaryUiParent;
        [Tooltip("Old always-visible game-over panel. Kept disabled; event notifications use uiParent instead.")]
        public GameObject legacyUiParent;

        public void _Refresh()
        {
            bool isGameOver = gameOverState != 0;
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            bool localIsWhite = localPlayer != null && chessManager != null && chessManager.GetPlayer(true) == localPlayer;
            bool localIsBlack = localPlayer != null && chessManager != null && chessManager.GetPlayer(false) == localPlayer;
            if (legacyUiParent != null) legacyUiParent.SetActive(false);
            // Each result popup is local to the player seated on that side.
            // Spectators and the opponent's panel do not receive this popup.
            if (uiParent != null) uiParent.SetActive(isGameOver && localIsWhite);
            if (secondaryUiParent != null) secondaryUiParent.SetActive(isGameOver && localIsBlack);
            if (isGameOver)
            {
                VRCPlayerApi winningPlayer = chessManager == null ? null : chessManager.GetPlayer(winningSide);
                string winningPlayerName = winningPlayer == null ? (winningSide ? "White" : "Black") : winningPlayer.displayName;
                string message = "";
                string title = "GAME OVER";
                switch (gameOverState)
                {
                    case 1: 
                        title = "CHECKMATE";
                        message = winningPlayerName + " wins";
                        break;
                    case 2: 
                        title = "STALEMATE";
                        message = "Draw - no legal moves";
                        break;
                    case 3:
                        title = "TIME'S UP";
                        message = winningPlayerName + " wins";
                        break;
                    case 4:
                        VRCPlayerApi resignedPlayer = chessManager == null ? null : chessManager.GetPlayer(!winningSide);
                        string resignedName = resignedPlayer == null ? (!winningSide ? "White" : "Black") : resignedPlayer.displayName;
                        title = "RESIGNATION";
                        message = winningPlayerName + " wins - " + resignedName + " resigned";
                        break;
                    case 5:
                        title = "DRAW";
                        message = "Draw by agreement";
                        break;
                    case 6:
                        title = "DRAW";
                        message = "Draw by repetition";
                        break;
                    case 7:
                        title = "DRAW";
                        message = "Draw by 50-move rule";
                        break;
                    case 8:
                        title = "DRAW";
                        message = "Draw by insufficient material";
                        break;
                    default:
                        message = "ERROR, invalid game over state";
                        break;
                }
                if (titleMessage != null)
                {
                    titleMessage.text = title;
                    statusMessage.text = message;
                }
                else statusMessage.text = title + "\n" + message;
                if (secondaryTitleMessage != null) secondaryTitleMessage.text = title;
                if (secondaryStatusMessage != null) secondaryStatusMessage.text = message;
                if (chessManager != null && chessManager.board != null) chessManager.board._AllPiecesUngrabbable();
            }
        }
        public override void OnDeserialization()
        {
            _Refresh();
            if (gameOverState != 0 && chessManager != null)
                chessManager.QueueFinalResultLog(gameOverState, winningSide);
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
            if (chessManager != null) chessManager.QueueFinalResultLog(type, winningSide);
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
            if (legacyUiParent != null) legacyUiParent.SetActive(false);
            if (Networking.IsMaster) { _Reset(); }
            else { _Refresh(); }
        }
    }

}
