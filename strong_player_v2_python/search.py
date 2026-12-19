"""C# 版 Search.cs と同じ反復深化・主変化探索（PVS）・置換表。"""

from operator import attrgetter
from time import perf_counter_ns
from typing import NamedTuple

from board import CORNERS, FULL, corner_neighbours, first, flips, legal, odd_regions
from strategy import evaluate, final_score, forces_corner

INITIAL_BLACK = (1 << 28) | (1 << 35)
INITIAL_WHITE = (1 << 27) | (1 << 36)
INFINITY = 24_000
TABLE_BITS = 18
EXACT, LOWER, UPPER = 1, 2, 3


class Choice(NamedTuple):
    square: int
    turned: int
    replies: int
    priority: int


class Entry(NamedTuple):
    mine: int
    theirs: int
    best_move: int
    score: int
    depth: int
    generation: int
    bound: int


class _TimeUp(Exception):
    pass


def table_index(mine, theirs):
    # C# の ulong と同様、乗算と左シフトの結果は下位 64 ビットに限る。
    rotated = ((theirs << 27) & FULL) | (theirs >> 37)
    key = ((mine * 0x9E3779B185EBCA87) & FULL) ^ rotated
    key ^= key >> 29
    return ((key * 0xC2B2AE3D27D4EB4F) & FULL) >> (64 - TABLE_BITS)


def ordered_choices(mine, theirs, moves, preferred, empties, root_tactics=False):
    empty = FULL ^ (mine | theirs)
    edge, diagonal = corner_neighbours(empty & CORNERS)
    odd = odd_regions(empty) if empties <= 16 else 0
    choices = []
    while moves:
        square = first(moves)
        moves ^= square
        turned = flips(mine, theirs, square)
        after_mine = mine | square | turned
        after_theirs = theirs ^ turned
        replies = legal(after_theirs, after_mine)

        priority = -12 * replies.bit_count()
        if square == preferred:
            priority += 30_000
        if square & CORNERS:
            priority += 12_000
        if not replies:
            priority += 1_500
        if replies & CORNERS:
            priority -= 800
        if square & diagonal:
            priority -= 80
        if square & edge:
            priority -= 20
        if square & odd:
            priority += 40
        if root_tactics and forces_corner(after_mine, after_theirs, replies):
            priority += 6_000
        choices.append(Choice(square, turned, replies, priority))

    # first() で小さい座標から列挙しているので、安定ソートで同点時も C# と同順になる。
    choices.sort(key=attrgetter("priority"), reverse=True)
    return choices


class Search:
    def __init__(self):
        self.table = [None] * (1 << TABLE_BITS)
        self.generation = 0
        self.nodes = 0
        self.deadline_ns = 0

    def choose(self, mine, theirs, limit, remaining, received_ns):
        moves = legal(mine, theirs)
        if moves & (moves - 1) == 0:
            return moves  # パスまたは唯一の合法手。
        if mine == INITIAL_BLACK and theirs == INITIAL_WHITE:
            return first(moves)

        empties = 64 - (mine | theirs).bit_count()
        cap = max(0.0, min(limit, remaining))
        reserve = min(cap, 0.015 + min(0.14, cap * 0.14))
        per_turn = max(0.0, remaining - 0.20) / (2 + (empties + 1) // 2)
        seconds = min(cap - reserve, per_turn * (1.40 if empties <= 22 else 1.05))
        self.deadline_ns = received_ns + int(seconds * 1_000_000_000)
        soft_deadline = received_ns + int(seconds * 0.75 * 1_000_000_000)
        self.nodes = 0
        self.generation = (self.generation + 1) & 0xFF
        root = ordered_choices(mine, theirs, moves, 0, empties, root_tactics=True)
        best = root[0].square
        depth = 1
        while depth <= empties and perf_counter_ns() < self.deadline_ns:
            if depth >= 6 and empties <= 16 and empties - depth <= 3:
                depth = empties
            try:
                best_index, _ = self._root_iteration(mine, theirs, root, depth, empties)
            except _TimeUp:
                break
            # 全候補を比較し終えた深さでのみ、採用する手を更新する。
            root[0], root[best_index] = root[best_index], root[0]
            best = root[0].square
            if empties > 16 and perf_counter_ns() >= soft_deadline:
                break
            depth += 1
        return best

    def _check_clock(self):
        if perf_counter_ns() >= self.deadline_ns:
            raise _TimeUp

    def _root_iteration(self, mine, theirs, root, depth, empties):
        best_index, best_score = 0, -INFINITY
        for index, candidate in enumerate(root):
            self._check_clock()
            score = self._score_move(
                mine, theirs, candidate, depth, empties, best_score, INFINITY, index == 0
            )
            if score > best_score:
                best_index, best_score = index, score
        return best_index, best_score

    def _score_move(self, mine, theirs, candidate, depth, empties, alpha, beta, first_child):
        next_mine = theirs ^ candidate.turned
        next_theirs = mine | candidate.square | candidate.turned
        if not first_child and beta - alpha > 1:
            # 後続候補はまず狭い範囲で調べ、最善手を更新し得る場合に読み直す。
            scout = -self._visit(
                next_mine, next_theirs, candidate.replies, depth - 1, empties - 1, -alpha - 1, -alpha
            )
            if scout <= alpha or scout >= beta:
                return scout
        return -self._visit(
            next_mine, next_theirs, candidate.replies, depth - 1, empties - 1, -beta, -alpha
        )

    def _visit(self, mine, theirs, moves, depth, empties, alpha, beta):
        self.nodes += 1
        if self.nodes & 255 == 0:
            self._check_clock()
        if not moves:
            replies = legal(theirs, mine)
            if not replies:
                return final_score(mine.bit_count() - theirs.bit_count())
            return -self._visit(theirs, mine, replies, depth, empties, -beta, -alpha)
        if empties == 1:
            final_count = mine.bit_count() + flips(mine, theirs, moves).bit_count() + 1
            return final_score(2 * final_count - 64)
        if depth == 0:
            return evaluate(mine, theirs, moves, empties)
        if depth == 1:
            return self._last_ply(mine, theirs, moves, empties, alpha, beta)

        slot = table_index(mine, theirs)
        stored = self.table[slot]
        preferred = 0
        if stored is not None and stored.mine == mine and stored.theirs == theirs:
            preferred = stored.best_move
            if stored.depth == depth or stored.depth == empties:
                if (stored.bound == EXACT or (stored.bound == LOWER and stored.score >= beta)
                        or (stored.bound == UPPER and stored.score <= alpha)):
                    return stored.score

        children = ordered_choices(mine, theirs, moves, preferred, empties)
        initial_alpha, best = alpha, -INFINITY
        best_move = children[0].square
        for index, child in enumerate(children):
            score = self._score_move(mine, theirs, child, depth, empties, alpha, beta, index == 0)
            if score > best:
                best, best_move = score, child.square
            alpha = max(alpha, score)
            if alpha >= beta:
                break

        # 再帰中に、別の局面が同じスロットを使った可能性がある。
        current = self.table[slot]
        if current is None or current.generation != self.generation or depth >= current.depth:
            bound = EXACT
            if best <= initial_alpha:
                bound = UPPER
            elif best >= beta:
                bound = LOWER
            self.table[slot] = Entry(mine, theirs, best_move, best, depth, self.generation, bound)
        return best

    def _last_ply(self, mine, theirs, moves, empties, alpha, beta):
        best = -INFINITY
        while moves:
            square = first((moves & CORNERS) or moves)
            moves ^= square
            turned = flips(mine, theirs, square)
            next_mine = theirs ^ turned
            next_theirs = mine | square | turned
            replies = legal(next_mine, next_theirs)
            value = -self._visit(next_mine, next_theirs, replies, 0, empties - 1, -beta, -alpha)
            best = max(best, value)
            alpha = max(alpha, value)
            if alpha >= beta:
                break
        return best
