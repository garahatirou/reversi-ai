"use strict";

const readline = require("node:readline");
const { legalMoves } = require("./reversi.js");

// 演習ではこの関数を編集します。着手は [行, 列]、パスは null で返します。
function chooseMove(request) {
    const moves = legalMoves(request.board, request.player);
    return moves.length === 0 ? null : moves[0];
}

function main() {
    const input = readline.createInterface({
        input: process.stdin,
        crlfDelay: Infinity,
        terminal: false,
    });

    // 標準出力は通信専用です。デバッグには console.error を使います。
    console.log(JSON.stringify({ type: "ready" }));
    input.on("line", (line) => {
        const request = JSON.parse(line);
        if (request.type !== "move") throw new Error("Unknown request type");
        console.log(JSON.stringify({ move: chooseMove(request) }));
    });
}

if (require.main === module) main();
module.exports = { chooseMove };
