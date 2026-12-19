using System.Diagnostics;
using System.Numerics;

namespace ReversiV2;

internal sealed class Search
{
    internal const ulong InitialBlack = (1UL << 28) | (1UL << 35);
    internal const ulong InitialWhite = (1UL << 27) | (1UL << 36);
    private const int Infinity = 24000;
    private const int TableBits = 18;

    private enum Bound : byte { None, Exact, Lower, Upper }
    private struct Entry
    {
        public ulong Mine, Theirs, BestMove;
        public short Score;
        public byte Depth, Generation;
        public Bound Bound;
    }

    private readonly record struct Choice(ulong Square, ulong Flips, ulong Replies, int Priority)
        : IComparable<Choice>
    {
        public int CompareTo(Choice other)
        {
            int priority = other.Priority.CompareTo(Priority);
            return priority != 0 ? priority : Square.CompareTo(other.Square);
        }
    }

    private sealed class TimeUp : Exception { }
    private readonly Entry[] table = new Entry[1 << TableBits];
    private long deadline;
    private int nodes;
    private byte generation;

    public ulong Choose(ulong mine, ulong theirs, double limit, double remaining, long received)
    {
        ulong moves = Board.Legal(mine, theirs);
        if ((moves & (moves - 1)) == 0) return moves; // Includes a forced pass.
        if (mine == InitialBlack && theirs == InitialWhite) return Board.First(moves);

        int empties = 64 - Board.Count(mine | theirs);
        double cap = Math.Max(0, Math.Min(limit, remaining));
        double reserve = Math.Min(cap, 0.015 + Math.Min(0.14, cap * 0.14));
        double perTurn = Math.Max(0, remaining - 0.20) / (2 + (empties + 1) / 2);
        double seconds = Math.Min(cap - reserve, perTurn * (empties <= 22 ? 1.40 : 1.05));
        deadline = received + (long)(seconds * Stopwatch.Frequency);
        long softDeadline = received + (long)(seconds * 0.75 * Stopwatch.Frequency);
        nodes = 0;
        generation++;
        Span<Choice> root = stackalloc Choice[Board.Count(moves)];
        Order(root, mine, theirs, moves, 0, empties, rootTactics: true);
        ulong best = root[0].Square;

        for (int depth = 1; depth <= empties && Stopwatch.GetTimestamp() < deadline; depth++)
        {
            // Near the end, a terminal disc count is cheaper than the heuristic.
            // Keep a completed search as a fallback before trying the last stretch.
            if (depth >= 6 && empties <= 16 && empties - depth <= 3) depth = empties;
            int bestIndex = 0, score = -Infinity;
            try
            {
                for (int i = 0; i < root.Length; i++)
                {
                    CheckClock();
                    var child = root[i];
                    int value = ScoreMove(mine, theirs, child, depth, empties, score, Infinity, i == 0);
                    if (value > score) (score, bestIndex) = (value, i);
                }
            }
            catch (TimeUp) { break; }

            best = root[bestIndex].Square;
            (root[0], root[bestIndex]) = (root[bestIndex], root[0]);
            if (empties > 16 && Stopwatch.GetTimestamp() >= softDeadline) break;
        }
        return best;
    }

    private void CheckClock()
    {
        if (Stopwatch.GetTimestamp() >= deadline) throw new TimeUp();
    }

    private static int TableIndex(ulong mine, ulong theirs)
    {
        ulong hash = (mine * 0x9e3779b185ebca87UL) ^ BitOperations.RotateLeft(theirs, 27);
        hash ^= hash >> 29;
        return (int)((hash * 0xc2b2ae3d27d4eb4fUL) >> (64 - TableBits));
    }

    private static void Order(Span<Choice> choices, ulong mine, ulong theirs,
        ulong moves, ulong preferred, int empties, bool rootTactics)
    {
        ulong empty = ~(mine | theirs);
        var (edge, diagonal) = Board.CornerNeighbours(empty & Board.Corners);
        ulong odd = empties <= 16 ? Board.OddRegions(empty) : 0;
        int index = 0;
        while (moves != 0)
        {
            ulong square = Board.First(moves);
            moves ^= square;
            ulong flips = Board.Flips(mine, theirs, square);
            ulong afterMine = mine | square | flips, afterTheirs = theirs ^ flips;
            ulong replies = Board.Legal(afterTheirs, afterMine);
            int rank = -12 * Board.Count(replies);
            if (square == preferred) rank += 30000;
            if (square.HasCorner()) rank += 12000;
            if (replies == 0) rank += 1500;
            if (replies.HasCorner()) rank -= 800;
            if ((square & diagonal) != 0) rank -= 80;
            if ((square & edge) != 0) rank -= 20;
            if ((square & odd) != 0) rank += 40;
            if (rootTactics && Strategy.ForcesCorner(afterMine, afterTheirs, replies)) rank += 6000;
            choices[index++] = new Choice(square, flips, replies, rank);
        }
        choices.Sort();
    }

    // Scout later moves with a narrow window. A move that could improve the
    // result is re-searched with the full window before it can become best.
    private int ScoreMove(ulong mine, ulong theirs, Choice move, int depth, int empties,
        int alpha, int beta, bool first)
    {
        ulong next = theirs ^ move.Flips, previous = mine | move.Square | move.Flips;
        if (!first && beta - alpha > 1)
        {
            int scout = -Visit(next, previous, move.Replies, depth - 1, empties - 1, -alpha - 1, -alpha);
            if (scout <= alpha || scout >= beta) return scout;
        }
        return -Visit(next, previous, move.Replies, depth - 1, empties - 1, -beta, -alpha);
    }

    private int Visit(ulong mine, ulong theirs, ulong moves, int depth, int empties, int alpha, int beta)
    {
        if ((++nodes & 255) == 0) CheckClock();
        if (moves == 0)
        {
            ulong replies = Board.Legal(theirs, mine);
            if (replies == 0) return Strategy.FinalScore(Board.Count(mine) - Board.Count(theirs));
            // A pass transfers the turn without consuming an empty square or a ply.
            return -Visit(theirs, mine, replies, depth, empties, -beta, -alpha);
        }
        if (empties == 1)
        {
            int finalCount = Board.Count(mine) + Board.Count(Board.Flips(mine, theirs, moves)) + 1;
            return Strategy.FinalScore(2 * finalCount - 64);
        }
        if (depth == 0) return Strategy.Evaluate(mine, theirs, moves, empties);
        if (depth == 1) return LastPly(mine, theirs, moves, empties, alpha, beta);

        int slot = TableIndex(mine, theirs);
        Entry stored = table[slot];
        ulong preferred = 0;
        if (stored.Bound != Bound.None && stored.Mine == mine && stored.Theirs == theirs)
        {
            preferred = stored.BestMove;
            if ((stored.Depth == depth || stored.Depth == empties) &&
                (stored.Bound == Bound.Exact || (stored.Bound == Bound.Lower && stored.Score >= beta) ||
                (stored.Bound == Bound.Upper && stored.Score <= alpha))) return stored.Score;
        }

        Span<Choice> children = stackalloc Choice[Board.Count(moves)];
        Order(children, mine, theirs, moves, preferred, empties, rootTactics: false);
        int initialAlpha = alpha, best = -Infinity;
        ulong bestMove = children[0].Square;
        for (int i = 0; i < children.Length; i++)
        {
            var child = children[i];
            int score = ScoreMove(mine, theirs, child, depth, empties, alpha, beta, i == 0);
            if (score > best) (best, bestMove) = (score, child.Square);
            alpha = Math.Max(alpha, score);
            if (alpha >= beta) break;
        }
        ref Entry entry = ref table[slot];
        if (entry.Generation != generation || depth >= entry.Depth)
        {
            entry = new Entry { Mine = mine, Theirs = theirs, BestMove = bestMove,
                Score = (short)best, Depth = (byte)depth, Generation = generation,
                Bound = best <= initialAlpha ? Bound.Upper : best >= beta ? Bound.Lower : Bound.Exact };
        }
        return best;
    }

    // Generate one leaf at a time: an early cutoff avoids building its siblings.
    private int LastPly(ulong mine, ulong theirs, ulong moves, int empties, int alpha, int beta)
    {
        int best = -Infinity;
        while (moves != 0)
        {
            ulong square = Board.First(moves.HasCorner() ? moves & Board.Corners : moves);
            moves ^= square;
            ulong flips = Board.Flips(mine, theirs, square);
            ulong next = theirs ^ flips, previous = mine | flips | square;
            int value = -Visit(next, previous, Board.Legal(next, previous), 0, empties - 1, -beta, -alpha);
            best = Math.Max(best, value);
            alpha = Math.Max(alpha, value);
            if (alpha >= beta) break;
        }
        return best;
    }
}
