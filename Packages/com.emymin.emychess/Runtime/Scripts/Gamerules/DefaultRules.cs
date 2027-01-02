using UdonSharp;
using UnityEngine;
using System;

namespace Emychess.GameRules
{
    /// <summary>
    /// The rules of standard chess and Chess 960
    /// </summary>
    /// <remarks>
    /// A position is passed around as a grid of 64 pieces, see <see cref="Board.grid"/>.
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class DefaultRules : UdonSharpBehaviour
    {
        private const int StraightDirections = 4;
        private const int Directions = 8;
        // The steps to the eight neighbours of a square, the straight ones first.
        private int[] stepsX = { -1, 1, 0, 0, -1, -1, 1, 1 };
        private int[] stepsY = { 0, 0, -1, 1, 1, -1, 1, -1 };
        private int[] knightStepsX = { -2, -2, 2, 2, -1, 1, -1, 1 };
        private int[] knightStepsY = { -1, 1, -1, 1, -2, -2, 2, 2 };

        // The list of moves that is being put together. Udon has no lists, so it is an array and a counter.
        private const int MaximumMoves = 32;
        private Vector2[] moves = new Vector2[MaximumMoves];
        private int moveCount;
        // Moves are tried on this copy of the board.
        private Piece[] testGrid;

        #region Finding moves
        /// <summary>
        /// Every square a piece may move to, including castling and en passant
        /// </summary>
        public Vector2[] GetAllLegalMoves(Piece piece, Board board)
        {
            FindMoves(piece, board);
            RemoveMovesIntoCheck(piece, board);
            if (piece.type == "king") AddCastling(piece, board);

            Vector2[] legalMoves = new Vector2[moveCount];
            Array.Copy(moves, legalMoves, moveCount);
            return legalMoves;
        }

        /// <summary>Whether one move is legal. Much less work than finding all moves of the piece.</summary>
        public bool CanMoveTo(Piece piece, int x, int y, Board board)
        {
            Piece castlingRook = GetCastlingRookForMove(piece, x, y, board);
            if (castlingRook != null) return CanCastle(piece, castlingRook, castlingRook.x > piece.x ? 1 : -1, board);

            FindMoves(piece, board);
            if (!HasFoundMove(x, y)) return false;
            Piece king = piece.white ? board.whiteKing : board.blackKing;
            return king == null || !IsInCheckAfter(piece, x, y, king, board);
        }

        private bool HasFoundMove(int x, int y)
        {
            Vector2 wanted = new Vector2(x, y);
            for (int i = 0; i < moveCount; i++)
            {
                if (moves[i] == wanted) return true;
            }
            return false;
        }

        /// <summary>Collects what a piece can do apart from castling, no matter if its own king is in check afterwards.</summary>
        private void FindMoves(Piece piece, Board board)
        {
            moveCount = 0;
            switch (piece.type)
            {
                case "pawn": AddPawnMoves(piece, board); break;
                case "knight": AddSteps(piece, knightStepsX, knightStepsY, board.grid); break;
                case "bishop": AddSlides(piece, StraightDirections, Directions, board.grid); break;
                case "rook": AddSlides(piece, 0, StraightDirections, board.grid); break;
                case "queen": AddSlides(piece, 0, Directions, board.grid); break;
                case "king": AddSteps(piece, stepsX, stepsY, board.grid); break;
            }
        }

        /// <summary>
        /// Adds a square, unless it is off the board or an own piece stands there.
        /// </summary>
        /// <returns>Whether the square is empty, so that a piece can slide on</returns>
        private bool AddMove(int x, int y, bool white, Piece[] grid)
        {
            if (x < 0 || x > 7 || y < 0 || y > 7) return false;
            Piece occupant = grid[x * 8 + y];
            if (occupant != null && occupant.white == white) return false;

            moves[moveCount] = new Vector2(x, y);
            moveCount++;
            return occupant == null;
        }

        private void AddSteps(Piece piece, int[] byX, int[] byY, Piece[] grid)
        {
            for (int i = 0; i < Directions; i++) AddMove(piece.x + byX[i], piece.y + byY[i], piece.white, grid);
        }

        private void AddSlides(Piece piece, int firstDirection, int endDirection, Piece[] grid)
        {
            bool white = piece.white;
            for (int i = firstDirection; i < endDirection; i++)
            {
                int x = piece.x + stepsX[i];
                int y = piece.y + stepsY[i];
                while (AddMove(x, y, white, grid))
                {
                    x += stepsX[i];
                    y += stepsY[i];
                }
            }
        }

        private void AddPawnMoves(Piece pawn, Board board)
        {
            int x = pawn.x;
            int y = pawn.y;
            bool white = pawn.white;
            int ahead = y + (white ? 1 : -1);
            if (!board.isValidCoordinate(x, ahead)) return; // it waits for its promotion

            bool free = board.GetPiece(x, ahead) == null;
            if (free) AddMove(x, ahead, white, board.grid);
            if (free && y == (white ? 1 : 6) && board.GetPiece(x, ahead * 2 - y) == null) AddMove(x, ahead * 2 - y, white, board.grid);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece target = board.GetPiece(x + side, ahead);
                if (target == null) target = GetPawnToTakeEnPassant(x + side, y, board);
                if (target != null && target.white != white) AddMove(x + side, ahead, white, board.grid);
            }
        }

        /// <summary>The pawn on a square if it just made its double step, otherwise null.</summary>
        private Piece GetPawnToTakeEnPassant(int x, int y, Board board)
        {
            Piece neighbour = board.GetPiece(x, y);
            return neighbour == board.PawnThatDidADoublePushLastRound ? neighbour : null;
        }

        private void RemoveMovesIntoCheck(Piece piece, Board board)
        {
            Piece king = piece.white ? board.whiteKing : board.blackKing;
            if (king == null || (piece != king && !CanExposeKing(piece, king, board))) return;

            int found = moveCount;
            moveCount = 0;
            for (int i = 0; i < found; i++)
            {
                if (IsInCheckAfter(piece, (int)moves[i].x, (int)moves[i].y, king, board)) continue;
                moves[moveCount] = moves[i];
                moveCount++;
            }
        }

        /// <summary>
        /// Whether a move of this piece can leave its king in check. If the king is safe without the piece, it is safe
        /// wherever the piece goes, which spares testing every move. En passant also empties a second square.
        /// </summary>
        private bool CanExposeKing(Piece piece, Piece king, Board board)
        {
            if (piece.type == "pawn" && board.PawnThatDidADoublePushLastRound != null) return true;
            CopyToTestGrid(board);
            SetTestPiece(piece.x, piece.y, null);
            return IsSquareAttacked(king.x, king.y, testGrid, king.white);
        }

        private bool IsInCheckAfter(Piece piece, int x, int y, Piece king, Board board)
        {
            CopyToTestGrid(board);
            if (IsEnPassant(piece, x, y, board)) SetTestPiece(x, piece.y, null);
            SetTestPiece(piece.x, piece.y, null);
            SetTestPiece(x, y, piece);
            return piece == king
                ? IsSquareAttacked(x, y, testGrid, king.white)
                : IsSquareAttacked(king.x, king.y, testGrid, king.white);
        }

        private void SetTestPiece(int x, int y, Piece piece)
        {
            testGrid[x * 8 + y] = piece;
        }

        private void CopyToTestGrid(Board board)
        {
            if (testGrid == null) testGrid = new Piece[64];
            Array.Copy(board.grid, testGrid, testGrid.Length);
        }

        /// <summary>Only en passant takes a pawn to an empty square of another file.</summary>
        private bool IsEnPassant(Piece piece, int x, int y, Board board)
        {
            return piece.type == "pawn" && piece.x != x && board.GetPiece(x, y) == null;
        }
        #endregion

        #region Attacks
        /// <summary>
        /// Whether the opponent attacks a square. Looks outwards from the square, because that is much less
        /// work than asking each of the opponent's pieces.
        /// </summary>
        /// <param name="white">The side that would be attacked</param>
        public bool IsSquareAttacked(int x, int y, Piece[] grid, bool white)
        {
            for (int i = 0; i < Directions; i++)
            {
                if (GetAttackerAlong(i, x, y, grid, white) != null || GetAttackingKnight(i, x, y, grid, white) != null) return true;
            }
            return false;
        }

        /// <summary>The pieces that attack a square, null where there is none. More than two can never give check at once.</summary>
        public Piece[] GetAttackers(int x, int y, Piece[] grid, bool white)
        {
            Piece[] attackers = new Piece[2];
            int count = 0;
            for (int i = 0; i < Directions * 2 && count < attackers.Length; i++)
            {
                attackers[count] = i < Directions
                    ? GetAttackerAlong(i, x, y, grid, white)
                    : GetAttackingKnight(i - Directions, x, y, grid, white);
                if (attackers[count] != null) count++;
            }
            return attackers;
        }

        private Piece GetAttackingKnight(int direction, int x, int y, Piece[] grid, bool white)
        {
            int fromX = x + knightStepsX[direction];
            int fromY = y + knightStepsY[direction];
            if (fromX < 0 || fromX > 7 || fromY < 0 || fromY > 7) return null;
            Piece piece = grid[fromX * 8 + fromY];
            return piece != null && piece.type == "knight" && piece.white != white ? piece : null;
        }

        /// <summary>The first piece in a direction if it attacks back along it, otherwise null.</summary>
        private Piece GetAttackerAlong(int direction, int x, int y, Piece[] grid, bool white)
        {
            int stepX = stepsX[direction];
            int stepY = stepsY[direction];
            int step = stepX * 8 + stepY;
            int square = x * 8 + y;
            int distanceToEdge = Mathf.Min(GetDistanceToEdge(x, stepX), GetDistanceToEdge(y, stepY));
            for (int distance = 1; distance <= distanceToEdge; distance++)
            {
                square += step;
                Piece piece = grid[square];
                if (piece == null) continue;
                return piece.white != white && ReachesAlong(piece, direction, distance) ? piece : null;
            }
            return null;
        }

        private int GetDistanceToEdge(int position, int step)
        {
            if (step == 0) return 7;
            return step > 0 ? 7 - position : position;
        }

        private bool ReachesAlong(Piece piece, int direction, int distance)
        {
            switch (piece.type)
            {
                case "queen": return true;
                case "rook": return direction < StraightDirections;
                case "bishop": return direction >= StraightDirections;
                case "king": return distance == 1;
                // A pawn takes diagonally forwards, so a white one stands below the square.
                case "pawn": return distance == 1 && direction >= StraightDirections && stepsY[direction] == (piece.white ? -1 : 1);
                default: return false;
            }
        }
        #endregion

        #region Castling
        /// <summary>
        /// File the king lands on when castling: c on the queen's side (-1), g on the king's side (1).
        /// The same in standard chess and Chess 960, like <see cref="GetCastledRookFile(int)"/>.
        /// </summary>
        private int GetCastledKingFile(int side)
        {
            return side < 0 ? 2 : 6;
        }

        /// <summary>File the rook lands on when castling: d on the queen's side, f on the king's side.</summary>
        private int GetCastledRookFile(int side)
        {
            return side < 0 ? 3 : 5;
        }

        private void AddCastling(Piece king, Board board)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Piece rook = GetCastlingRook(king, side, board);
                if (rook == null || !CanCastle(king, rook, side, board)) continue;
                moves[moveCount] = new Vector2(GetCastlingTargetFile(king, rook, board), king.y);
                moveCount++;
            }
        }

        /// <summary>
        /// The rook a king can still castle with on one side (-1 towards the a-file, 1 towards the h-file):
        /// neither of the two has moved. Null if there is none.
        /// </summary>
        public Piece GetCastlingRook(Piece king, int side, Board board)
        {
            if (king == null || king.hasMoved || king.y != (king.white ? 0 : 7)) return null;
            if (board.GetPiece(king.x, king.y) != king) return null; // captured in Free Placement
            for (int x = king.x + side; x >= 0 && x <= 7; x += side)
            {
                Piece rook = board.GetPiece(x, king.y);
                if (rook != null && rook.type == "rook" && rook.white == king.white && !rook.hasMoved) return rook;
            }
            return null;
        }

        /// <summary>
        /// The file a king is moved to in order to castle. In Chess 960 the king can
        /// start next to its final square, so there it is moved onto its own rook.
        /// </summary>
        public int GetCastlingTargetFile(Piece king, Piece rook, Board board)
        {
            if (board.chessManager.chess960) return rook.x;
            return GetCastledKingFile(rook.x > king.x ? 1 : -1);
        }

        /// <summary>The rook that castles along with this move, null if the move is not castling.</summary>
        public Piece GetCastlingRookForMove(Piece movedPiece, int x, int y, Board board)
        {
            if (movedPiece.type != "king" || y != movedPiece.y) return null;
            if (!board.chessManager.chess960 && Mathf.Abs(x - movedPiece.x) != 2) return null;
            Piece rook = GetCastlingRook(movedPiece, x > movedPiece.x ? 1 : -1, board);
            return rook != null && GetCastlingTargetFile(movedPiece, rook, board) == x ? rook : null;
        }

        /// <summary>
        /// Every square the king and the rook cross or land on must be empty, apart
        /// from those two. The king may not start, pass or land on an attacked square.
        /// </summary>
        private bool CanCastle(Piece king, Piece rook, int side, Board board)
        {
            int kingFile = GetCastledKingFile(side);
            int rookFile = GetCastledRookFile(side);
            int first = Mathf.Min(Mathf.Min(king.x, rook.x), Mathf.Min(kingFile, rookFile));
            int last = Mathf.Max(Mathf.Max(king.x, rook.x), Mathf.Max(kingFile, rookFile));
            for (int x = first; x <= last; x++)
            {
                Piece piece = board.GetPiece(x, king.y);
                if (piece != null && piece != king && piece != rook) return false;
            }

            // The king is lifted off the board first, so it does not hide an
            // attack along the rank from the squares behind it.
            CopyToTestGrid(board);
            SetTestPiece(king.x, king.y, null);
            if (IsSquareAttacked(king.x, king.y, testGrid, king.white)) return false;
            int step = kingFile > king.x ? 1 : -1;
            for (int x = king.x; x != kingFile; x += step)
            {
                if (IsSquareAttacked(x, king.y, testGrid, king.white)) return false;
            }

            // On its final square the rook's new place counts: it can shield the king or uncover an attack.
            SetTestPiece(rook.x, king.y, null);
            SetTestPiece(rookFile, king.y, rook);
            return !IsSquareAttacked(kingFile, king.y, testGrid, king.white);
        }
        #endregion

        #region Making moves
        /// <summary>The piece a legal move takes, null if it takes none. Castling onto the own rook does not.</summary>
        public Piece GetCapturedPiece(Piece movedPiece, int x, int y, Board board)
        {
            if (IsEnPassant(movedPiece, x, y, board)) return board.GetPiece(x, movedPiece.y);
            Piece target = board.GetPiece(x, y);
            return target != null && target.white != movedPiece.white ? target : null;
        }

        /// <summary>Makes a legal move, including castling. The piece it takes is removed before.</summary>
        public void MovePiece(Piece movedPiece, int x, int y, Board board)
        {
            Piece castlingRook = GetCastlingRookForMove(movedPiece, x, y, board);
            bool doubleStep = movedPiece.type == "pawn" && Mathf.Abs(y - movedPiece.y) == 2;
            board.PawnThatDidADoublePushLastRound = doubleStep ? movedPiece : null;
            movedPiece.hasMoved = true;
            if (castlingRook == null)
            {
                board._MovePiece(movedPiece, x, y);
                return;
            }

            int side = castlingRook.x > movedPiece.x ? 1 : -1;
            castlingRook.hasMoved = true;
            board._MovePiece(movedPiece, GetCastledKingFile(side), y);
            board._MovePiece(castlingRook, GetCastledRookFile(side), y);
        }
        #endregion

        /// <summary>
        /// Whether a side can never give checkmate, however badly the opponent plays.
        /// Both sides: dead position (FIDE 5.2.2). Winner on time: draw instead (FIDE 6.9).
        /// </summary>
        public bool HasInsufficientMaterial(bool white, Board board)
        {
            int ownKnights = 0;
            int ownBishops = 0;
            int lightBishops = 0;
            int darkBishops = 0;
            bool pawnOrKnightOnBoard = false;
            bool opponentCanBlockOwnKing = false;
            foreach (Piece piece in board.pieces)
            {
                string type = piece.type;
                if (type == "king") continue;
                bool own = piece.white == white;
                bool knight = type == "knight";
                bool bishop = type == "bishop";
                if (own && !knight && !bishop) return false;

                bool onLightSquare = (piece.x + piece.y) % 2 != 0;
                if (own && knight) ownKnights++;
                if (own && bishop) ownBishops++;
                if (bishop && onLightSquare) lightBishops++;
                if (bishop && !onLightSquare) darkBishops++;
                if (knight || type == "pawn") pawnOrKnightOnBoard = true;
                if (!own && type != "queen") opponentCanBlockOwnKing = true;
            }
            if (ownKnights > 0) return ownKnights == 1 && ownBishops == 0 && !opponentCanBlockOwnKing;
            if (ownBishops > 0) return (lightBishops == 0 || darkBishops == 0) && !pawnOrKnightOnBoard;
            return true;
        }

        #region Starting positions
        /// <summary>The FEN at the start of a game.</summary>
        public string GetStartPosition(string rank)
        {
            return GetStartPlacement(rank) + " w KQkq - 0 1";
        }

        /// <summary>Piece placement at the start of a game: both sides mirror the given first rank.</summary>
        public string GetStartPlacement(string rank)
        {
            return rank.ToLower() + "/pppppppp/8/8/8/8/PPPPPPPP/" + rank;
        }

        /// <summary>
        /// White's first rank for a Chess 960 position number (0 to 959, standard chess is 518).
        /// Bishops stand on opposite colours and the king between the rooks.
        /// </summary>
        public string GetChess960Rank(int number)
        {
            string[] files = new string[8];
            files[number % 4 * 2 + 1] = "B";
            number /= 4;
            files[number % 4 * 2] = "B";
            number /= 4;
            PlaceOnFreeFile(files, number % 6, "Q");
            number /= 6;
            // What is left, 0 to 9, picks two of the five free files for the knights.
            int firstKnight = 0;
            while (number >= 4 - firstKnight)
            {
                number -= 4 - firstKnight;
                firstKnight++;
            }
            PlaceOnFreeFile(files, firstKnight + 1 + number, "N");
            PlaceOnFreeFile(files, firstKnight, "N");
            PlaceOnFreeFile(files, 0, "R");
            PlaceOnFreeFile(files, 0, "K");
            PlaceOnFreeFile(files, 0, "R");
            return Notation.Join(files, files.Length, "");
        }

        private void PlaceOnFreeFile(string[] files, int freeFile, string piece)
        {
            int x = 0;
            while (files[x] != null || freeFile > 0)
            {
                if (files[x] == null) freeFile--;
                x++;
            }
            files[x] = piece;
        }

        /// <summary>Whether this is one of the 960 first ranks a game can start from.</summary>
        public bool IsChess960Rank(string rank)
        {
            if (rank.Length != 8) return false;
            int king = rank.IndexOf('K');
            int bishop = rank.IndexOf('B');
            int knight = rank.IndexOf('N');
            return rank.IndexOf('Q') >= 0 &&
                   knight >= 0 && rank.LastIndexOf('N') > knight &&
                   bishop >= 0 && (rank.LastIndexOf('B') - bishop) % 2 == 1 &&
                   rank.IndexOf('R') >= 0 && rank.IndexOf('R') < king && rank.LastIndexOf('R') > king;
        }
        #endregion
    }
}
