# プレイヤーモジュール作成ガイド JavaScript版

配布ボットを改良して、角を優先し、相手の選択肢を減らすボットを作ります。固定盤面で作戦を確かめてから、改良版と基準ボットで黒白を入れ替えて対局します。

### 1　Node.jsと作業フォルダーを準備する

WindowsのPowerShellで次の2行を実行します。Node.jsのバージョンと node.exe の場所が表示されれば準備完了です。サンプルはNode.jsの標準機能だけで動きます。

```powershell
node --version
node -p "process.execPath"
```

sample_player_js.zip は比較用に保管し、作業用に展開します。以降のコマンドは、次の3ファイルが並ぶフォルダーで実行してください。

```text
sample_player_js/
├── bot.js
├── reversi.js
└── player.json
```

**bot.js**　chooseMove(request) が着手を選びます。main() は本体に準備完了を伝え、手番ごとに要求を読み、応答を返します。入力が閉じると終了します。

**reversi.js**　legalMoves(board, player) は合法手を行・列の順に返します。applyMove(board, player, move) は着手後の盤面を新しく作るので、同じ元の盤面から別の候補も試せます。

**player.json**　本体が実行するコマンドと引数を指定します。配布版の設定は次のとおりです。

```json
{"executable":"node","args":["bot.js"]}
```

### 2　盤面と戻り値を対応させる

board[行][列] の値は空きが0、黒が1、白が2です。左上が [0, 0] で、初手の黒が [2, 3]（d3）に打つと、d4の白石が黒に変わります。相手の色は 3 - player で求められます。

> chooseMove は着手の座標を配列で返します。合法手がなければ null を返します。main() がそれぞれ {"move":[2,3]} や {"move":null} の形にして本体へ送ります。

## 候補手に順位を付ける

一度取った角は裏返りません。角に打てる場合は候補を角に絞り、その中で相手の次の合法手が最も少なくなる手を選びます。角がなければ全候補を比べます。

### bot.js の差し替え箇所

reversi.js を読み込む const { legalMoves } の行から、chooseMove 関数の末尾までを下のコードに置き換えます。先頭の "use strict" と readline の読み込み、後続の main()、起動処理、module.exports は残します。

```javascript
const { legalMoves, applyMove } = require("./reversi.js");

function chooseMove({ board, player }) {
    const moves = legalMoves(board, player);
    if (moves.length === 0) return null;

    const corners = moves.filter(([row, col]) =>
        (row === 0 || row === 7) && (col === 0 || col === 7)
    );
    const candidates = corners.length > 0 ? corners : moves;
    let bestMove = candidates[0];
    let fewestReplies = Infinity;

    for (const move of candidates) {
        const after = applyMove(board, player, move);
        const replies = legalMoves(after, 3 - player).length;
        if (replies < fewestReplies) {
            bestMove = move;
            fewestReplies = replies;
        }
    }
    return bestMove;
}
```

### 同じ評価の手が複数ある場合

相手に許す手が順に5個、2個、2個なら、2番目の候補が残ります。比較に < を使っているため、同数のときは先に選んだ手を維持します。初期盤面では黒の4候補が同じ評価になり、先頭の [2, 3] を選びます。

> 先読みを追加するときは、remaining_time と move_time_limit の短いほうが応答期限です。最初に合法手を一つ確保し、時間に余裕がある間だけ次の候補を調べると、途中で探索を切り上げられます。

## 固定盤面で動作を確かめる

次のコードを bot.js と同じ場所に check_bot.js として保存し、PowerShellで node check_bot.js を実行します。前のページの戦略で3つの盤面を通過すると OK と表示されます。

```javascript
const assert = require("node:assert/strict");
const { chooseMove } = require("./bot.js");
const { legalMoves, applyMove } = require("./reversi.js");

function newBoard(value) {
    return Array.from({ length: 8 }, () => Array(8).fill(value));
}

const board = newBoard(0);
board[3][3] = board[4][4] = 2;
board[3][4] = board[4][3] = 1;
const moves = legalMoves(board, 1);
assert.deepEqual(moves, [[2, 3], [3, 2], [4, 5], [5, 4]]);
assert.deepEqual(chooseMove({ board, player: 1 }), [2, 3]);
const after = applyMove(board, 1, [2, 3]);
assert.equal(after[3][3], 1);
assert.equal(board[3][3], 2);

const corner = newBoard(0);
corner[0][4] = corner[7][5] = 1;
corner[0][5] = corner[7][6] = 2;
assert.deepEqual(legalMoves(corner, 1), [[0, 6], [7, 7]]);
assert.deepEqual(chooseMove({ board: corner, player: 1 }), [7, 7]);

const stuck = newBoard(1);
stuck[0][1] = 2;
stuck[0][2] = 0;
assert.deepEqual(legalMoves(stuck, 1), [[0, 2]]);
assert.equal(chooseMove({ board: stuck, player: 2 }), null);
console.log("OK");
```

### 失敗した行から原因を絞る

初期盤面では、着手後に元の盤面が変わっていないかも確認します。角の局面で [0, 6] を選ぶ場合は、角に絞る処理を見直します。最後の局面は白だけがパスです。

このテストでは board と player を渡します。戦略を変えたら初手や角の期待値を見直し、時間を使う場合はテストの要求にも時間の項目を加えてください。

## 提出するZIPで対局する

### 1　作業フォルダーでZIPを作る

PowerShellで次の2行を実行します。作ったZIPを開き、最上位に3ファイルが並んでいることを確認します。check_bot.js は手元のテスト用です。

```powershell
$files = 'player.json', 'bot.js', 'reversi.js'
Compress-Archive -LiteralPath $files -DestinationPath bot_js_v1.zip
```

```text
bot_js_v1.zip
├── bot.js
├── reversi.js
└── player.json
```

自作のファイルを追加したら $files にも追記します。改良するごとに bot_js_v2.zip のように名前を変えると、棋譜から使用した版を追えます。

### 2　基準ボットと黒白を入れ替えて試す

ReversiHost.exe の「黒 ZIP」に bot_js_v1.zip、「白 ZIP」に sample_player_js.zip を指定します。JavaScript同士なら「Python」欄は空欄で対局できます。「対局開始」を押し、終局後は黒白を入れ替えて同じ時間設定でもう1局試します。

Python版と対戦する場合は、相手に sample_player.zip を指定します。「Python」欄には、次のコマンドで確認した python.exe のパスを入力します。

```powershell
python -c "import sys; print(sys.executable)"
```

「棋譜を開く」で角を取った手番の一手前に戻り、他の候補と見比べましょう。提出前の確認では、基準ボットとの1局を反則や時間切れなく完走できれば、勝敗は問いません。

### 3　エラーを切り分ける

**提出エラー**　ZIPの階層、node --version の結果、require のファイル名を確認します。Node.jsの導入後は本体を起動し直します。準備完了の期限は既定で10秒です。

**反則**　bot.js の標準出力は通信専用です。診断には console.error を使います。座標の行と列が逆になっていないか、合法手があるときに null を返していないかも確認します。

**時間切れ**　既定は1手3秒、各プレイヤーの持ち時間は120秒です。パスも計測されます。探索が長引く場合は、読む手数や調べる候補数を減らして試します。

> 生成AIには bot.js と reversi.js を添え、「Node.jsの標準機能で chooseMove を改良してください」と依頼します。仕様書を添付する場合は、末尾のPython用の依頼例をJavaScript向けに読み替えるよう伝えます。
