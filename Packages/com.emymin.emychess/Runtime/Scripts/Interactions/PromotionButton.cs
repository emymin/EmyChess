using UdonSharp;
using UnityEngine;

namespace Emychess.Interactions
{
    /// <summary>One of the real pieces a pawn can become. Clicking it promotes the pawn.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PromotionButton : UdonSharpBehaviour
    {
        public PromotionPicker picker;
        public string promotionType;

        /// <summary>Gives the piece the colour of the pawn. It is hidden if the board has none of them left.</summary>
        public void _Show(bool white)
        {
            Board board = picker.board;
            GetComponent<Renderer>().material = white ? board.whitePieceMaterial : board.blackPieceMaterial;
            gameObject.SetActive(board.GetPiecesAvailableCount(promotionType) > 0);
        }

        public override void Interact()
        {
            picker.board.chessManager._PromotePawn(promotionType);
        }
    }
}
