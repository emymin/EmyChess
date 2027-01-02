using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using System;
using Emychess.Interactions;
using Emychess.Misc;

namespace Emychess
{
    /// <summary>
    /// The chess board: which piece stands where, the marks on the squares and clicking them on desktop
    /// </summary>
    /// <remarks>
    /// Nothing here is synced. <see cref="ChessManager"/> sends the position as a FEN, and every player
    /// sets up their own pieces from it with <see cref="_SetUpPosition"/>.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class Board : UdonSharpBehaviour
    {
        [Tooltip("One object for each type of piece, named after it. Its children are all pieces of that type.")]
        public Transform[] pieceSets;
        public Material whitePieceMaterial;
        public Material blackPieceMaterial;
        public AudioClip pieceMovedClip;
        public AudioClip pieceCapturedClip;
        [Tooltip("The click for everything that has no sound of its own, such as lifting a piece. Only the player who does it hears it.")]
        public AudioSource clickSound;
        public Renderer board_renderer;
        public GameRules.DefaultRules currentRules;
        public ChessManager chessManager;

        /// <summary>The piece on each square: a1, a2 ... a8, b1 ... h8. Null for an empty square.</summary>
        [NonSerialized] public Piece[] grid;
        /// <summary>The pieces that are on the board.</summary>
        [NonSerialized] public Piece[] pieces;
        [NonSerialized] public Piece whiteKing;
        [NonSerialized] public Piece blackKing;
        /// <summary>The pawn that made a double step in the last move, which can be taken en passant.</summary>
        [NonSerialized] public Piece PawnThatDidADoublePushLastRound;
        /// <summary>The same as <see cref="grid"/> as a text, see <see cref="Notation.ExpandPlacement"/>.</summary>
        private string placement = Notation.EmptyPlacement;

        // What Board.shader draws on each square: one of these marks, plus the highlight of the last move and a picked up piece.
        private const float IndicatorMove = 1f;
        private const float IndicatorCheck = 2f;
        private const float IndicatorCapture = 3f;
        private const float IndicatorHighlighted = 10f;

        // For the inspector only, which fills the sets
        [HideInInspector]
        public GameObject[] piecePrefabs;
        [HideInInspector]
        public int[] pieceAmounts;

        [Header("Desktop click-to-move")]
        [Tooltip("One local interaction target per square, in the order of the grid.")]
        [HideInInspector]
        public LegalMoveTarget[] legalMoveTargets;
        private bool targetsShown;

        // What the local player picked up in VR or clicked on desktop: a piece, or a spare one beside the board.
        private Piece selectedPiece;
        private Vector2[] selectedMoves;
        private PiecePlacer selectedPlacer;

        /// <summary>Called by <see cref="ChessManager"/> before it uses the board, because scripts start in any order.</summary>
        public void _Initialize()
        {
            grid = new Piece[64];
            pieces = new Piece[0];
        }

        #region Squares and pieces
        public int GridToIndex(int x, int y)
        {
            return x * 8 + y;
        }

        public bool isValidCoordinate(int x, int y)
        {
            return x >= 0 && x <= 7 && y >= 0 && y <= 7;
        }

        /// <summary>The piece on a square. Null if it is empty or off the board.</summary>
        public Piece GetPiece(int x, int y)
        {
            return isValidCoordinate(x, y) ? grid[x * 8 + y] : null;
        }

        /// <summary>The pawn standing on its last rank while its owner chooses a promotion, null if none</summary>
        public Piece GetPawnAwaitingPromotion()
        {
            foreach (Piece piece in pieces)
            {
                if (piece.type == "pawn" && (piece.y == 0 || piece.y == 7)) return piece;
            }
            return null;
        }

        /// <summary>The square below a point in the world, as file and rank that are not rounded yet.</summary>
        public Vector2 _GetSquareAt(Vector3 position)
        {
            Vector3 local = pieceSets[0].InverseTransformPoint(position);
            return new Vector2(-local.x - .5f, -local.z - .5f);
        }

        /// <summary>Where a square is, in the space of the pieces.</summary>
        public Vector3 _GetSquarePosition(float x, float y)
        {
            return new Vector3(-(x + .5f), 0f, -(y + .5f));
        }

        private Transform GetSet(string type)
        {
            foreach (Transform set in pieceSets)
            {
                if (set.name == type) return set;
            }
            return null;
        }

        private GameObject FindUnusedPiece(string type)
        {
            foreach (Transform piece in GetSet(type))
            {
                if (!piece.gameObject.activeSelf) return piece.gameObject;
            }
            return null;
        }

        /// <summary>Whether another piece of a type can be put on the board</summary>
        public bool HasUnusedPiece(string type)
        {
            return FindUnusedPiece(type) != null;
        }

        /// <summary>Takes an unused piece and puts it on a square.</summary>
        /// <returns>Null if there is none left</returns>
        public Piece _SpawnPiece(int x, int y, bool white, string type)
        {
            GameObject unused = FindUnusedPiece(type);
            if (unused == null) return null;
            unused.SetActive(true);
            Piece piece = unused.GetComponent<Piece>();
            piece._Setup(white);
            AddToPieces(piece);
            _MovePiece(piece, x, y);
            if (type == "king") FindKings();
            return piece;
        }

        /// <summary>Takes a piece off the board.</summary>
        public void _RemovePiece(Piece piece)
        {
            if (piece == selectedPiece) _Deselect();
            LeaveSquare(piece);
            RemoveFromPieces(piece);
            piece._Hide();
            if (piece.type == "king") FindKings();
        }

        public void _MovePiece(Piece piece, int x, int y)
        {
            LeaveSquare(piece);
            piece.x = x;
            piece.y = y;
            SetSquare(x, y, piece, piece.symbol);
            piece._PutBack();
        }

        /// <summary>Another piece can have taken the square already, for example the king when castling in Chess 960.</summary>
        private void LeaveSquare(Piece piece)
        {
            if (GetPiece(piece.x, piece.y) == piece) SetSquare(piece.x, piece.y, null, Notation.EmptySquare);
        }

        private void SetSquare(int x, int y, Piece piece, string symbol)
        {
            grid[x * 8 + y] = piece;
            placement = Notation.ReplaceSquare(placement, Notation.GetPlacementIndex(x, y), symbol);
        }

        private void AddToPieces(Piece piece)
        {
            Piece[] longer = new Piece[pieces.Length + 1];
            Array.Copy(pieces, longer, pieces.Length);
            longer[pieces.Length] = piece;
            pieces = longer;
        }

        private void RemoveFromPieces(Piece piece)
        {
            int last = pieces.Length - 1;
            Piece[] shorter = new Piece[last];
            Array.Copy(pieces, shorter, last);
            for (int i = 0; i < last; i++)
            {
                if (shorter[i] == piece) shorter[i] = pieces[last];
            }
            pieces = shorter;
        }

        private void FindKings()
        {
            whiteKing = FindPiece("K");
            blackKing = FindPiece("k");
        }

        private Piece FindPiece(string symbol)
        {
            foreach (Piece piece in pieces)
            {
                if (piece.symbol == symbol) return piece;
            }
            return null;
        }

        /// <summary>Replaces a pawn on its last rank.</summary>
        /// <returns>False if there is no piece of this type left</returns>
        public bool _Promote(Piece pawn, string type)
        {
            if (_SpawnPiece(pawn.x, pawn.y, pawn.white, type) == null) return false;
            _RemovePiece(pawn);
            return true;
        }
        #endregion

        #region Setting up positions
        public void _ClearBoard()
        {
            _SetUpPosition(Notation.EmptyBoard);
        }

        /// <summary>Puts the pieces where the next game begins.</summary>
        public void _ResetBoard()
        {
            _SetUpPosition(currentRules.GetStartPosition(chessManager.startRank));
        }

        /// <summary>Sets up the position of a FEN for the local player.</summary>
        public void _SetUpPosition(string fen)
        {
            _Deselect();
            Arrange(Notation.ExpandPlacement(fen));
            string[] fields = fen.Split(' ');
            ApplyCastlingRights(fields[2]);
            string enPassant = fields[3];
            PawnThatDidADoublePushLastRound = enPassant == "-" ? null : GetPiece(enPassant[0] - 'a', enPassant[1] == '3' ? 3 : 4);
        }

        /// <summary>
        /// Changes only the squares that are different, and puts the pieces from there to use again.
        /// That is much less work than taking all pieces off and setting up 32 new ones.
        /// </summary>
        private void Arrange(string wanted)
        {
            string changed = Notation.GetChangedSquares(placement, wanted);
            if (changed == "") return;

            Piece[] spares = new Piece[changed.Length / 2];
            for (int i = 0; i < spares.Length; i++)
            {
                int square = Notation.GetChangedIndex(changed, i * 2);
                spares[i] = GetPiece(Notation.GetPlacementFile(square), Notation.GetPlacementRank(square));
            }
            for (int i = 0; i < spares.Length; i++)
                FillSquare(Notation.GetChangedIndex(changed, i * 2), changed.Substring(i * 2 + 1, 1), spares);
            foreach (Piece spare in spares)
            {
                if (spare != null) _RemovePiece(spare);
            }
            FindKings();
        }

        private void FillSquare(int square, string symbol, Piece[] spares)
        {
            if (symbol == Notation.EmptySquare) return;
            int x = Notation.GetPlacementFile(square);
            int y = Notation.GetPlacementRank(square);
            string letter = symbol.ToUpper();
            string type = Notation.GetPieceType(letter);
            bool white = letter == symbol;
            Piece piece = TakeSpare(spares, symbol, type);
            if (piece == null)
            {
                _SpawnPiece(x, y, white, type);
                return;
            }
            LeaveSquare(piece);
            if (piece.white != white) piece._Setup(white);
            _MovePiece(piece, x, y);
        }

        /// <summary>A piece of this type that is free, if possible one with the same colour.</summary>
        private Piece TakeSpare(Piece[] spares, string symbol, string type)
        {
            int found = -1;
            for (int i = 0; i < spares.Length; i++)
            {
                if (spares[i] == null || spares[i].type != type) continue;
                found = i;
                if (spares[i].symbol == symbol) break;
            }
            if (found < 0) return null;
            Piece piece = spares[found];
            spares[found] = null;
            return piece;
        }

        /// <summary>Kings and rooks count as moved, unless the castling field of a FEN names them.</summary>
        private void ApplyCastlingRights(string castling)
        {
            foreach (Piece piece in pieces) piece.hasMoved = true;
            AllowCastling(whiteKing, castling);
            AllowCastling(blackKing, castling);
        }

        private void AllowCastling(Piece king, string castling)
        {
            if (castling == "-" || king == null || king.y != (king.white ? 0 : 7)) return;
            for (int side = -1; side <= 1; side += 2)
            {
                Piece rook = FindCastlingRook(king, side, castling);
                if (rook == null) continue;
                rook.hasMoved = false;
                king.hasMoved = false;
            }
        }

        private Piece FindCastlingRook(Piece king, int side, string castling)
        {
            for (int x = king.x + side; x >= 0 && x <= 7; x += side)
            {
                Piece rook = GetPiece(x, king.y);
                if (rook == null || rook.type != "rook" || rook.white != king.white) continue;
                if (castling.Contains(GetRookFileLetter(rook)) ||
                    (IsOutermostRook(rook, side) && castling.Contains(GetCastlingSideLetter(side, king.white)))) return rook;
            }
            return null;
        }
        #endregion

        #region FEN
        /// <summary>The placement field of a FEN.</summary>
        public string GetPiecePlacement()
        {
            return Notation.ShortenPlacement(placement);
        }

        public string GetFENString(bool whiteToMove, int halfmoveClock, int fullmoveNumber)
        {
            string castling = GetCastlingLetter(whiteKing, 1) + GetCastlingLetter(whiteKing, -1) +
                              GetCastlingLetter(blackKing, 1) + GetCastlingLetter(blackKing, -1);
            if (castling == "") castling = "-";

            Piece pawn = PawnThatDidADoublePushLastRound;
            string enPassant = CanBeCapturedEnPassant(pawn) ? Notation.GetSquareName(pawn.x, pawn.white ? 2 : 5) : "-";
            return GetPiecePlacement() + (whiteToMove ? " w " : " b ") + castling + " " + enPassant + " " + halfmoveClock + " " + fullmoveNumber;
        }

        /// <summary>
        /// One side's letter for the FEN castling field (X-FEN): K or Q, or the rook's
        /// file if another rook stands further out. Only Chess 960 can need the file.
        /// </summary>
        private string GetCastlingLetter(Piece king, int side)
        {
            Piece rook = currentRules.GetCastlingRook(king, side, this);
            if (rook == null) return "";
            return IsOutermostRook(rook, side) ? GetCastlingSideLetter(side, king.white) : GetRookFileLetter(rook);
        }

        private string GetCastlingSideLetter(int side, bool white)
        {
            string letter = side > 0 ? "k" : "q";
            return white ? letter.ToUpper() : letter;
        }

        private string GetRookFileLetter(Piece rook)
        {
            string letter = Notation.GetFileLetter(rook.x);
            return rook.white ? letter.ToUpper() : letter;
        }

        private bool IsOutermostRook(Piece rook, int side)
        {
            for (int x = rook.x + side; x >= 0 && x <= 7; x += side)
            {
                Piece other = GetPiece(x, rook.y);
                if (other != null && other.symbol == rook.symbol) return false;
            }
            return true;
        }

        /// <summary>
        /// Positions only count as different for repetition when an en passant capture
        /// is really possible (FIDE 9.2.3), so the FEN names the square only then.
        /// </summary>
        private bool CanBeCapturedEnPassant(Piece pawn)
        {
            if (pawn == null || GetPiece(pawn.x, pawn.y) != pawn) return false;
            int behind = pawn.y + (pawn.white ? -1 : 1);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece capturer = GetPiece(pawn.x + side, pawn.y);
                if (capturer != null && capturer.type == "pawn" && capturer.white != pawn.white &&
                    currentRules.CanMoveTo(capturer, pawn.x, behind, this)) return true;
            }
            return false;
        }
        #endregion

        #region Check and game over
        public bool IsInCheck(bool white)
        {
            Piece king = white ? whiteKing : blackKing;
            return king != null && currentRules.IsSquareAttacked(king.x, king.y, grid, white);
        }

        /// <summary>Whether the position ends the game</summary>
        /// <param name="white">The side to move</param>
        /// <returns>One of the results in <see cref="GameOverMessage"/></returns>
        public int _CheckIfGameOver(bool white, bool isKingInCheck)
        {
            // Neither side can ever give checkmate, so the game is drawn at once.
            if (currentRules.HasInsufficientMaterial(true, this) && currentRules.HasInsufficientMaterial(false, this))
                return GameOverMessage.InsufficientMaterial;
            foreach (Piece piece in pieces)
            {
                if (piece.white == white && currentRules.GetAllLegalMoves(piece, this).Length > 0) return GameOverMessage.NotOver;
            }
            return isKingInCheck ? GameOverMessage.Checkmate : GameOverMessage.Stalemate;
        }
        #endregion

        #region Marks on the squares
        /// <summary>Marks the last move, check and what the selected piece can do.</summary>
        public void _RefreshIndicators()
        {
            float[] indicators = new float[64];
            bool hasPosition = chessManager.inProgress || chessManager.replayPlyCount > 0;
            if (hasPosition) MarkLastMove(indicators);
            MarkCheck(indicators, hasPosition && !chessManager.anarchy);
            if (selectedPiece != null) MarkSelection(indicators);
            board_renderer.material.SetFloatArray("_Indicators", indicators);
        }

        private void MarkLastMove(float[] indicators)
        {
            if (!chessManager.hasLastMove) return;
            indicators[chessManager.lastMoveFrom] = IndicatorHighlighted;
            indicators[chessManager.lastMoveTo] = IndicatorHighlighted;
        }

        /// <summary>Marks a king in check, with a line from each piece that gives it.</summary>
        private void MarkCheck(float[] indicators, bool enabled)
        {
            Piece king = chessManager.currentSide ? whiteKing : blackKing;
            bool inCheck = enabled && IsInCheck(chessManager.currentSide);
            Material boardMaterial = board_renderer.material;
            boardMaterial.SetFloat("_HasPrimaryCheckRoute", inCheck ? 1f : 0f);
            boardMaterial.SetFloat("_HasSecondaryCheckRoute", 0f);
            if (!inCheck) return;

            indicators[GridToIndex(king.x, king.y)] = IndicatorCheck;
            Piece[] attackers = currentRules.GetAttackers(king.x, king.y, grid, king.white);
            boardMaterial.SetVector("_CheckRouteTo", new Vector4(king.x, king.y, 0f, 0f));
            boardMaterial.SetVector("_PrimaryCheckRouteFrom", new Vector4(attackers[0].x, attackers[0].y, 0f, 0f));
            if (attackers[1] == null) return;
            boardMaterial.SetFloat("_HasSecondaryCheckRoute", 1f);
            boardMaterial.SetVector("_SecondaryCheckRouteFrom", new Vector4(attackers[1].x, attackers[1].y, 0f, 0f));
        }

        private void MarkSelection(float[] indicators)
        {
            int origin = GridToIndex(selectedPiece.x, selectedPiece.y);
            if (indicators[origin] < IndicatorHighlighted) indicators[origin] += IndicatorHighlighted;
            foreach (Vector2 move in selectedMoves)
            {
                int square = GridToIndex((int)move.x, (int)move.y);
                indicators[square] += grid[square] == null ? IndicatorMove : IndicatorCapture;
            }
        }
        #endregion

        #region Picking up pieces
        public bool IsDesktop()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            return localPlayer != null && !localPlayer.IsUserInVR();
        }

        /// <summary>Lets the local player take the pieces of these sides, and no others.</summary>
        public void _SetGrabbable(bool whitePieces, bool blackPieces)
        {
            // In VR nothing else can be taken until the piece in the hand is put down. Without turns it can.
            bool handsFree = selectedPiece == null || chessManager.anarchy || IsDesktop();
            foreach (Piece piece in pieces) piece._SetGrabbable(handsFree && (piece.white ? whitePieces : blackPieces));
        }

        /// <summary>Shows where a grabbed or clicked piece can go. In Free Placement it can go everywhere, so nothing is marked.</summary>
        public void _SelectPiece(Piece piece)
        {
            clickSound.Play();
            _Deselect();
            selectedPiece = piece;
            selectedMoves = chessManager.anarchy ? new Vector2[0] : currentRules.GetAllLegalMoves(piece, this);
            _RefreshIndicators();
            if (IsDesktop())
            {
                ShowTargets();
                return;
            }
            if (!chessManager.anarchy) _SetGrabbable(false, false);
        }

        /// <summary>Selects a spare piece in a graveyard: the next clicked square gets a new piece. Clicking it again lets go of it.</summary>
        public void _SelectPlacer(PiecePlacer placer)
        {
            clickSound.Play();
            bool letGo = selectedPlacer == placer;
            _Deselect();
            _RefreshIndicators();
            if (letGo) return;
            selectedPlacer = placer;
            placer._Lift();
            ShowTargets();
        }

        /// <summary>Lets go of the piece or spare piece that was selected.</summary>
        public void _Deselect()
        {
            if (selectedPlacer != null) selectedPlacer._PutBack();
            selectedPiece = null;
            selectedPlacer = null;
            if (!targetsShown) return;
            targetsShown = false;
            foreach (LegalMoveTarget target in legalMoveTargets) target.gameObject.SetActive(false);
            foreach (Piece piece in pieces) piece._SetTarget(false);
        }

        /// <summary>Lets the player click the squares where the selected piece can go.</summary>
        private void ShowTargets()
        {
            targetsShown = true;
            if (!chessManager.anarchy)
            {
                foreach (Vector2 move in selectedMoves) ShowTarget(GridToIndex((int)move.x, (int)move.y));
                return;
            }
            for (int i = 0; i < grid.Length; i++) ShowTarget(i);
        }

        /// <summary>A piece that stands on the square receives the click itself: one to capture, or in Chess 960 the rook to castle with.</summary>
        private void ShowTarget(int index)
        {
            legalMoveTargets[index].gameObject.SetActive(true);
            Piece occupant = grid[index];
            if (occupant != null && occupant != selectedPiece) occupant._SetTarget(true);
        }

        /// <summary>Moves the selected piece or puts down a new one when a marked square is clicked.</summary>
        public void _ClickSquare(int x, int y)
        {
            Piece piece = selectedPiece;
            PiecePlacer placer = selectedPlacer;
            _Deselect();
            if (placer != null) placer._Place(x, y);
            if (piece != null) piece._TryMove(x, y);
        }
        #endregion
    }
}
