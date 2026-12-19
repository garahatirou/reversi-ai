"""8×8の盤面。0は空き、1は黒、2は白。座標は [行, 列]。"""

DIRECTIONS = (
    (-1, -1), (-1, 0), (-1, 1),
    (0, -1),           (0, 1),
    (1, -1),  (1, 0),  (1, 1),
)


def _flips(board, player, row, col):
    """この空きマスに打ったときに裏返る石の座標を集める。"""
    if board[row][col] != 0:
        return []
    opponent = 3 - player
    flips = []
    for dr, dc in DIRECTIONS:
        r, c = row + dr, col + dc
        line = []
        while 0 <= r < 8 and 0 <= c < 8:
            if board[r][c] != opponent:
                if board[r][c] == player:
                    flips.extend(line)
                break
            line.append((r, c))
            r += dr
            c += dc
    return flips


def legal_moves(board, player):
    """合法手を行・列の昇順で返す。パスなら空リスト。"""
    moves = []
    for row in range(8):
        for col in range(8):
            if _flips(board, player, row, col):
                moves.append([row, col])
    return moves


def apply_move(board, player, move):
    """着手後の新しい盤面を返す。非合法手は ValueError。"""
    if not isinstance(move, (list, tuple)) or len(move) != 2:
        raise ValueError("Expected a move with two coordinates")
    if not all(type(value) is int and 0 <= value < 8 for value in move):
        raise ValueError("Coordinates must be integers from 0 to 7")
    row, col = move
    flips = _flips(board, player, row, col)
    if not flips:
        raise ValueError("Illegal move")
    result = [line.copy() for line in board]
    result[row][col] = player
    for r, c in flips:
        result[r][c] = player
    return result
