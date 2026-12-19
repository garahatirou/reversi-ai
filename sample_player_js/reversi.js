"use strict";

// 盤面は 0 が空き、1 が黒、2 が白。座標は左上を [0, 0] とする [行, 列]。
const directions = [
    [-1, -1], [-1, 0], [-1, 1],
    [ 0, -1],          [ 0, 1],
    [ 1, -1], [ 1, 0], [ 1, 1],
];

function flips(board, player, row, col) {
    if (board[row][col] !== 0) return [];
    const opponent = 3 - player;
    const result = [];
    for (const [dr, dc] of directions) {
        let r = row + dr;
        let c = col + dc;
        const line = [];
        while (r >= 0 && r < 8 && c >= 0 && c < 8) {
            if (board[r][c] !== opponent) {
                // 相手の石の先に自分の石があった方向だけを採用します。
                if (board[r][c] === player) result.push(...line);
                break;
            }
            line.push([r, c]);
            r += dr;
            c += dc;
        }
    }
    return result;
}

// 合法手を行・列の昇順で返します。パスなら空配列です。
function legalMoves(board, player) {
    const moves = [];
    for (let row = 0; row < 8; row++) {
        for (let col = 0; col < 8; col++) {
            if (flips(board, player, row, col).length > 0) moves.push([row, col]);
        }
    }
    return moves;
}

// 元の盤面を保ち、着手と反転を反映した新しい盤面を返します。
function applyMove(board, player, move) {
    if (!Array.isArray(move) || move.length !== 2) {
        throw new TypeError("Expected [row, col]");
    }
    for (const coordinate of move) {
        if (!Number.isInteger(coordinate) || coordinate < 0 || coordinate >= 8) {
            throw new RangeError("Coordinates must be integers from 0 to 7");
        }
    }
    const [row, col] = move;
    const captured = flips(board, player, row, col);
    if (captured.length === 0) throw new RangeError("Illegal move");
    const result = board.map(line => line.slice());
    result[row][col] = player;
    for (const [r, c] of captured) result[r][c] = player;
    return result;
}

module.exports = { legalMoves, applyMove };
