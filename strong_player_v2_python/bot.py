"""リバーシAI演習 v0.4 の JSON Lines に対応する Python プレイヤー。"""

import json
import sys
from time import perf_counter_ns

from board import first, flips, legal
from search import INITIAL_BLACK, INITIAL_WHITE, Search


# 1 対局につき 1 プロセス。置換表は次の手番でも再利用する。
_search = Search()


def read_board(board, player):
    if player not in (1, 2) or type(player) is not int or len(board) != 8:
        raise ValueError("Expected an 8 by 8 board and player 1 or 2.")
    mine = theirs = 0
    for row_index, row in enumerate(board):
        if len(row) != 8:
            raise ValueError("Expected eight columns.")
        for col_index, disc in enumerate(row):
            if type(disc) is not int or disc not in (0, 1, 2):
                raise ValueError("Invalid disc.")
            square = 1 << (row_index * 8 + col_index)
            if disc == player:
                mine |= square
            elif disc:
                theirs |= square
    return mine, theirs


def choose_move(request, received_ns=None):
    """手番の要求から [行, 列] を選ぶ。合法手がない場合は None を返す。"""
    if received_ns is None:
        received_ns = perf_counter_ns()
    mine, theirs = read_board(request["board"], request["player"])
    square = _search.choose(
        mine, theirs, request["move_time_limit"], request["remaining_time"], received_ns
    )
    if not square:
        return None
    row, col = divmod(square.bit_length() - 1, 8)
    return [row, col]


def main():
    sys.stdin.reconfigure(encoding="utf-8")
    sys.stdout.reconfigure(encoding="utf-8")
    # C# 版と同じ初手直後の局面を、起動時間のうちに短く読む。
    opening = first(legal(INITIAL_BLACK, INITIAL_WHITE))
    turned = flips(INITIAL_BLACK, INITIAL_WHITE, opening)
    _search.choose(INITIAL_WHITE ^ turned, INITIAL_BLACK | opening | turned, 0.09, 120, perf_counter_ns())
    print('{"type":"ready"}', flush=True)
    for line in sys.stdin:
        received_ns = perf_counter_ns()
        request = json.loads(line)
        if request["type"] != "move":
            raise ValueError("Expected a move request.")
        move = choose_move(request, received_ns)
        print(json.dumps({"move": move}, separators=(",", ":")), flush=True)


if __name__ == "__main__":
    main()
