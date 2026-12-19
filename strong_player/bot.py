import json
import sys
import time

FULL = (1 << 64) - 1
NOT_A = 0xfefefefefefefefe
NOT_H = 0x7f7f7f7f7f7f7f7f
CORNERS = (1, 1 << 7, 1 << 56, 1 << 63)
ADJACENT = ((1 << 1) | (1 << 8) | (1 << 9),
            (1 << 6) | (1 << 14) | (1 << 15),
            (1 << 48) | (1 << 49) | (1 << 57),
            (1 << 54) | (1 << 55) | (1 << 62))
EDGES = 0xff818181818181ff


def shift(x, direction):
    if direction == 0: return (x & NOT_H) << 1 & FULL
    if direction == 1: return (x & NOT_A) >> 1
    if direction == 2: return x << 8 & FULL
    if direction == 3: return x >> 8
    if direction == 4: return (x & NOT_H) << 9 & FULL
    if direction == 5: return (x & NOT_A) << 7 & FULL
    if direction == 6: return (x & NOT_H) >> 7
    return (x & NOT_A) >> 9


def moves(me, other):
    empty = FULL ^ (me | other)
    result = 0
    for d in range(8):
        line = shift(me, d) & other
        for _ in range(5):
            line |= shift(line, d) & other
        result |= shift(line, d) & empty
    return result


def play(me, other, move):
    flipped = 0
    for d in range(8):
        line = 0
        p = shift(move, d)
        while p & other:
            line |= p
            p = shift(p, d)
        if p & me:
            flipped |= line
    return me | move | flipped, other ^ flipped


def bits(mask):
    while mask:
        bit = mask & -mask
        yield bit
        mask ^= bit


def evaluate(me, other, my_moves, other_moves):
    occupied = me | other
    score = 100 * ((me & sum(CORNERS)).bit_count() - (other & sum(CORNERS)).bit_count())
    score += 9 * (my_moves.bit_count() - other_moves.bit_count())
    score += 75 * ((my_moves & sum(CORNERS)).bit_count() - (other_moves & sum(CORNERS)).bit_count())
    # An occupied neighbour of an empty corner often gives the corner away.
    for corner, adjacent in zip(CORNERS, ADJACENT):
        if not occupied & corner:
            score += 22 * ((other & adjacent).bit_count() - (me & adjacent).bit_count())
    score += 3 * ((me & EDGES).bit_count() - (other & EDGES).bit_count())
    empty = FULL ^ occupied
    frontier = 0
    for d in range(8):
        frontier |= shift(empty, d)
    score += 2 * ((other & frontier).bit_count() - (me & frontier).bit_count())
    if empty.bit_count() <= 14:
        score += 2 * (me.bit_count() - other.bit_count())
    return score


class SearchTimeout(Exception):
    pass


class Search:
    def __init__(self, deadline):
        self.deadline = deadline
        self.nodes = 0

    def check_time(self):
        self.nodes += 1
        if self.nodes & 127 == 0 and time.monotonic() >= self.deadline:
            raise SearchTimeout

    def ordered(self, me, other, available):
        def priority(move):
            a, b = play(me, other, move)
            their_moves = moves(b, a)
            value = 10000 if move in CORNERS else 0
            value -= 100 * (their_moves & sum(CORNERS)).bit_count()
            value -= 8 * their_moves.bit_count()
            for corner, adjacent in zip(CORNERS, ADJACENT):
                if not (me | other) & corner and move & adjacent:
                    value -= 150
            return value
        return sorted(bits(available), key=priority, reverse=True)

    def negamax(self, me, other, depth, alpha, beta):
        self.check_time()
        available = moves(me, other)
        if not available:
            their = moves(other, me)
            if not their:
                diff = me.bit_count() - other.bit_count()
                return (100000 + diff if diff > 0 else -100000 + diff if diff < 0 else 0)
            return -self.negamax(other, me, depth, -beta, -alpha)
        if depth == 0:
            return evaluate(me, other, available, moves(other, me))
        best = -1000000
        for move in self.ordered(me, other, available):
            a, b = play(me, other, move)
            value = -self.negamax(b, a, depth - 1, -beta, -alpha)
            best = max(best, value)
            alpha = max(alpha, value)
            if alpha >= beta:
                break
        return best

    def choose(self, me, other, available):
        ordered = self.ordered(me, other, available)
        best_move = ordered[0]
        for depth in range(1, 65):
            if time.monotonic() >= self.deadline:
                break
            try:
                best_score = -1000000
                candidate = best_move
                # Keep the previous iteration's principal move first.
                ordered.remove(best_move)
                ordered.insert(0, best_move)
                alpha = -1000000
                for move in ordered:
                    a, b = play(me, other, move)
                    value = -self.negamax(b, a, depth - 1, -1000000, -alpha)
                    if value > best_score:
                        best_score, candidate = value, move
                    alpha = max(alpha, value)
                best_move = candidate
                if abs(best_score) >= 100000:
                    break
            except SearchTimeout:
                break
        return best_move


def choose_move(request):
    me = other = 0
    player = request['player']
    for r, row in enumerate(request['board']):
        for c, cell in enumerate(row):
            if cell == player: me |= 1 << (r * 8 + c)
            elif cell: other |= 1 << (r * 8 + c)
    available = moves(me, other)
    if not available:
        return None
    limit = max(0.0, float(request.get('move_time_limit', 3)))
    remaining = max(0.0, float(request.get('remaining_time', 120)))
    budget = max(0.0, min(1.0, limit * 0.70, remaining / 45.0, remaining * 0.35) - 0.02)
    if budget <= 0:
        move = available & -available
    else:
        move = Search(time.monotonic() + budget).choose(me, other, available)
    index = move.bit_length() - 1
    return [index // 8, index % 8]


def main():
    sys.stdin.reconfigure(encoding='utf-8')
    sys.stdout.reconfigure(encoding='utf-8')
    print(json.dumps({'type': 'ready'}), flush=True)
    for line in sys.stdin:
        request = json.loads(line)
        if request['type'] != 'move':
            raise ValueError('Unknown request type')
        print(json.dumps({'move': choose_move(request)}), flush=True)


if __name__ == '__main__':
    main()
