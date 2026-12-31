
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using VRC.SDK3.Components;
using VRC.Udon.Common;

namespace Emychess
{
    /// <summary>
    /// Behaviour for a generic chess piece
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class Piece : UdonSharpBehaviour
    {
        #region Piece state
        /// <summary>
        /// Synced state of the piece, fit in a single byte to improve network usage, do NOT access and set directly
        /// </summary>
        /// <remarks>
        /// first 3 bits represent the x position, next 3 bits the y, 1 bit white, 1 bit hasMoved;
        /// </remarks>
        [UdonSynced]
        private byte _state;
        /// <summary>
        /// X position (3 bits maximum)
        /// </summary>
        public byte x
        {
            get { return (byte)(_state >> 5); }
            set { _state &= 0b00011111; _state |= (byte)(value << 5); }
        }
        /// <summary>
        /// Y position (3 bits maximum)
        /// </summary>
        public byte y
        {
            get { return (byte)((_state & 0b00011100) >> 2); }
            set { _state &= 0b11100011; _state |= (byte)(value << 2); }
        }
        /// <summary>
        /// Whether the piece is white
        /// </summary>
        public bool white
        {
            get { return ((_state & 0b00000010) >> 1) == 1; }
            set { _state &= 0b11111101; _state |= (byte)((value ? 1 : 0) << 1); }
        }
        /// <summary>
        /// Whether the piece has moved once after the start of the game
        /// </summary>
        public bool hasMoved
        {
            get { return (_state & 0b00000001) == 1; }
            set { _state &= 0b11111110; _state |= (byte)(value ? 1 : 0); }
        }

        public void _DebugState()
        {
            Debug.Log("State: " + _state +" Properties "+ x + " " + y + " " + white + " " + hasMoved+" "+type,this);
        }

        #endregion

        private int previousX;
        private int previousY;
        private bool justMoved;


        private Renderer pieceRenderer;
        /// <summary>
        /// The currently legal moves that the piece can make, the DefaultRules behaviour generates them
        /// </summary>
        private Vector2[] legalMoves;
        private VRC_Pickup pickup;
        private Rigidbody pieceRigidbody;
        private bool normallyGrabbable;
        private bool desktopCaptureTarget;
        private bool desktopCaptureHighlighted;
        private bool collisionMatrixInitialized;


        //set by board's inspector script, make sure to generate pools
        [HideInInspector]
        public VRCObjectPool pool;
        [HideInInspector]
        public Board board;
        [HideInInspector]
        public string type;


        public void _UpdateState()
        {
            if (transform.parent != board.pieces_parent) { transform.SetParent(board.pieces_parent); }
            if (pickup == null) { pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup)); }
            if (pieceRigidbody == null) { pieceRigidbody = GetComponent<Rigidbody>(); }
            bool replayAnalysis = board.chessManager.IsReplayAnalysisActive();
            if ((board.chessManager.inProgress && !board.chessManager.IsGameFinished()) || replayAnalysis)
            {
                VRCPlayerApi wp = board.chessManager.GetPlayer(true);
                VRCPlayerApi bp = board.chessManager.GetPlayer(false);
                bool missingPlayers = (wp == null && bp == null);
                bool localPlayerRegistered = board.chessManager.isRegistered(Networking.LocalPlayer) || missingPlayers;
                
                if (board.currentRules.anarchy && localPlayerRegistered)
                {
                    SetGrabbable(true);
                }
                else if (replayAnalysis && localPlayerRegistered && board.chessManager.currentSide == white)
                {
                    SetGrabbable(true);
                }
                else if((Networking.LocalPlayer==board.chessManager.GetPlayer(board.chessManager.currentSide) || missingPlayers) && board.chessManager.currentSide==white)
                {
                    SetGrabbable(true);
                }
                else
                {
                    SetGrabbable(false);
                }
            }
            else
            {
                SetGrabbable(false);
            }

            if (type == "pawn")
            {
                if (Mathf.Abs(previousY - y) == 2) //NOTE, for new joiners this is gonna be incorrect, but it's fine
                {
                    board.PawnThatDidADoublePushLastRound = this;
                }
            }

            //set the correct transform for the piece on the board
            transform.localPosition = new Vector3(-(x + .5f), 0, -(y + .5f));
            transform.localRotation = white ? Quaternion.identity : Quaternion.identity * Quaternion.Euler(0, 180f, 0);
            _ApplyBoardScaleCompensation(board.chessManager.boardScale);
            previousX = x;
            previousY = y;

            if (pieceRenderer == null) { pieceRenderer = GetComponent<Renderer>(); }
            RefreshPieceMaterial();

            board._RegenerateGrid();
            board.chessManager.RefreshPiecePlacerPieceCount();

            if ((board.whiteKing == null || !board.whiteKing.gameObject.activeInHierarchy) && type == "king" && white) { board.whiteKing = this; }
            if ((board.blackKing == null || !board.blackKing.gameObject.activeInHierarchy) && type == "king" && !white) { board.blackKing = this; }

            IgnoreCollisionWithOtherPieces();
        }

        /// <summary>Keeps piece proportions uniform while the board changes only its X/Z footprint.</summary>
        public void _ApplyBoardScaleCompensation(float footprintScale)
        {
            float scale = Mathf.Clamp(footprintScale, 0.01f, 10f);
            transform.localScale = new Vector3(0.8f, 0.8f * scale, 0.8f);
        }

        /// <summary>Applies an authoritative cached position locally without stealing network ownership.</summary>
        public void _ApplyCachedStateLocal(int posx, int posy, bool isWhite, bool moved)
        {
            x = (byte)Mathf.Clamp(posx, 0, 7);
            y = (byte)Mathf.Clamp(posy, 0, 7);
            white = isWhite;
            hasMoved = moved;
            _UpdateState();
        }

        private void IgnoreCollisionWithOtherPieces()
        {
            // IgnoreCollision is symmetric. During pool setup each newly-active
            // piece only needs to register its pairs once; repeating the O(n²)
            // walk on every deserialization is very expensive with many boards.
            if (collisionMatrixInitialized) return;
            Collider myCollider = GetComponent<Collider>();
            if (myCollider == null) return;
            Piece[] pieces = board.GetAllPieces();
            foreach (Piece other in pieces)
            {
                if (other == this) continue;
                Collider otherCollider = other.GetComponent<Collider>();
                if (otherCollider != null)
                {
                    Physics.IgnoreCollision(myCollider, otherCollider, true);
                }
            }
            collisionMatrixInitialized = true;
        }

        public override void OnDeserialization() //TODO late joiners sometimes can't see all pieces, some limit on manual syncing?
        {
            // Replay placement comes from ChessManager's complete FEN snapshot.
            // A late live-piece packet must not overwrite that newer board state.
            if (board != null && board.chessManager != null &&
                board.chessManager.UsesManagerSnapshotDuringReplay())
            {
                board.chessManager.QueueReplaySnapshotRefresh();
                return;
            }

            _UpdateState();
            if (board != null && board.chessManager != null)
                board.chessManager.QueueBoardIntegrityCheck();
        }
        public void _RequestSerialization()
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            RequestSerialization();
        }

        /// <summary>Stops leftover pickup physics and re-snaps this piece to its synced square.</summary>
        public void _StabilizeBoardPosition()
        {
            if (pickup == null) pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
            if (pickup != null && pickup.IsHeld) pickup.Drop();
            if (pieceRigidbody == null) pieceRigidbody = GetComponent<Rigidbody>();
            // Unity rejects velocity writes on kinematic bodies and ClientSim logs
            // one warning per piece for every stabilization pass. Kinematic pieces
            // already have no residual physics velocity to clear.
            if (pieceRigidbody != null && !pieceRigidbody.isKinematic)
            {
                pieceRigidbody.velocity = Vector3.zero;
                pieceRigidbody.angularVelocity = Vector3.zero;
            }
            _UpdateState();
        }
        public void _SetPosition(int posx, int posy)
        {
            if (board != null && board.chessManager != null && board.chessManager.IsReplayAnalysisActive())
            {
                _ApplyCachedStateLocal(posx, posy, white, hasMoved);
                return;
            }

            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            x = (byte)Mathf.Clamp(posx, 0, 7);
            y = (byte)Mathf.Clamp(posy, 0, 7);
            _UpdateState();
            RequestSerialization();
        }
        public void _Setup(int posx, int posy, bool isWhite)
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            x = (byte)Mathf.Clamp(posx, 0, 7);
            y = (byte)Mathf.Clamp(posy, 0, 7);
            white = isWhite;
            hasMoved = false;
            _UpdateState();
            //RequestSerialization();
            SendCustomEventDelayedFrames(nameof(_RequestSerialization), 20); //is this a bug? race condition? I honestly have no clue, but if I don't delay this, it just doesn't sync correctly when spawning a lot of pieces. EVEN FOR LATER JOINERS, HOW????
        }

        /// <summary>
        /// Get the piece value based on the chess piece relative value system
        /// </summary>
        /// <returns></returns>
        public int GetValue()
        {
            if (type == "pawn") return 1;
            if (type == "bishop" || type == "knight") return 3;
            if (type == "rook") return 5;
            if (type == "queen") return 9;
            return 0;
        }

        public void _Capture()
        {
            if (pickup.IsHeld) { pickup.Drop(); }
            bool replayAnalysis = board.chessManager.IsReplayAnalysisActive();
            if (!replayAnalysis) board.chessManager.RecordCapturedPiece(type, white);
            if (replayAnalysis) _ReturnToPoolLocal();
            else _ReturnToPool();
            if (!replayAnalysis) board.chessManager.AddScore(GetValue(), !white);
        }

        /// <summary>Hides this pooled piece locally while replay uses manager FEN as authority.</summary>
        public void _ReturnToPoolLocal()
        {
            if (pickup != null && pickup.IsHeld) pickup.Drop();
            gameObject.SetActive(false);
        }
        /// <summary>
        /// Remove piece from board and return to the VRC object pool
        /// </summary>
        public void _ReturnToPool()
        {
            Networking.SetOwner(Networking.LocalPlayer, pool.gameObject);
            pool.Return(this.gameObject);
        }
        /// <summary>
        /// Get the piece's position as a Vec2 (vec2int is not supported in Udon yet)
        /// </summary>
        /// <returns></returns>
        public Vector2 GetVec()
        {
            return new Vector2(x, y);
        }
        /// <summary>
        /// Play the piece move sound
        /// </summary>
        public void PieceMovedAudio()
        {
            GetComponent<AudioSource>().PlayOneShot(board.pieceMovedClip);
        }
        /// <summary>
        /// Play the piece capture sound
        /// </summary>
        public void PieceCapturedAudio()
        {
            GetComponent<AudioSource>().PlayOneShot(board.pieceCapturedClip);
        }
        public void SetGrabbable(bool grabbable)
        {
            if (pickup == null) pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
            normallyGrabbable = grabbable;
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            bool desktop = localPlayer != null && !localPlayer.IsUserInVR();
            pickup.pickupable = grabbable && !desktop;
            // Desktop uses Interact for click-to-move; VR keeps the original pickup flow.
            DisableInteractive = !desktop || (!grabbable && !desktopCaptureTarget);
        }

        /// <summary>Locally highlights an enemy piece that can be captured by the selected piece.</summary>
        public void SetDesktopCaptureTarget(bool enabled)
        {
            desktopCaptureTarget = enabled;
            // Free Placement needs occupied pieces to receive the destination
            // click, but highlighting every piece would make the board noisy.
            desktopCaptureHighlighted = enabled && (board == null || !board.currentRules.anarchy);
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            bool desktop = localPlayer != null && !localPlayer.IsUserInVR();
            DisableInteractive = !desktop || (!normallyGrabbable && !desktopCaptureTarget);
            RefreshPieceMaterial();
        }

        public bool IsDesktopCaptureTarget()
        {
            return desktopCaptureTarget;
        }

        private void RefreshPieceMaterial()
        {
            if (pieceRenderer == null) pieceRenderer = GetComponent<Renderer>();
            if (pieceRenderer == null || board == null) return;

            pieceRenderer.material = white ? board.whitePieceMaterial : board.blackPieceMaterial;
            if (desktopCaptureHighlighted)
                pieceRenderer.material.SetColor("_Color", white
                    ? new Color(1f, 0.42f, 0.12f, 1f)
                    : new Color(0.85f, 0.12f, 0.04f, 1f));
        }

        //TODO there should be a desktop mode that gets a nicer view of the board and can move with mouse

        /// <summary>
        /// Function to be called when the piece prepared for a move (for example, when it's picked up). Finds all legal moves, stores them in <see cref="legalMoves"/> and shows them on the board with <see cref="Board.SetIndicator(int, int, float)"/>
        /// </summary>
        public void PiecePicked()
        {
            // Promotion preview models reuse piece prefabs but intentionally have
            // no board reference. They must never halt Udon if a ray reaches one.
            if (board == null || board.chessManager == null) return;
            if (!board.chessManager.IsReplayAnalysisActive() &&
                (!board.chessManager.inProgress || board.chessManager.IsGameFinished())) return;
            board._RefreshPositionIndicators();
            if (board.currentRules.anarchy)
            {
                // Every square is valid in Free Placement, so mark only the
                // lifted piece's origin instead of flooding all 64 squares.
                board.SetIndicator(x, y, 4);
                board.ShowDesktopFreePlacementTargets(this);
            }
            else
            {
                VRCPlayerApi localPlayer = Networking.LocalPlayer;
                bool desktop = localPlayer != null && !localPlayer.IsUserInVR();
                if (!desktop) board._AllPiecesUngrabbable();
                legalMoves = board.currentRules.GetAllLegalMoves(this, board);
                foreach (Vector2 legalMove in legalMoves)
                {
                    if (legalMove != board.currentRules.legalMovesIgnoreMarker)
                    {
                        if (legalMove == board.currentRules.legalMovesEndMarker) { break; }
                        board.SetIndicator((int)legalMove.x, (int)legalMove.y, 1);
                    }
                }
                board.ShowDesktopMoveTargets(this, legalMoves);
            }
        }

        /// <summary>Desktop interaction selects this piece without picking it up.</summary>
        public override void Interact()
        {
            if (board == null || board.chessManager == null) return;
            if (!board.chessManager.IsReplayAnalysisActive() &&
                (!board.chessManager.inProgress || board.chessManager.IsGameFinished())) return;
            if (board.TryDesktopCapture(this)) return;
            board.SelectDesktopPiece(this);
        }


        public override void OnPickup() //TODO there should be some system so others can see your picked up piece
        {
            // ClientSim applies release velocity before OnDrop. Keep the body
            // dynamic while held so that operation is valid, then freeze it
            // again when the chess piece snaps to a square.
            if (pieceRigidbody == null) pieceRigidbody = GetComponent<Rigidbody>();
            if (pieceRigidbody != null) pieceRigidbody.isKinematic = false;
            PiecePicked();

        }

        /// <summary>
        /// Function to be called at the end of a move attempt. Will pass <see cref="legalMoves"/> to <see cref="GameRules.DefaultRules.MoveLegalCheck(Piece, int, int, Board, Vector2[])"/> to perform the move
        /// </summary>
        /// <param name="newx"></param>
        /// <param name="newy"></param>
        public void PieceDropped(int newx,int newy)
        {
            board.CancelDesktopMoveSelection();
            bool replayAnalysis = board.chessManager.IsReplayAnalysisActive();
            if (!replayAnalysis && (!board.chessManager.inProgress || board.chessManager.IsGameFinished()))
            {
                _SetPosition(x, y);
                board._RefreshPositionIndicators();
                return;
            }
            if (!board.currentRules.anarchy && !replayAnalysis &&
                white != board.chessManager.currentSide)
            {
                // Reject a stale click/drop if the network turn advanced after
                // this piece was selected or picked up.
                _SetPosition(x, y);
                board.chessManager._RefreshUI();
                board._RefreshPositionIndicators();
                return;
            }
            int oldx = x;
            int oldy = y;
            bool freePlacementSameSquare = board.currentRules.anarchy && oldx == newx && oldy == newy;
            int moveResult = 0;
            bool wasCapture = board.GetPiece(newx, newy) != null || (type == "pawn" && oldx != newx);
            string san = "";
            if (!board.currentRules.anarchy && !replayAnalysis) san = board.chessManager.BuildSan(this, newx, newy, wasCapture);
            if (board.currentRules.anarchy) { moveResult = board.currentRules.Move(this, newx, newy, board); }
            else { moveResult = board.currentRules.MoveLegalCheck(this, newx, newy, board, legalMoves); }

            if (moveResult != 0)
            {
                if (!board.currentRules.anarchy && !replayAnalysis) board.chessManager.PrepareMoveRecord(san, type == "pawn", wasCapture);
                if (freePlacementSameSquare) board.chessManager.ClearPositionIndicators();
                else board.chessManager.RecordLastMove(oldx, oldy, newx, newy);
                if (moveResult == 1)
                {
                    SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(PieceMovedAudio));
                }
                else if (moveResult == 2)
                {
                    SendCustomNetworkEvent(VRC.Udon.Common.Interfaces.NetworkEventTarget.All, nameof(PieceCapturedAudio));
                }

                if (!board.currentRules.anarchy)
                {
                    if (type == "pawn" && (white ? y == 7 : y == 0))
                    {
                        board.chessManager.SnapshotPendingPromotion();
                        board.chessManager.picker.Setup(this);
                    }
                    else
                    {
                        if (replayAnalysis) board.chessManager._EndReplayAnalysisTurn();
                        else board.chessManager.CompleteStandardTurn(white);
                    }
                }

            }
            else
            {
                board.chessManager._RefreshUI();
            }

            board._RefreshPositionIndicators();
        }

        public override void OnDrop() //TODO when dropping piece it could animate into place
        {
            if (pieceRigidbody == null) pieceRigidbody = GetComponent<Rigidbody>();
            if (pieceRigidbody != null)
            {
                pieceRigidbody.velocity = Vector3.zero;
                pieceRigidbody.angularVelocity = Vector3.zero;
                pieceRigidbody.isKinematic = true;
            }
            if (this.gameObject.activeSelf)
            {
                float movex = transform.localPosition.x * -1f - .5f;
                float movey = transform.localPosition.z * -1f - .5f;
                if (board.currentRules.anarchy) //TODO maybe have pieces turn red when they reach deletion distance, to make it clearer
                {
                    if (movex<-3||movex>11||movey<-3||movey>11){
                        _Capture();
                        return;
                    }
                }
                int newx = Mathf.RoundToInt(Mathf.Clamp(movex, 0, 7));
                int newy = Mathf.RoundToInt(Mathf.Clamp(movey, 0, 7));
                PieceDropped(newx, newy);
                
            }

        }

    }

}
