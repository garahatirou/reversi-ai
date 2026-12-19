"""リバーシAI演習の配布サンプル兼基準ボット。"""

import json
import sys

from reversi import legal_moves


def choose_move(request):
    """演習ではこの関数を編集する。パスは None で返す。"""
    board = request["board"]
    player = request["player"]
    moves = legal_moves(board, player)
    if not moves:
        return None
    return moves[0]


def main():
    sys.stdin.reconfigure(encoding="utf-8")
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps({"type": "ready"}), flush=True)
    for line in sys.stdin:
        request = json.loads(line)
        if request["type"] != "move":
            raise ValueError("Unknown request type")
        print(json.dumps({"move": choose_move(request)}), flush=True)


if __name__ == "__main__":
    main()
