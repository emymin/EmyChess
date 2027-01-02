using UnityEngine;
using System;

namespace Emychess
{
    /// <summary>
    /// The text formats of chess: letters for the pieces, FEN for positions and PGN for games.
    /// Only text goes in and out, so this needs no object in the scene.
    /// </summary>
    public static class Notation
    {
        /// <summary>White's first rank in standard chess, a-file first.</summary>
        public const string StandardRank = "RNBQKBNR";
        /// <summary>What stands for one empty square in an expanded placement, see <see cref="ExpandPlacement"/>.</summary>
        public const string EmptySquare = "1";
        private const string EightEmptySquares = "11111111";
        /// <summary>A board without pieces, as a FEN and as an expanded placement.</summary>
        public const string EmptyBoard = "8/8/8/8/8/8/8/8 w - - 0 1";
        public const string EmptyPlacement = "11111111/11111111/11111111/11111111/11111111/11111111/11111111/11111111";
        private const string ItalicDots = "\u2026";
        private const int MaximumLineLength = 80;

        #region Pieces
        /// <summary>The capital letter of a piece, also for pawns.</summary>
        public static string GetLetter(string type)
        {
            return type == "knight" ? "N" : type.Substring(0, 1).ToUpper();
        }

        /// <summary>The piece a capital letter stands for. Empty if there is none.</summary>
        public static string GetPieceType(string letter)
        {
            switch (letter)
            {
                case "P": return "pawn";
                case "N": return "knight";
                case "B": return "bishop";
                case "R": return "rook";
                case "Q": return "queen";
                case "K": return "king";
                default: return "";
            }
        }

        /// <summary>The letter of a piece in a FEN: a capital for White, a small one for Black.</summary>
        public static string GetSymbol(string type, bool white)
        {
            string letter = GetLetter(type);
            return white ? letter : letter.ToLower();
        }

        /// <summary>A square as the players call it, such as e4.</summary>
        public static string GetSquareName(int x, int y)
        {
            return GetFileLetter(x) + (y + 1).ToString();
        }

        public static string GetFileLetter(int x)
        {
            return ((char)('a' + x)).ToString();
        }
        #endregion

        #region FEN
        /// <summary>The first field of a FEN: where the pieces stand.</summary>
        public static string GetPlacement(string fen)
        {
            return fen.Split(' ')[0];
        }

        /// <summary>Writes a "1" for each empty square, so that every square has a fixed place in the text.</summary>
        public static string ExpandPlacement(string fen)
        {
            string placement = GetPlacement(fen);
            for (int run = 8; run > 1; run--) placement = placement.Replace(run.ToString(), EightEmptySquares.Substring(8 - run));
            return placement;
        }

        /// <summary>Writes empty squares next to each other as one number again.</summary>
        public static string ShortenPlacement(string placement)
        {
            for (int run = 8; run > 1; run--) placement = placement.Replace(EightEmptySquares.Substring(8 - run), run.ToString());
            return placement;
        }

        /// <summary>The place of a square in an expanded placement, which starts with a8 and has a "/" after each rank.</summary>
        public static int GetPlacementIndex(int x, int y)
        {
            return (7 - y) * 9 + x;
        }

        public static int GetPlacementFile(int index)
        {
            return index % 9;
        }

        public static int GetPlacementRank(int index)
        {
            return 7 - index / 9;
        }

        /// <summary>The placement with another piece on one square.</summary>
        public static string ReplaceSquare(string placement, int index, string symbol)
        {
            return placement.Substring(0, index) + symbol + placement.Substring(index + 1);
        }

        /// <summary>
        /// What is different between two expanded placements: for each square one character that
        /// stands for its place, see <see cref="GetPlacementIndex"/>, and one for what stands there now.
        /// </summary>
        public static string GetChangedSquares(string before, string after)
        {
            string changed = "";
            string[] oldRanks = before.Split('/');
            string[] newRanks = after.Split('/');
            for (int rank = 0; rank < newRanks.Length; rank++)
            {
                if (oldRanks[rank] != newRanks[rank]) changed += GetChangedFiles(oldRanks[rank], newRanks[rank], rank * 9);
            }
            return changed;
        }

        private static string GetChangedFiles(string before, string after, int firstIndex)
        {
            string changed = "";
            for (int x = 0; x < after.Length; x++)
            {
                if (before[x] != after[x]) changed += ((char)('0' + firstIndex + x)).ToString() + after.Substring(x, 1);
            }
            return changed;
        }

        /// <summary>The place of the changed square that starts at this character of <see cref="GetChangedSquares"/>.</summary>
        public static int GetChangedIndex(string changed, int i)
        {
            return changed[i] - '0';
        }

        public static int CountPieces(string fen)
        {
            return ExpandPlacement(fen).Replace(EmptySquare, "").Replace("/", "").Length;
        }

        public static int CountSymbol(string text, string symbol)
        {
            return text.Length - text.Replace(symbol, "").Length;
        }

        /// <summary>White's first rank.</summary>
        public static string GetFirstRank(string fen)
        {
            string placement = GetPlacement(fen);
            return placement.Substring(placement.LastIndexOf('/') + 1);
        }

        /// <summary>What has to be the same for a position to count as repeated: everything but the two move counters.</summary>
        public static string GetPositionKey(string fen)
        {
            string[] fields = fen.Split(' ');
            return ExpandPlacement(fields[0]) + " " + fields[1] + " " + fields[2] + " " + fields[3];
        }
        #endregion

        #region History of a game
        /// <summary>
        /// The FEN of every position of a game, the starting position first. Empty squares are written one
        /// by one, see <see cref="ExpandPlacement"/>.
        /// </summary>
        /// <param name="history">The FEN of the starting position, then every change, separated by "|"</param>
        /// <param name="knownHistory">The beginning of the same history, if its snapshots are known already</param>
        public static string[] GetSnapshots(string history, string knownHistory, string[] known)
        {
            string[] snapshots = history.Split('|');
            bool continued = knownHistory != "" && history.Length > knownHistory.Length &&
                             history.Substring(0, knownHistory.Length + 1) == knownHistory + "|";
            int count = continued ? known.Length : 1;
            if (continued) Array.Copy(known, snapshots, count);
            else snapshots[0] = ExpandPlacement(snapshots[0]) + snapshots[0].Substring(GetPlacement(snapshots[0]).Length);
            for (int ply = count; ply < snapshots.Length; ply++) snapshots[ply] = ApplyChange(snapshots[ply - 1], snapshots[ply]);
            return snapshots;
        }

        /// <summary>The next FEN of a game, from <see cref="DescribeChange"/>.</summary>
        private static string ApplyChange(string fen, string change)
        {
            string[] before = fen.Split(' ');
            string[] after = change.Split(' ');
            string placement = before[0];
            string changed = after[0];
            for (int i = 0; i < changed.Length; i += 2)
                placement = ReplaceSquare(placement, GetChangedIndex(changed, i), changed.Substring(i + 1, 1));
            bool whiteMoved = before[1] == "w";
            int moveNumber = int.Parse(before[5]) + (whiteMoved ? 0 : 1);
            return placement + (whiteMoved ? " b " : " w ") + after[1] + " " + after[2] + " " + after[3] + " " + moveNumber;
        }

        /// <summary>
        /// What <see cref="GetSnapshots"/> needs to get from one FEN to the next: the changed squares,
        /// the castling rights, the en passant square and the halfmove clock.
        /// </summary>
        public static string DescribeChange(string before, string after)
        {
            string[] fields = after.Split(' ');
            return GetChangedSquares(ExpandPlacement(before), ExpandPlacement(after)) + " " + fields[2] + " " + fields[3] + " " + fields[4];
        }

        /// <summary>The first entries of a list as one text again.</summary>
        public static string Join(string[] values, int count, string separator)
        {
            string result = "";
            count = Mathf.Min(count, values.Length);
            for (int i = 0; i < count; i++) result += i == 0 ? values[i] : separator + values[i];
            return result;
        }

        /// <summary>Seconds on a player's clock, from both times in tenths of a second, such as "3000,2950".</summary>
        public static float GetClock(string clocks, bool white)
        {
            string[] times = clocks.Split(',');
            return times.Length < 2 ? 0f : int.Parse(times[white ? 0 : 1]) / 10f;
        }
        #endregion

        #region Writing a PGN
        /// <summary>The result of a finished game, for the states in <see cref="Misc.GameOverMessage"/>.</summary>
        public static string GetResult(int gameOverState, bool winningSide)
        {
            switch (gameOverState)
            {
                case Misc.GameOverMessage.NotOver:
                case Misc.GameOverMessage.PuzzlesOver: return "*";
                case Misc.GameOverMessage.Checkmate:
                case Misc.GameOverMessage.TimeOver:
                case Misc.GameOverMessage.Resignation: return winningSide ? "1-0" : "0-1";
                default: return "1/2-1/2";
            }
        }

        public static string FormatTag(string name, string value)
        {
            return "[" + name + " \"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"]\n";
        }

        /// <summary>Notes behind each move how much time its player had left.</summary>
        /// <param name="clockHistory">Both times at the start and after every move, separated by "|"</param>
        public static string AddClockNotes(string moves, string clockHistory)
        {
            string[] clocks = clockHistory.Split('|');
            string result = "";
            int ply = 0;
            foreach (string word in moves.Split(' '))
            {
                result += result == "" ? word : " " + word;
                if (word == "" || word.EndsWith(".")) continue;
                ply++;
                if (ply < clocks.Length) result += " { [%clk " + FormatClock(GetClock(clocks[ply], ply % 2 == 1)) + "] }";
            }
            return result;
        }

        private static string FormatClock(float seconds)
        {
            int total = Mathf.RoundToInt(seconds);
            return total / 3600 + ":" + (total / 60 % 60).ToString("D2") + ":" + (total % 60).ToString("D2");
        }

        public static string WrapLines(string text)
        {
            string lines = "";
            while (text.Length > MaximumLineLength)
            {
                int end = text.Substring(0, MaximumLineLength + 1).LastIndexOf(' ');
                lines += text.Substring(0, end) + "\n";
                text = text.Substring(end + 1);
            }
            return lines + text;
        }
        #endregion

        #region Reading a PGN
        /// <summary>Text copied from a file or a web page brings its own line breaks and blanks.</summary>
        public static string CleanPgn(string pgn)
        {
            return pgn.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\t", " ").Replace("\u00A0", " ").Replace("\uFEFF", " ");
        }

        private static int FindLineEnd(string text, int start)
        {
            int end = text.IndexOf('\n', start);
            return end < 0 ? text.Length - 1 : end;
        }

        /// <summary>Where the tag that opens at this index ends. Its value may contain brackets and quotes itself.</summary>
        private static int FindTagEnd(string pgn, int open)
        {
            int lineEnd = FindLineEnd(pgn, open);
            int close = pgn.IndexOf(']', open);
            while (close >= 0 && close <= lineEnd)
            {
                if (pgn.Substring(open, close - open).Trim().EndsWith("\"")) return close;
                close = pgn.IndexOf(']', close + 1);
            }
            return lineEnd;
        }

        /// <summary>The tags in front of the moves of the first game.</summary>
        public static string GetPgnHeader(string pgn)
        {
            int length = 0;
            for (int i = 0; i < pgn.Length; i++)
            {
                switch (pgn[i])
                {
                    case ' ':
                    case '\n':
                        break;
                    case ';':
                    case '%':
                        i = FindLineEnd(pgn, i);
                        break;
                    case '[':
                        i = FindTagEnd(pgn, i);
                        length = i + 1;
                        break;
                    default: // the moves begin
                        return pgn.Substring(0, length);
                }
            }
            return pgn.Substring(0, length);
        }

        /// <summary>The value of a tag, empty if the header does not have it.</summary>
        public static string GetPgnTag(string header, string name)
        {
            int open = header.IndexOf('[');
            while (open >= 0)
            {
                int close = FindTagEnd(header, open);
                string tag = header.Substring(open + 1, Mathf.Max(0, close - open - 1)).Trim();
                int quote = tag.IndexOf('"');
                if (quote >= 0 && quote < tag.Length - 1 && tag.EndsWith("\"") && tag.Substring(0, quote).Trim() == name)
                    return tag.Substring(quote + 1, tag.Length - quote - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
                open = header.IndexOf('[', close + 1);
            }
            return "";
        }

        /// <summary>The moves of the first game, separated by spaces, without comments and variations.</summary>
        public static string GetPgnMoves(string text)
        {
            string moves = "";
            int variationDepth = 0;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if ("{;%()[".IndexOf(c) < 0) continue;

                if (variationDepth == 0) moves += text.Substring(start, i - start) + " ";
                start = text.Length;
                if (c == '[') break; // the tags of another game
                if (c == '(') variationDepth++;
                if (c == ')') variationDepth = Mathf.Max(0, variationDepth - 1);
                if (c == '{') i = text.IndexOf('}', i);
                if (c == ';' || c == '%') i = FindLineEnd(text, i);
                if (i < 0) break; // a comment that never ends
                start = i + 1;
            }
            if (variationDepth == 0) moves += text.Substring(start);
            return moves.Replace("\n", " ").Replace(ItalicDots, ".").Replace("*", " * ");
        }

        /// <summary>The piece a pawn becomes, for a move such as e8=Q or e7e8q. Empty if there is none.</summary>
        public static string GetPromotionType(string move)
        {
            if (move.Length < 3 || move[move.Length - 1] <= '8') return "";
            string type = GetPieceType(move.Substring(move.Length - 1).ToUpper());
            return type == "pawn" || type == "king" ? "" : type;
        }

        /// <summary>A word of the movetext without its move number, annotations and en passant mark. Empty if no move is left.</summary>
        public static string GetMoveFromWord(string word)
        {
            int annotation = word.IndexOf('$');
            if (annotation >= 0) word = word.Substring(0, annotation);
            if (word.EndsWith("e.p.")) word = word.Substring(0, word.Length - 4);
            if (word.EndsWith("ep")) word = word.Substring(0, word.Length - 2);
            word = word.Substring(word.LastIndexOf('.') + 1);
            while (word.Length > 0 && "+#!?".IndexOf(word[word.Length - 1]) >= 0) word = word.Substring(0, word.Length - 1);
            int number;
            return int.TryParse(word, out number) ? "" : word;
        }

        public static bool IsPgnResult(string word)
        {
            return word == "1-0" || word == "0-1" || word == "*" || word.StartsWith("1/2");
        }
        #endregion
    }
}
