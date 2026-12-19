"""C# 版 Board.cs と同じビット盤。左上がビット 0、右下がビット 63。"""

from functools import lru_cache

FULL = (1 << 64) - 1
CORNERS = 0x8100000000000081
FILE_A = 0x0101010101010101
FILE_H = FILE_A << 7
RANK_1 = 0xFF
RANK_8 = RANK_1 << 56
INSIDE_FILES = FULL ^ (FILE_A | FILE_H)
EDGE_RANKS = RANK_1 | RANK_8
EDGE_FILES = FILE_A | FILE_H


def first(mask):
    """盤面を行、列の順に見て最初の 1 ビットを取り出す。"""
    return mask & -mask


def _run_left(start, via, step):
    run = via & (start << step)
    run |= via & (run << step)
    pair = via & (via << step)
    run |= pair & (run << (2 * step))
    return run | (pair & (run << (2 * step)))


def _run_right(start, via, step):
    run = via & (start >> step)
    run |= via & (run >> step)
    pair = via & (via >> step)
    run |= pair & (run >> (2 * step))
    return run | (pair & (run >> (2 * step)))


def _destinations(mine, via, step):
    return (_run_left(mine, via, step) << step) | (_run_right(mine, via, step) >> step)


def legal(mine, theirs):
    """相手の石の連続した列を、自石と新しい着手で挟める空きマス。"""
    interior = theirs & INSIDE_FILES
    empty = FULL ^ (mine | theirs)
    return empty & (
        _destinations(mine, interior, 1) | _destinations(mine, theirs, 8)
        | _destinations(mine, interior, 7) | _destinations(mine, interior, 9)
    )


def _bracket(square, mine, via, step):
    left = _run_left(square, via, step)
    right = _run_right(square, via, step)
    flips = left if (left << step) & mine else 0
    if (right >> step) & mine:
        flips |= right
    return flips


def flips(mine, theirs, square):
    interior = theirs & INSIDE_FILES
    return (
        _bracket(square, mine, interior, 1) | _bracket(square, mine, theirs, 8)
        | _bracket(square, mine, interior, 7) | _bracket(square, mine, interior, 9)
    )


def _horizontal(squares):
    return ((squares & ~FILE_H) << 1) | ((squares & ~FILE_A) >> 1)


def neighbours(squares):
    sides = _horizontal(squares)
    band = sides | squares
    return sides | ((band << 8) & FULL) | (band >> 8)


@lru_cache(maxsize=16)
def corner_neighbours(empty_corners):
    """空いている隅の、辺に沿った隣（C）と斜めの隣（X）を分けて返す。"""
    side = _horizontal(empty_corners)
    edge = side | ((empty_corners << 8) & FULL) | (empty_corners >> 8)
    diagonal = ((side << 8) & FULL) | (side >> 8)
    return edge, diagonal


def stable_edges(discs, occupied):
    """隅から連続する自石と、全マスが埋まった辺の自石。"""
    seeds = discs & CORNERS
    stable = seeds
    if seeds:
        ranks = discs & EDGE_RANKS
        files = discs & EDGE_FILES
        stable |= _run_left(seeds, ranks, 1) | _run_right(seeds, ranks, 1)
        stable |= _run_left(seeds, files, 8) | _run_right(seeds, files, 8)
    for edge in (RANK_1, RANK_8, FILE_A, FILE_H):
        if occupied & edge == edge:
            stable |= discs & edge
    return stable


def odd_regions(empty):
    """上下左右につながった空き領域のうち、マス数が奇数のものを集める。"""
    odd = 0
    while empty:
        region = first(empty)
        while True:
            expanded = region | (empty & (_horizontal(region) | (region << 8) | (region >> 8)))
            if expanded == region:
                break
            region = expanded
        if region.bit_count() & 1:
            odd |= region
        empty ^= region
    return odd
