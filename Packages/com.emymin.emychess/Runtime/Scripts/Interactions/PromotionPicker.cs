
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
        [Tooltip("The pieces a pawn can become, side by side, one square apart.")]
        public PromotionButton[] buttons;
        private bool promotionSide;

        /// <summary>
        /// Function that shows the promotion interface above the specified piece
        /// </summary>
        /// <param name="piece"></param>
        public void Setup(Piece piece)
        {
            if (piece == null || !piece.gameObject.activeInHierarchy) return;
            targetPiece = piece;
            promotionSide = piece.white;
            board._AllPiecesUngrabbable();
            // Next to the pawn, but never beyond the left or right edge of the board.
            float overhang = (buttons.Length - 1) * .5f;
            float column = Mathf.Clamp(piece.x, overhang, 7f - overhang);
            transform.localPosition = new Vector3(-(column + .5f), 0f, -(piece.y + .5f));
            transform.localRotation = targetPiece.white ? Quaternion.identity : Quaternion.identity * Quaternion.Euler(0, 180f, 0);
            piecesButtonsParent.SetActive(true);
            foreach (PromotionButton button in buttons) button._Show(piece.white);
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
