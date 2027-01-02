using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using UnityEngine.UI;
using JetBrains.Annotations;

namespace Emychess.Interactions
{
    /// <summary>
    /// A spare piece beside the board that puts new pieces on it in Free Placement.
    /// In VR it is grabbed and dropped on a square; on desktop it is clicked, then the square is clicked.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PiecePlacer : UdonSharpBehaviour
    {
        public Board board;
        public bool white;
        [Tooltip("Holds one mesh for each type of piece, named after it.")]
        public Transform pieceMeshParent;
        public Text availableText;
        public Text pieceCount;

        private const float PieceScale = 0.8f;
        private string[] types = { "pawn", "knight", "rook", "bishop", "queen", "king" };
        private int index;
        private VRC_Pickup pickup;

        public void OnEnable()
        {
            pieceMeshParent.localScale = Vector3.one;
            pieceMeshParent.rotation = board.transform.rotation;
            // The imported meshes bring their own transforms.
            foreach (Transform piece in pieceMeshParent)
            {
                piece.localPosition = Vector3.zero;
                piece.localRotation = Quaternion.identity;
                piece.localScale = Vector3.one * PieceScale;
            }
            ShowType(0);
        }

        [PublicAPI] public void _NextType() { ShowType(index + 1); }
        [PublicAPI] public void _PreviousType() { ShowType(index + types.Length - 1); }

        private void ShowType(int newIndex)
        {
            index = newIndex % types.Length;
            foreach (Transform piece in pieceMeshParent) piece.gameObject.SetActive(piece.name == types[index]);
            availableText.text = "Available " + types[index] + "s";
            _RefreshCount();
        }

        /// <summary>Shows how many pieces of the chosen type are left.</summary>
        public void _RefreshCount()
        {
            pieceCount.text = board.GetPiecesAvailableCount(types[index]).ToString();
        }

        /// <summary>Lets the local player use the placer or not.</summary>
        public void _SetUsable(bool usable)
        {
            if (pickup == null) pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
            bool desktop = board.IsDesktop();
            pickup.pickupable = usable && !desktop;
            DisableInteractive = !usable || !desktop;
            pieceMeshParent.gameObject.SetActive(usable);
        }

        public override void Interact()
        {
            board._SelectPlacer(this);
        }

        public override void OnDrop()
        {
            Vector2 square = board._GetSquareAt(transform.position);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            _Place(Mathf.RoundToInt(square.x), Mathf.RoundToInt(square.y));
        }

        /// <summary>Puts a new piece of the chosen type on a square, replacing the piece that stands there.</summary>
        public void _Place(int x, int y)
        {
            if (board.isValidCoordinate(x, y)) board.chessManager._PlacePiece(types[index], white, x, y);
        }
    }
}
