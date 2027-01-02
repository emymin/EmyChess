using UdonSharp;
using UnityEngine;

namespace Emychess.Interactions
{
    /// <summary>
    /// The pieces a pawn can become, shown next to it until its owner clicks one
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PromotionPicker : UdonSharpBehaviour
    {
        public Board board;
        public GameObject piecesButtonsParent;
        [Tooltip("The pieces a pawn can become, side by side, one square apart.")]
        public PromotionButton[] buttons;

        public void _Show(Piece pawn)
        {
            // Next to the pawn, but never beyond the left or right edge of the board.
            float overhang = (buttons.Length - 1) * .5f;
            float column = Mathf.Clamp(pawn.x, overhang, 7f - overhang);
            transform.localPosition = board._GetSquarePosition(column, pawn.y);
            transform.localRotation = Quaternion.Euler(0f, pawn.white ? 0f : 180f, 0f);
            piecesButtonsParent.SetActive(true);
            foreach (PromotionButton button in buttons) button._Show(pawn.white);
        }

        public void _Hide()
        {
            piecesButtonsParent.SetActive(false);
        }
    }
}
