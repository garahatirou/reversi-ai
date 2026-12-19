"""C# 版 Strategy.cs の評価関数と、相手を隅の隣に誘導できるかの判定。"""

from board import CORNERS, FULL, corner_neighbours, first, flips, legal, neighbours, stable_edges

WIN = 16_000


def difference(mine, theirs, area):
    return (mine & area).bit_count() - (theirs & area).bit_count()


def final_score(disc_difference):
    if disc_difference > 0:
        return WIN + disc_difference
    if disc_difference < 0:
        return -WIN + disc_difference
    return 0


def evaluate(mine, theirs, my_moves, empties):
    occupied = mine | theirs
    empty = FULL ^ occupied
    their_moves = legal(theirs, mine)
    edge, diagonal = corner_neighbours(empty & CORNERS)
    safe = FULL ^ (edge | diagonal)
    mobility = my_moves.bit_count() - their_moves.bit_count()
    safe_mobility = difference(my_moves, their_moves, safe)
    potential = (empty & neighbours(theirs)).bit_count() - (empty & neighbours(mine)).bit_count()
    stable = stable_edges(mine, occupied).bit_count() - stable_edges(theirs, occupied).bit_count()

    score = 210 * difference(mine, theirs, CORNERS) + 90 * difference(my_moves, their_moves, CORNERS)
    if my_moves & CORNERS:
        score += 55
    score += (32 if empties > 18 else 49) * stable
    score += 7 * mobility + (15 if empties > 18 else 9) * safe_mobility
    score += 4 * potential - (5 if empties > 18 else 2) * difference(mine, theirs, neighbours(empty))
    score -= 40 * difference(mine, theirs, diagonal) + 14 * difference(mine, theirs, edge)
    if empties <= 18:
        numerator = (19 - empties) * (mine.bit_count() - theirs.bit_count())
        # C# の整数除算は、負の値もゼロ方向に丸める。
        score += numerator // 3 if numerator >= 0 else -((-numerator) // 3)
    return score


def forces_corner(mine, theirs, replies):
    """候補手を打った後、相手の全応手でその隣の隅をこちらが取れるか。"""
    if not replies:
        return False
    open_corners = CORNERS & ~(mine | theirs)
    edge, diagonal = corner_neighbours(open_corners)
    if replies & ~(edge | diagonal):
        return False
    while replies:
        reply = first(replies)
        replies ^= reply
        turned = flips(theirs, mine, reply)
        next_moves = legal(mine ^ turned, theirs | turned | reply)
        if not (next_moves & neighbours(reply) & open_corners):
            return False
    return True
