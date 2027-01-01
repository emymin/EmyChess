
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using System;

namespace Emychess.GameRules
{
    /// <summary>
    /// Behaviour that specifies the chess rules to follow
    /// </summary>
    /// <remarks>
    /// Rule checking can be turned on and off with <see cref="SetAnarchy(bool)"/>
    /// </remarks>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class DefaultRules : UdonSharpBehaviour
    {
        //this is where Udon(Sharp)'s limitations make the code a bit hard to design in a sane way
        // legal moves are passed around as Vector2 arrays, which emulate list functionality by using a legalMovesIgnoreMarker to indicate elements to be skipped (for quick removal)
        // and legalMovesEndMarker to indicate the end of the list
        // this also means that functions receiving it need to always check what kind of move it was (regular, castling, en passant, double push) and find which object was supposed to be captured
        // a workaround could be using Object[] arrays to work as structs, to put all move information inside it, but that comes with its own annoyances
        //TODO decouple rules more from rest of the scripts

        /// <summary>
        /// Whether anarchy mode is enabled, set with <see cref="SetAnarchy(bool)"/>
        /// </summary>
        [UdonSynced]
        public bool anarchy=false;

        /// <summary>
        /// Value that indicates the end of a move list
        /// </summary>
        [HideInInspector]
        public Vector2 legalMovesEndMarker;
        /// <summary>
        /// Value that can be skipped when iterating over a move list
        /// </summary>
        [HideInInspector]
        public Vector2 legalMovesIgnoreMarker;
        /// <summary>
        /// Directions that a generic sliding piece can move in. Also the queen's legal directions.
        /// </summary>
        private Vector2[] slideDirections;
        /// <summary>
        /// Directions that a rook can move in
        /// </summary>
        private Vector2[] rookDirections;
        /// <summary>
        /// Directions that a bishop can move in
        /// </summary>
        private Vector2[] bishopDirections;
        public void Start()
        {
            legalMovesEndMarker = new Vector2(-1, -1);
            legalMovesIgnoreMarker = new Vector2(-2, -2);
            slideDirections = new [] { new Vector2(-1,0),new Vector2(1,0),new Vector2(0,-1),new Vector2(0,1),new Vector2(-1,1),new Vector2(-1,-1),new Vector2(1,1),new Vector2(1,-1)};
            rookDirections = new Vector2[4];
            for(int i = 0; i < 4; i++) { rookDirections[i] = slideDirections[i]; }
            bishopDirections = new Vector2[4];
            for(int i = 0; i < 4; i++) { bishopDirections[i] = slideDirections[7 - i]; }
        }

        /// <summary>
        /// Used when generating move lists, "appends" a move at the specified index, returns the incremented index, also sets the legalMovesEndMarker if the last element in the array is reached
        /// </summary>
        /// <param name="index"></param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="legalMoves"></param>
        /// <returns>If the append was successful, index incremented by 1</returns>
        private int AppendMove(int index, int x,int y,Vector2[] legalMoves)
        {
            int newindex = index;
            if (x < 0 || x > 7 || y < 0 || y > 7) { return newindex; }
            if (index < legalMoves.Length)
            {     
                legalMoves[index] = new Vector2(x, y);
                if(index < legalMoves.Length - 1)
                {
                    legalMoves[index + 1] = legalMovesEndMarker;//used to mark the end of the """"list""""
                    newindex++;
                }
            }
            return newindex;

        }

        /// <summary>
        /// Gets all the pseudo-legal moves (legal moves that don't take in account king check) that a piece can make, for fully legal moves, check <see cref="GetAllLegalMoves(Piece, Board)"/>
        /// </summary>
        /// <param name="movedPiece">Piece of which to find the legal moves</param>
        /// <param name="grid">Board's state in grid form, see <see cref="Board.GetBoardGrid"/></param>
        /// <param name="PawnThatDidADoublePushLastRound">A reference to a pawn that did a double push in the previous turn (for en passant), null if none</param>
        /// <param name="board">A reference to the board behaviour (UdonSharp doesn't support static methods)</param>
        /// <returns>List of pseudo-legal moves</returns>
        public Vector2[] GetAllPseudoLegalMovesGrid(Piece movedPiece,Piece[] grid,Piece PawnThatDidADoublePushLastRound,Board board)
        {
            Vector2[] legalMoves = new Vector2[64]; // SADLY still no lists, so gotta do this the cursed way
            int index = 0;
            legalMoves[index] = legalMovesEndMarker;
            string type = movedPiece.type;
            int x = movedPiece.x;
            int y = movedPiece.y;
            bool white = movedPiece.white;
            bool hasMoved = movedPiece.hasMoved;
            //AppendMove will check if the move is out of the board, so no need to check that here
            if (type == "pawn")
            {
                int dir = white ? 1 : -1;
                if (board.GetGridPiece(x,y+dir,grid)==null){
                    index = AppendMove(index, x, y + dir, legalMoves);
                    int pawnStartRank = white ? 1 : 6;
                    if (!hasMoved && y == pawnStartRank)
                    {
                        if (board.GetGridPiece(x, y + dir * 2, grid) == null) {
                            index = AppendMove(index, x, y + dir * 2, legalMoves); 
                        }
                    }
                }
                Piece pieceCaptureLeft = board.GetGridPiece(x - 1, y + dir,grid);
                Piece pieceCaptureRight = board.GetGridPiece(x + 1, y + dir,grid);
                
                if (pieceCaptureLeft != null && pieceCaptureLeft.white!=white)
                {
                    index = AppendMove(index, x - 1, y + dir, legalMoves);
                }
                if (pieceCaptureRight!= null && pieceCaptureRight.white!=white)
                {
                    index = AppendMove(index, x + 1, y + dir, legalMoves);
                }
                //EN PASSANT
                Piece pieceLeft = board.GetGridPiece(x - 1, y,grid);
                Piece pieceRight = board.GetGridPiece(x + 1, y,grid);
                if (pieceLeft!=null && pieceLeft == PawnThatDidADoublePushLastRound && pieceLeft.white!=white)
                {
                    if (board.GetGridPiece(x - 1, y + dir,grid) == null)
                    {
                        index = AppendMove(index, x - 1, y + dir, legalMoves);
                    }
                }
                if (pieceRight!=null && pieceRight == PawnThatDidADoublePushLastRound && pieceRight.white!=white)
                {
                    if (board.GetGridPiece(x + 1, y + dir,grid) == null)
                    {
                        index = AppendMove(index, x + 1, y + dir, legalMoves);
                    }
                }


            }
            else if (type == "king")
            {
                for(int i = -1; i < 2; i++)
                {
                    for(int j = -1; j < 2; j++)
                    {
                        Piece squarepiece = board.GetGridPiece(x + i, y + j,grid);
                        if(squarepiece==null||(squarepiece!=null && squarepiece.white != white))
                        {
                            index = AppendMove(index, x + i, y + j, legalMoves);
                        }
                    }
                }
                for (int side = -1; side < 2; side += 2)
                {
                    Piece castlingRook = GetCastlingRook(movedPiece, side, grid, board);
                    if (castlingRook != null && CanCastle(movedPiece, castlingRook, grid, board))
                    {
                        index = AppendMove(index, GetCastlingTargetFile(movedPiece, castlingRook, board), y, legalMoves);
                    }
                }
            }
            else if (type == "rook" || type == "bishop" || type == "queen")
            {
                Vector2[] allowedDirections=slideDirections;
                if (type == "rook") allowedDirections = rookDirections;
                else if (type == "bishop") allowedDirections = bishopDirections;
                foreach(Vector2 direction in allowedDirections)
                {
                    Vector2 pos = new Vector2(x, y);
                    while (true)
                    {
                        pos += direction;
                        if (!board.isValidCoordinate((int)pos.x, (int)pos.y)) break;
                        Piece obstaclePiece = board.GetGridPiece((int)pos.x,(int)pos.y,grid);
                        if (obstaclePiece != null && obstaclePiece.white == white) break;
                        index = AppendMove(index, (int)pos.x, (int)pos.y, legalMoves);
                        if (obstaclePiece != null) break;
                    }
                }

            }
            else if (type == "knight")
            {
                Vector2 left, right;
                foreach (Vector2 direction in rookDirections) //directions are the same as the rook
                {
                    Vector2 pos = new Vector2(x, y);
                    pos += direction * 2;
                    if (direction.x == 0) { left = Vector2.left;right = Vector2.right; }
                    else { left = Vector2.up;right = Vector2.down; }
                    Vector2 leftPos = pos + left;
                    Vector2 rightPos = pos + right;
                    Piece leftPiece = board.GetGridPiece((int)leftPos.x,(int)leftPos.y,grid);
                    Piece rightPiece = board.GetGridPiece((int)rightPos.x, (int)rightPos.y, grid);
                    if (leftPiece == null || (leftPiece != null && leftPiece.white != white)){ index = AppendMove(index, (int)leftPos.x, (int)leftPos.y, legalMoves); }
                    if (rightPiece == null || (rightPiece != null && rightPiece.white != white)){ index = AppendMove(index, (int)rightPos.x, (int)rightPos.y, legalMoves); }

                }
            }
            return legalMoves;
        }

        /// <summary>
        /// Gets all pseudo-legal moves for a piece on a board object, see <see cref="GetAllPseudoLegalMovesGrid(Piece, Piece[], Piece, Board)"/>
        /// </summary>
        /// <param name="piece"></param>
        /// <param name="board"></param>
        /// <returns></returns>
        public Vector2[] GetAllPseudoLegalMoves(Piece piece,Board board)
        {
            return GetAllPseudoLegalMovesGrid(piece, board.grid, board.PawnThatDidADoublePushLastRound,board);
        }

        /// <summary>
        /// Optimization to detect if the king is in check, some basic sanity checks to see if a piece of the specified type could even reach the threatened position to begin with
        /// </summary>
        /// <param name="opponentPosition"></param>
        /// <param name="threatenedPosition"></param>
        /// <param name="type"></param>
        /// <returns></returns>
        public bool isCaptureFeasible(Vector2 opponentPosition,Vector2 threatenedPosition,string type)
        {
            if (type == "rook") return (opponentPosition.x == threatenedPosition.x | opponentPosition.y == threatenedPosition.y);
            else if (type == "pawn") return (Mathf.Abs(opponentPosition.x - threatenedPosition.x) == 1 && Mathf.Abs(opponentPosition.y - threatenedPosition.y) == 1);
            else if (type == "knight") return (Mathf.Abs(opponentPosition.x - threatenedPosition.x) < 3 && Mathf.Abs(opponentPosition.y - threatenedPosition.y) < 3);
            else if (type == "bishop") return (Mathf.Abs(opponentPosition.x - threatenedPosition.x) == Mathf.Abs(opponentPosition.y - threatenedPosition.y));
            else if (type == "queen") return (opponentPosition.x == threatenedPosition.x | opponentPosition.y == threatenedPosition.y) | (Mathf.Abs(opponentPosition.x - threatenedPosition.x) == Mathf.Abs(opponentPosition.y - threatenedPosition.y));
            else if (type == "king") return (Mathf.Abs((opponentPosition-threatenedPosition).magnitude)<3);
            else return true;
        }

        /// <summary>
        /// Check if the king is in check
        /// </summary>
        /// <param name="threatenedPos">Position of the king</param>
        /// <param name="grid">Grid to check on (<see cref="Board.GetBoardGrid"/>)</param>
        /// <param name="board">UdonSharp doesn't support static methods, pass a reference to a board to use its methods</param>
        /// <param name="PawnThatDidADoublePush">Pawn that did a double push in the previous move, to account of en passant</param>
        /// <param name="white">The side that the king is in</param>
        /// <returns></returns>
        public bool isKingInCheck(Vector2 threatenedPos,Piece[] grid,Board board,Piece PawnThatDidADoublePush,bool white)
        {
            if (grid == null) { Debug.LogWarning("Empty grid, might be first turn");return false; }
            return IsSquareAttacked((int)threatenedPos.x, (int)threatenedPos.y, grid, board, white);
        }

        /// <summary>
        /// Check attacks directly instead of generating opponent moves. Besides
        /// avoiding recursive castling checks, this correctly handles pawn attacks
        /// against an empty transit square.
        /// </summary>
        public bool IsSquareAttacked(int x, int y, Piece[] grid, Board board, bool white)
        {
            return GetPieceAttackingSquare(x, y, grid, board, white) != null;
        }

        /// <summary>
        /// Return one opponent piece currently attacking the specified square.
        /// Used by the board presentation to draw the check route.
        /// </summary>
        public Piece GetPieceAttackingSquare(int x, int y, Piece[] grid, Board board, bool white)
        {
            foreach (Piece opponentPiece in grid)
            {
                if (DoesPieceAttackSquare(opponentPiece, x, y, grid, board, white)) return opponentPiece;
            }
            return null;
        }

        /// <summary>
        /// Test one piece against a target square. Keeping this public lets the
        /// board collect both attackers for a double-check presentation.
        /// </summary>
        public bool DoesPieceAttackSquare(Piece opponentPiece, int x, int y, Piece[] grid, Board board, bool white)
        {
            if (opponentPiece == null || opponentPiece.white == white) return false;

            int dx = x - opponentPiece.x;
            int dy = y - opponentPiece.y;
            int absX = Mathf.Abs(dx);
            int absY = Mathf.Abs(dy);

            // A king still defends its own square in a test position. Do this
            // before the grid-presence test for simulated king moves.
            if (opponentPiece.type == "king" && absX <= 1 && absY <= 1) return true;

            if (board.GetGridPiece(opponentPiece.x, opponentPiece.y, grid) != opponentPiece) return false;

            if (opponentPiece.type == "pawn")
            {
                int pawnDirection = opponentPiece.white ? 1 : -1;
                return absX == 1 && dy == pawnDirection;
            }
            if (opponentPiece.type == "knight")
            {
                return (absX == 1 && absY == 2) || (absX == 2 && absY == 1);
            }
            if (opponentPiece.type != "rook" && opponentPiece.type != "bishop" && opponentPiece.type != "queen") return false;

            bool straight = dx == 0 || dy == 0;
            bool diagonal = absX == absY;
            bool validRay = opponentPiece.type == "queen" ? straight || diagonal :
                            opponentPiece.type == "rook" ? straight : diagonal;
            if (!validRay) return false;

            int stepX = dx == 0 ? 0 : (dx > 0 ? 1 : -1);
            int stepY = dy == 0 ? 0 : (dy > 0 ? 1 : -1);
            int rayX = opponentPiece.x + stepX;
            int rayY = opponentPiece.y + stepY;
            while (rayX != x || rayY != y)
            {
                if (board.GetGridPiece(rayX, rayY, grid) != null) return false;
                rayX += stepX;
                rayY += stepY;
            }
            return true;
        }

        /// <summary>
        /// File the king lands on when castling: c on the queen's side (-1), g on the king's side (1).
        /// The same in standard chess and Chess 960, like <see cref="GetCastledRookFile(int)"/>.
        /// </summary>
        public int GetCastledKingFile(int side)
        {
            return side < 0 ? 2 : 6;
        }

        /// <summary>File the rook lands on when castling: d on the queen's side, f on the king's side.</summary>
        public int GetCastledRookFile(int side)
        {
            return side < 0 ? 3 : 5;
        }

        /// <summary>
        /// The rook a king can still castle with on one side (-1 towards the a-file, 1 towards the h-file):
        /// neither of the two has moved. Null if there is none.
        /// </summary>
        public Piece GetCastlingRook(Piece king, int side, Piece[] grid, Board board)
        {
            if (king == null || king.hasMoved || king.y != (king.white ? 0 : 7)) return null;
            if (board.GetGridPiece(king.x, king.y, grid) != king) return null; // captured in Free Placement
            for (int x = king.x + side; x >= 0 && x <= 7; x += side)
            {
                Piece rook = board.GetGridPiece(x, king.y, grid);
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
        public Piece GetCastlingRookForMove(Piece movedPiece, int x, int y, Piece[] grid, Board board)
        {
            if (movedPiece.type != "king" || y != movedPiece.y) return null;
            if (!board.chessManager.chess960 && Mathf.Abs(x - movedPiece.x) != 2) return null;
            Piece rook = GetCastlingRook(movedPiece, x > movedPiece.x ? 1 : -1, grid, board);
            return rook != null && GetCastlingTargetFile(movedPiece, rook, board) == x ? rook : null;
        }

        /// <summary>
        /// Every square the king and the rook cross or land on must be empty, apart
        /// from those two. The king may not start, pass or land on an attacked square.
        /// </summary>
        private bool CanCastle(Piece king, Piece rook, Piece[] grid, Board board)
        {
            int side = rook.x > king.x ? 1 : -1;
            int kingFile = GetCastledKingFile(side);
            int rookFile = GetCastledRookFile(side);
            int first = Mathf.Min(Mathf.Min(king.x, rook.x), Mathf.Min(kingFile, rookFile));
            int last = Mathf.Max(Mathf.Max(king.x, rook.x), Mathf.Max(kingFile, rookFile));
            for (int x = first; x <= last; x++)
            {
                Piece piece = board.GetGridPiece(x, king.y, grid);
                if (piece != null && piece != king && piece != rook) return false;
            }

            // The king is lifted off the board first, so it does not hide an
            // attack along the rank from the squares behind it.
            Piece[] transitGrid = new Piece[grid.Length];
            Array.Copy(grid, transitGrid, grid.Length);
            board.SetGridPiece(king.x, king.y, null, transitGrid);
            if (IsSquareAttacked(king.x, king.y, transitGrid, board, king.white)) return false;
            int step = kingFile > king.x ? 1 : -1;
            for (int x = king.x; x != kingFile; x += step)
            {
                if (IsSquareAttacked(x, king.y, transitGrid, board, king.white)) return false;
            }

            // On its final square the rook's new place counts: it can shield the king or uncover an attack.
            board.SetGridPiece(rook.x, king.y, null, transitGrid);
            board.SetGridPiece(rookFile, king.y, rook, transitGrid);
            return !IsSquareAttacked(kingFile, king.y, transitGrid, board, king.white);
        }

        /// <summary>
        /// Get all legal moves for a piece
        /// </summary>
        /// <param name="movedPiece"></param>
        /// <param name="board"></param>
        /// <returns></returns>
        public Vector2[] GetAllLegalMoves(Piece movedPiece, Board board) //TODO needs some ACTUAL testing (Perft function)
        {
            Vector2[] pseudoLegalMoves = GetAllPseudoLegalMoves(movedPiece, board);
            Vector2 piecePos = movedPiece.GetVec();
            Piece king = movedPiece.white ? board.whiteKing : board.blackKing;
            if (king != null)
            {
                Vector2 kingPos = king.GetVec();
                Piece[] currentGrid = board.grid;
                Piece[] testGrid=new Piece[currentGrid.Length];
                for(int i=0;i<pseudoLegalMoves.Length;i++)
                {
                
                    Vector2 pseudoLegalMove = pseudoLegalMoves[i];
                    
                    if (pseudoLegalMove == legalMovesEndMarker) { break; }
                    else if (GetCastlingRookForMove(movedPiece, (int)pseudoLegalMove.x, (int)pseudoLegalMove.y, currentGrid, board) == null) // CanCastle has already checked every square of castling
                    {
                        
                        Array.Copy(currentGrid, testGrid, currentGrid.Length);
                        
                        board.MoveGridPieceVec(piecePos, pseudoLegalMove, testGrid);
                        Piece PawnThatDidADoublePush=null;
                        if (movedPiece.type == "pawn" && (Mathf.Abs(movedPiece.x - (int)pseudoLegalMove.x) > 1)){
                            PawnThatDidADoublePush = movedPiece;
                        }
                        Vector2 threatenedPos = movedPiece.type != "king" ? kingPos : pseudoLegalMove;
                        if (isKingInCheck(threatenedPos, testGrid, board, PawnThatDidADoublePush, movedPiece.white)) { pseudoLegalMoves[i] = legalMovesIgnoreMarker; }
                    
                    }
                }

            }
            return pseudoLegalMoves;
            
        }

        /// <summary>Whether this legal move takes a piece. Castling onto the own rook does not.</summary>
        public bool IsCapture(Piece movedPiece, int x, int y, Board board)
        {
            if (GetCastlingRookForMove(movedPiece, x, y, board.grid, board) != null) return false;
            return board.GetPiece(x, y) != null || (movedPiece.type == "pawn" && movedPiece.x != x);
        }

        /// <summary>
        /// Gets the result of moving a piece to the specified position, as well as performing capture, en passant or castling
        /// </summary>
        /// <remarks>
        /// Will recalculate legal moves, if you already have a list of legal moves 
        /// (for example during <see cref="Piece.PieceDropped(int, int)"/>) use <see cref="MoveLegalCheck(Piece, int, int, Board, Vector2[])"/> to pass them
        /// </remarks>
        /// <param name="movedPiece"></param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="board"></param>
        /// <returns>0 if the move is not allowed, 1 if the move was successful, 2 if the move resulted in a capture</returns>
        public int Move(Piece movedPiece,int x,int y,Board board)
        {
            int result = 0;
            if (anarchy)
            {
                Piece targetPiece = board.GetPiece(x, y);
                result = 1;
                if (targetPiece != null && targetPiece!=movedPiece) { targetPiece._Capture(); result = 2; }
                movedPiece._SetPosition(x, y);
                return result;
            }
            else
            {
                Vector2[] legalMoves = GetAllLegalMoves(movedPiece, board);
                return MoveLegalCheck(movedPiece, x, y, board, legalMoves);
            }
            
        }

        /// <summary>
        /// Gets the result of moving a piece to a specified position, as well as performing capture, en passant or castling, based on the legal moves being passed
        /// </summary>
        /// <param name="movedPiece"></param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="board"></param>
        /// <param name="legalMoves"></param>
        /// <returns>0 if the move is not allowed, 1 if the move was successful, 2 if the move resulted in a capture</returns>
        public int MoveLegalCheck(Piece movedPiece,int x,int y, Board board,Vector2[] legalMoves)
        {
            int result = 0;
            Piece targetPiece = board.GetPiece(x,y);
            Vector2 move = new Vector2(x, y);
            bool legal = false;
            foreach(Vector2 legalMove in legalMoves) {
                if (legalMove != legalMovesIgnoreMarker)
                {
                    if (legalMove == legalMovesEndMarker) break;
                    if (move == legalMove) { legal = true; break; }
                }
            }
            if (legal)
            {
                Piece castlingRook = GetCastlingRookForMove(movedPiece, x, y, board.grid, board);
                if (castlingRook != null) //CASTLING
                {
                    int side = castlingRook.x > movedPiece.x ? 1 : -1;
                    board.PawnThatDidADoublePushLastRound = null;
                    castlingRook.hasMoved = true;
                    movedPiece.hasMoved = true;
                    castlingRook._SetPosition(GetCastledRookFile(side), y);
                    movedPiece._SetPosition(GetCastledKingFile(side), y);
                    return 1;
                }

                bool enPassant = movedPiece.type == "pawn" && movedPiece.x != x && targetPiece == null;
                if (targetPiece != null) { targetPiece._Capture(); result = 2; } else { result = 1; }

                if (enPassant)//EN PASSANT
                {
                    if (board.PawnThatDidADoublePushLastRound != null)
                    {
                        board.PawnThatDidADoublePushLastRound._Capture();
                    }
                    result = 2;
                }

                if (movedPiece.type == "pawn" && Mathf.Abs(y - movedPiece.y) == 2)
                {
                    board.PawnThatDidADoublePushLastRound = movedPiece; // other clients read it from the en passant field of the synced FEN
                }
                else
                {
                    board.PawnThatDidADoublePushLastRound = null;
                }
                movedPiece.hasMoved = true;
                movedPiece._SetPosition(x, y);
                
                return result;
            }
            else
            {
                movedPiece._SetPosition(movedPiece.x, movedPiece.y);
                return 0;
            }
            
        }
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
            foreach (Piece piece in board.GetAllPieces())
            {
                bool own = piece.white == white;
                string type = piece.type;
                if (type == "king") continue;
                if (own && (type == "pawn" || type == "rook" || type == "queen")) return false;

                if (type == "pawn" || type == "knight") pawnOrKnightOnBoard = true;
                if (type == "bishop")
                {
                    if ((piece.x + piece.y) % 2 == 0) darkBishops++;
                    else lightBishops++;
                }

                if (!own) { if (type != "queen") opponentCanBlockOwnKing = true; }
                else if (type == "knight") ownKnights++;
                else ownBishops++;
            }
            if (ownKnights > 0) return ownKnights == 1 && ownBishops == 0 && !opponentCanBlockOwnKing;
            if (ownBishops > 0) return (lightBishops == 0 || darkBishops == 0) && !pawnOrKnightOnBoard;
            return true;
        }

        /// <summary>
        /// Resets the board with all pieces in the correct starting positions
        /// </summary>
        /// <param name="board"></param>
        public void ResetBoard(Board board)
        {
            board.ReadFENString(GetStartPlacement(board.chessManager.startRank));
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

            string rank = "";
            foreach (string piece in files) rank += piece;
            return rank;
        }

        private void PlaceOnFreeFile(string[] files, int freeFile, string piece)
        {
            for (int x = 0; x < files.Length; x++)
            {
                if (files[x] != null) continue;
                if (freeFile == 0) { files[x] = piece; return; }
                freeFile--;
            }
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

        /// <summary>
        /// Set anarchy mode (no rule checking)
        /// </summary>
        /// <param name="enabled"></param>
        public void SetAnarchy(bool enabled)
        {
            Networking.SetOwner(Networking.LocalPlayer, this.gameObject);
            anarchy = enabled;
            RequestSerialization();
        }

    }

}
