using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Emychess.Interactions
{
    /// <summary>
    /// A spare piece in the graveyard that puts new pieces of its type on the board in Free Placement.
    /// In VR it is grabbed and dropped on a square; on desktop it is clicked, then the square is clicked.
    /// </summary>
    /// <remarks>Its parent marks the place where it stands.</remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PiecePlacer : UdonSharpBehaviour
    {
        public Board board;
        public bool white;
        [Tooltip("The type of the pieces, for example pawn.")]
        public string type;

        private const float LiftedHeight = 0.4f;
        private VRC_Pickup pickup;

        // It can be hidden while somebody holds it.
        public void OnEnable() { _PutBack(); }

        /// <summary>Shows the piece while there are more of its type, and lets the local player use it or not.</summary>
        public void _Refresh(bool usable)
        {
            if (pickup == null) pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
            bool desktop = board.IsDesktop();
            pickup.pickupable = usable && !desktop;
            DisableInteractive = !usable || !desktop;
            gameObject.SetActive(board.HasUnusedPiece(type));
        }

        public override void Interact()
        {
            board._SelectPlacer(this);
        }

        public override void OnPickup() { board.clickSound.Play(); }

        public override void OnDrop()
        {
            Vector2 square = board._GetSquareAt(transform.position);
            _PutBack();
            _Place(Mathf.RoundToInt(square.x), Mathf.RoundToInt(square.y));
        }

        /// <summary>Raises the piece to show that it is selected.</summary>
        public void _Lift()
        {
            transform.localPosition = Vector3.up * LiftedHeight;
        }

        public void _PutBack()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        /// <summary>Puts a new piece on a square, replacing the piece that stands there.</summary>
        public void _Place(int x, int y)
        {
            if (board.isValidCoordinate(x, y)) board.chessManager._PlacePiece(type, white, x, y);
            else board.clickSound.Play();
        }
    }
}
