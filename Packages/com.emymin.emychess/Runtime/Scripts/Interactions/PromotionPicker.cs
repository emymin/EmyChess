
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Emychess.Interactions
{
    /// <summary>
    /// Behaviour for the promotion interface, show with <see cref="Setup(Piece)"/>, hide with <see cref="_Hide"/>
    /// </summary>
    public class PromotionPicker : UdonSharpBehaviour
    {
        public Board board;
        public GameObject piecesButtonsParent;
        [HideInInspector]
        public Piece targetPiece;
        private PromotionButton[] promotionButtons;
        private bool promotionSide;

        private void CachePromotionButtons()
        {
            if (piecesButtonsParent == null) return;
            promotionButtons = new PromotionButton[piecesButtonsParent.transform.childCount];
            for(int i = 0; i < piecesButtonsParent.transform.childCount; i++)
            {
                GameObject child = piecesButtonsParent.transform.GetChild(i).gameObject;
                // Promotion piece prefabs also contain a Piece UdonBehaviour. A
                // non-generic GetComponent could return that behaviour first and
                // then try to read promotionType from the wrong Udon program.
                promotionButtons[i] = child.GetComponent<PromotionButton>();
                if (promotionButtons[i] != null && promotionButtons[i].promotionType == "pawn")
                    child.SetActive(false);
            }
        }

        public void Start()
        {
            CachePromotionButtons();
        }
        /// <summary>
        /// Function that shows the promotion interface above the specified piece
        /// </summary>
        /// <param name="piece"></param>
        public void Setup(Piece piece)
        {
            if (piece == null || !piece.gameObject.activeInHierarchy || piecesButtonsParent == null) return;
            if (promotionButtons == null || promotionButtons.Length == 0) CachePromotionButtons();
            targetPiece = piece;
            promotionSide = piece.white;
            board._AllPiecesUngrabbable();
            // Keep the chooser inside the board footprint instead of directly
            // under the player-facing control bar on the promotion rank.
            float inwardOffset = targetPiece.white ? .85f : -.85f;
            transform.localPosition = new Vector3(-(targetPiece.x + .5f), .12f,
                -(targetPiece.y + .5f) + inwardOffset);
            transform.localRotation = targetPiece.white ? Quaternion.identity : Quaternion.identity * Quaternion.Euler(0, 180f, 0);
            piecesButtonsParent.SetActive(true);
            foreach(PromotionButton button in promotionButtons)
            {
                if (button != null) button._RefreshCounter();
            }
        }
        public void _PromotionDone()
        {
            _Hide();
            if (board.chessManager.IsReplayAnalysisActive()) board.chessManager._EndReplayAnalysisTurn();
            else board.chessManager.CompleteStandardTurn(promotionSide);
        }
        public void _Hide()
        {
            piecesButtonsParent.SetActive(false);
        }
        public void PromoteTo(string type)
        {
            // A pawn is not a valid promotion result.
            if (type == "pawn") return;
            // Ask the board: an Undo or a rebuilt position may have replaced the
            // pawn this chooser was opened for.
            targetPiece = board.GetPawnAwaitingPromotion();
            if (targetPiece == null) { _Hide(); return; }
            if (board.GetPiecesAvailableCount(type) > 0 )
            {
                int x = targetPiece.x;
                int y = targetPiece.y;
                bool white = targetPiece.white;
                Piece pawn = targetPiece;
                bool replayAnalysis = board.chessManager.IsReplayAnalysisActive();
                // Spawn first and retire the pawn only after success. A transient
                // VRCObjectPool ownership failure can no longer delete the pawn
                // and strand the turn with an empty promotion square.
                Piece promotedPiece = replayAnalysis
                    ? board._SpawnPieceLocal(x, y, white, type)
                    : board._SpawnPiece(x, y, white, type);
                if (promotedPiece == null)
                {
                    pawn._StabilizeBoardPosition();
                    board._RegenerateGrid();
                    return;
                }
                targetPiece = null;
                if (replayAnalysis) pawn._ReturnToPoolLocal();
                else pawn._ReturnToPool();
                board._RegenerateGrid();
                if (!replayAnalysis) board.chessManager.SetPendingPromotion(type);
                board.chessManager.SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(ChessManager.PlayPromotionSfx));
                _PromotionDone();
            }
        }
        
    }

}
