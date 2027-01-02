using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using System;

namespace Emychess
{
    /// <summary>
    /// Behaviour for a chess piece. VR players grab it, desktop players click it.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class Piece : UdonSharpBehaviour
    {
        // Set by the inspector of the board when it creates the pieces
        [HideInInspector]
        public Board board;
        [HideInInspector]
        public string type;

        /// <summary>File, 0 for a to 7 for h. Change it with <see cref="Board._MovePiece"/>.</summary>
        [NonSerialized] public int x;
        /// <summary>Rank, 0 to 7</summary>
        [NonSerialized] public int y;
        [NonSerialized] public bool white;
        /// <summary>The letter of the piece in a FEN</summary>
        [NonSerialized] public string symbol;
        /// <summary>Whether the piece may not castle any more. Only used for kings and rooks.</summary>
        [NonSerialized] public bool hasMoved;

        private const float Scale = 0.8f;
        // Beyond these files and ranks a piece is thrown away in Free Placement.
        private const float ThrowAwayBelow = -3f;
        private const float ThrowAwayAbove = 11f;

        private Renderer pieceRenderer;
        private VRC_Pickup pickup;
        private Rigidbody pieceRigidbody;
        private bool grabbable;
        private bool target;

        #region On and off the board
        /// <summary>Called when the piece comes onto the board or changes sides</summary>
        public void _Setup(bool isWhite)
        {
            if (pickup == null) FindComponents();
            white = isWhite;
            symbol = Notation.GetSymbol(type, isWhite);
            hasMoved = false;
            pieceRigidbody.isKinematic = true;
            _ApplyBoardScale(board.chessManager.boardScale);
            RefreshInteraction();
            RefreshMaterial();
        }

        private void FindComponents()
        {
            pieceRenderer = GetComponent<Renderer>();
            pieceRigidbody = GetComponent<Rigidbody>();
            pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
        }

        public void _Hide()
        {
            gameObject.SetActive(false);
            if (pickup.IsHeld) pickup.Drop();
        }

        /// <summary>Puts the piece on its square.</summary>
        public void _PutBack()
        {
            transform.localPosition = board._GetSquarePosition(x, y);
            transform.localRotation = Quaternion.Euler(0, white ? 0f : 180f, 0);
        }

        /// <summary>Keeps the proportions of the piece while only the width and depth of the board change.</summary>
        public void _ApplyBoardScale(float boardScale)
        {
            transform.localScale = new Vector3(Scale, Scale * boardScale, Scale);
        }
        #endregion

        #region Who can take the piece
        public void _SetGrabbable(bool canBeGrabbed)
        {
            if (grabbable == canBeGrabbed) return;
            grabbable = canBeGrabbed;
            RefreshInteraction();
        }

        /// <summary>Lets the player click this piece to move another one onto its square.</summary>
        public void _SetTarget(bool isTarget)
        {
            if (target == isTarget) return;
            target = isTarget;
            RefreshInteraction();
            RefreshMaterial();
        }

        private void RefreshInteraction()
        {
            bool desktop = board.IsDesktop();
            pickup.pickupable = grabbable && !desktop;
            DisableInteractive = !desktop || !(grabbable || target);
        }

        private void RefreshMaterial()
        {
            pieceRenderer.material = white ? board.whitePieceMaterial : board.blackPieceMaterial;
            // In Free Placement every piece is a target, so the colour would only be noise.
            if (!target || board.chessManager.anarchy) return;
            pieceRenderer.material.SetColor("_Color", white ? new Color(1f, 0.42f, 0.12f, 1f) : new Color(0.85f, 0.12f, 0.04f, 1f));
        }
        #endregion

        #region Moving the piece
        public override void Interact()
        {
            if (target)
            {
                board._ClickSquare(x, y);
                return;
            }
            if (grabbable) board._SelectPiece(this);
        }

        public override void OnPickup()
        {
            // ClientSim sets the speed of a released pickup before OnDrop, which needs a body that can move.
            pieceRigidbody.isKinematic = false;
            IgnoreOtherPieces();
            if (board.chessManager.CanMovePieces()) board._SelectPiece(this);
        }

        /// <summary>Lets the piece in the hand pass through the others.</summary>
        private void IgnoreOtherPieces()
        {
            Collider ownCollider = GetComponent<Collider>();
            foreach (Piece other in board.pieces)
            {
                if (other != this) Physics.IgnoreCollision(ownCollider, other.GetComponent<Collider>());
            }
        }

        public override void OnDrop()
        {
            pieceRigidbody.velocity = Vector3.zero;
            pieceRigidbody.angularVelocity = Vector3.zero;
            pieceRigidbody.isKinematic = true;
            if (!gameObject.activeSelf) return;

            Vector2 square = board._GetSquareAt(transform.position);
            if (board.chessManager.anarchy && (IsFarOff(square.x) || IsFarOff(square.y)))
            {
                board.chessManager._ThrowAway(this);
                return;
            }
            _TryMove(Mathf.RoundToInt(Mathf.Clamp(square.x, 0, 7)), Mathf.RoundToInt(Mathf.Clamp(square.y, 0, 7)));
        }

        private bool IsFarOff(float square)
        {
            return square < ThrowAwayBelow || square > ThrowAwayAbove;
        }

        /// <summary>Moves the piece to the square it was put on, or back if that is not allowed.</summary>
        public void _TryMove(int newX, int newY)
        {
            board._Deselect();
            if (CanMoveTo(newX, newY))
            {
                board.chessManager._Move(this, newX, newY);
                return;
            }
            _PutBack();
            board.chessManager._RefreshUI();
        }

        private bool CanMoveTo(int newX, int newY)
        {
            ChessManager manager = board.chessManager;
            if (!manager.CanMovePieces()) return false;
            if (manager.anarchy) return true;
            // The opponent's turn may have begun meanwhile, or the last move still waits for its promotion.
            return white == manager.currentSide && board.GetPawnAwaitingPromotion() == null &&
                   board.currentRules.CanMoveTo(this, newX, newY, board);
        }
        #endregion
    }
}
