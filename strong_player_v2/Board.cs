using System.Numerics;
using System.Runtime.CompilerServices;

namespace ReversiV2;

// a1 is bit 0; h8 is bit 63. All operations use the side to move first.
internal static class Board
{
    public const ulong Corners = 0x8100000000000081UL;
    private const ulong FileA = 0x0101010101010101UL;
    private const ulong FileH = FileA << 7;
    private const ulong Rank1 = 0xffUL;
    private const ulong Rank8 = Rank1 << 56;
    private const ulong InsideFiles = ~(FileA | FileH);

    public static ulong First(ulong mask) => mask & (0UL - mask);
    public static int Count(ulong mask) => BitOperations.PopCount(mask);

    // Grow a run of adjacent discs by 1, 1, 2 and 2 squares. At most six
    // discs can be bracketed on an eight-square line.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong RunLeft(ulong start, ulong via, int step)
    {
        ulong run = via & (start << step);
        run |= via & (run << step);
        ulong pair = via & (via << step);
        run |= pair & (run << (2 * step));
        return run | (pair & (run << (2 * step)));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong RunRight(ulong start, ulong via, int step)
    {
        ulong run = via & (start >> step);
        run |= via & (run >> step);
        ulong pair = via & (via >> step);
        run |= pair & (run >> (2 * step));
        return run | (pair & (run >> (2 * step)));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Destinations(ulong mine, ulong via, int step) =>
        (RunLeft(mine, via, step) << step) | (RunRight(mine, via, step) >> step);

    public static ulong Legal(ulong mine, ulong theirs)
    {
        ulong interior = theirs & InsideFiles;
        return ~(mine | theirs) & (Destinations(mine, interior, 1) |
            Destinations(mine, theirs, 8) | Destinations(mine, interior, 7) |
            Destinations(mine, interior, 9));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Bracket(ulong move, ulong mine, ulong via, int step)
    {
        ulong left = RunLeft(move, via, step), right = RunRight(move, via, step);
        ulong flips = ((left << step) & mine) == 0 ? 0 : left;
        return ((right >> step) & mine) == 0 ? flips : flips | right;
    }

    public static ulong Flips(ulong mine, ulong theirs, ulong move)
    {
        ulong interior = theirs & InsideFiles;
        return Bracket(move, mine, interior, 1) | Bracket(move, mine, theirs, 8) |
            Bracket(move, mine, interior, 7) | Bracket(move, mine, interior, 9);
    }

    private static ulong Horizontal(ulong squares) =>
        ((squares & ~FileH) << 1) | ((squares & ~FileA) >> 1);

    public static ulong Neighbours(ulong squares)
    {
        ulong sides = Horizontal(squares);
        ulong band = sides | squares;
        return sides | (band << 8) | (band >> 8);
    }

    // C: the two edge squares beside a corner. X: the diagonal neighbour.
    public static (ulong C, ulong X) CornerNeighbours(ulong emptyCorners)
    {
        ulong side = Horizontal(emptyCorners);
        return (side | (emptyCorners << 8) | (emptyCorners >> 8),
            (side << 8) | (side >> 8));
    }

    public static ulong StableEdges(ulong discs, ulong occupied)
    {
        ulong seeds = discs & Corners;
        ulong ranks = discs & (Rank1 | Rank8), files = discs & (FileA | FileH);
        ulong stable = seeds | RunLeft(seeds, ranks, 1) | RunRight(seeds, ranks, 1) |
            RunLeft(seeds, files, 8) | RunRight(seeds, files, 8);
        if ((occupied & Rank1) == Rank1) stable |= discs & Rank1;
        if ((occupied & Rank8) == Rank8) stable |= discs & Rank8;
        if ((occupied & FileA) == FileA) stable |= discs & FileA;
        if ((occupied & FileH) == FileH) stable |= discs & FileH;
        return stable;
    }

    // Late in the game, try odd-sized empty regions first. This changes
    // exploration order only: disconnected regions need not remain independent.
    public static ulong OddRegions(ulong empty)
    {
        ulong odd = 0;
        while (empty != 0)
        {
            ulong region = First(empty);
            ulong reached;
            do
            {
                reached = region;
                region |= empty & (Horizontal(region) | (region << 8) | (region >> 8));
            } while (region != reached);
            if ((Count(region) & 1) != 0) odd |= region;
            empty &= ~region;
        }
        return odd;
    }
}
