
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using VRC.SDK3;
using UnityEngine.UI;
using JetBrains.Annotations;

namespace Emychess.Interactions
{
    /// <summary>
    /// Behaviour that lets registered users spawn pieces in Free Placement mode.
    /// In VR the spare piece is grabbed and dropped on a square; on desktop it is clicked, then the square is clicked.
    /// </summary>
    public class PiecePlacer : UdonSharpBehaviour
    {
        public Board board;
        public bool white;
        [HideInInspector]
        public string currentType;
        [HideInInspector]
        public VRC_Pickup pickup;
        [Tooltip("The parent that holds the pieces that are part of the PiecePlacer interface")]
        public Transform pieceMeshParent;
        public Text availableText;
        public Text pieceCount;

        private string[] types = { "pawn", "knight", "rook", "bishop", "queen", "king" };
        //TODO should index be [UdonSynced] to sync the interface for everyone?
        private byte index = 0;

        public void _Setup()
        {
            index = 0;
            currentType = types[index];
            _Refresh();
        }

        public void SetEnabled(bool enabled)
        {
            if (pickup == null) { pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup)); }
            bool desktop = Networking.LocalPlayer != null && !Networking.LocalPlayer.IsUserInVR();
            pickup.pickupable = enabled && !desktop;
            DisableInteractive = !enabled || !desktop;
            if (pieceMeshParent != null) pieceMeshParent.gameObject.SetActive(enabled);
        }
        [PublicAPI] public void _NextType()
        {
            index = (byte)((index + 1) % types.Length);
            currentType = types[index];
            _Refresh();
        }
        [PublicAPI] public void _PreviousType()
        {
            index = (byte)(((index - 1) + types.Length) % types.Length);
            currentType = types[index];
            _Refresh();
        }
        public void _Refresh()
        {
            if (currentType == "" || currentType == null) { _Setup();return; }
            pieceMeshParent.localScale = Vector3.one;
            pieceMeshParent.rotation = board.pieces_parent.rotation;
            foreach(Transform child in pieceMeshParent)
            {
                // Imported FBX children carry their own transform. Normalize each
                // mesh exactly like a live Piece instead of scaling the FBX root.
                child.localPosition = Vector3.zero;
                child.localRotation = Quaternion.identity;
                child.localScale = Vector3.one * 0.8f;
                child.gameObject.SetActive(child.name == currentType);
            }
            availableText.text = "Available " + currentType + "s";
            pieceCount.text = board.GetPiecesAvailableCount(currentType).ToString();
        }
        public override void Interact()
        {
            board.SelectDesktopPlacer(this);
        }
        public override void OnDrop()
        {
            Vector3 pos = board.pieces_parent.InverseTransformPoint(transform.position); //TODO board should have methods to get coordinates from position and vice versa, also for Piece placement
            // Pieces use -(coordinate + .5) as their square centre. Convert back
            // using the same centred coordinate system; integer casts truncate
            // toward zero and shifted every negative board coordinate by one.
            int x = Mathf.RoundToInt(-pos.x - .5f);
            int y = Mathf.RoundToInt(-pos.z - .5f);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            Place(x, y);
        }
        /// <summary>Puts a new piece of the chosen type on a square, replacing the piece that stands there.</summary>
        public void Place(int x, int y)
        {
            if (board.currentRules.anarchy && board.GetPiecesAvailableCount(currentType) > 0 && board.isValidCoordinate(x, y))
            {
                Piece captured = board.GetPiece(x, y);
                Piece spawned = board._SpawnPiece(x, y, white, currentType);
                if (spawned != null)
                {
                    // Free Placement replaces a piece; it is not a chess capture,
                    // so do not add material score or graveyard entries.
                    if (captured != null) captured._ReturnToPool();
                    board.chessManager.PublishFreePlacement();
                    spawned.SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(spawned.PieceMovedAudio));
                }
            }
            _Refresh();
        }
        public void OnEnable()
        {
            _Setup();
        }
    }

}
