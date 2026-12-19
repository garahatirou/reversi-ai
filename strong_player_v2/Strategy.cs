namespace ReversiV2;

internal static class Strategy
{
    public const int Win = 16000;
    private static int Difference(ulong mine, ulong theirs, ulong area) =>
        Board.Count(mine & area) - Board.Count(theirs & area);

    public static int FinalScore(int difference) =>
        Math.Sign(difference) * Win + difference;

    public static int Evaluate(ulong mine, ulong theirs, ulong myMoves, int empties)
    {
        ulong occupied = mine | theirs, empty = ~occupied;
        ulong theirMoves = Board.Legal(theirs, mine);
        var (edgeNeighbours, diagonalNeighbours) = Board.CornerNeighbours(empty & Board.Corners);
        ulong safe = ~(edgeNeighbours | diagonalNeighbours);
        int mobility = Board.Count(myMoves) - Board.Count(theirMoves);
        int safeMobility = Difference(myMoves, theirMoves, safe);
        ulong exposed = Board.Neighbours(empty);
        int potential = Board.Count(empty & Board.Neighbours(theirs)) -
            Board.Count(empty & Board.Neighbours(mine));
        int stable = Board.Count(Board.StableEdges(mine, occupied)) -
            Board.Count(Board.StableEdges(theirs, occupied));

        int score = 210 * Difference(mine, theirs, Board.Corners) +
            90 * Difference(myMoves, theirMoves, Board.Corners) +
            (myMoves.HasCorner() ? 55 : 0);
        score += (empties > 18 ? 32 : 49) * stable;
        score += 7 * mobility + (empties > 18 ? 15 : 9) * safeMobility;
        score += 4 * potential - (empties > 18 ? 5 : 2) * Difference(mine, theirs, exposed);
        score -= 40 * Difference(mine, theirs, diagonalNeighbours) +
            14 * Difference(mine, theirs, edgeNeighbours);
        if (empties <= 18)
            score += (19 - empties) * (Board.Count(mine) - Board.Count(theirs)) / 3;
        return score;
    }

    public static bool HasCorner(this ulong moves) => (moves & Board.Corners) != 0;

    // From the position after our candidate, prove that *every* reply is
    // beside an empty corner and actually makes that particular corner legal.
    // A pass, an unrelated corner already available, or a safe reply is not a trap.
    public static bool ForcesCorner(ulong mine, ulong theirs, ulong replies)
    {
        if (replies == 0) return false;
        ulong open = Board.Corners & ~(mine | theirs);
        var (edge, diagonal) = Board.CornerNeighbours(open);
        if ((replies & ~(edge | diagonal)) != 0) return false;
        while (replies != 0)
        {
            ulong reply = Board.First(replies);
            replies ^= reply;
            ulong flips = Board.Flips(theirs, mine, reply);
            ulong nextMoves = Board.Legal(mine ^ flips, theirs | flips | reply);
            if ((nextMoves & Board.Neighbours(reply) & open) == 0) return false;
        }
        return true;
    }
}
