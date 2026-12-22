# リバーシAI演習

Windows 用の対局ホストと、Python・JavaScript・C# のプレイヤーを使ってリバーシの戦略を試す社内演習です。

**[参加者用の軽量版キットをダウンロード（ZIP）](https://github.com/garahatirou/reversi-ai/raw/refs/heads/main/Release/reversi-starter-kit-light.zip)**

ZIPを右クリックして「すべて展開」を選び、展開先の「はじめに.txt」を開いてください。棋譜はそのまま再生できます。基準ボットはPython 3.12版とJavaScript（Node.js）版から選べます。角優先と先読み型はPython版です。

## 軽量版を使う

Windows 10 バージョン 1903 以降と Windows 11 では、標準搭載の .NET Framework 4.8 以上を利用できます。配布に必要なホストのファイルは `Release/Light/ReversiHost.exe` だけです。棋譜の閲覧には Python も Node.js も不要です。対局時は選んだプレイヤーに応じて実行環境を用意してください。

開発者は Windows で .NET SDK を使い、次の順にビルドします。検証には下記のサンプル ZIP と Python が必要です。

```powershell
dotnet build ReversiHost.Light -c Release
dotnet build HostChecks.Light -c Release
.\HostChecks.Light\bin\Release\net48\HostChecks.exe sample_player.zip (Get-Command python.exe).Source
```

## 参加者用の配布ZIP

軽量版のビルド後にプロジェクト直下で `python starter-kit/package.py` を実行すると、`Release/reversi-starter-kit-light.zip` が作成されます。通常版も発行済みなら `python starter-kit/package.py --all` で通常版・軽量版・仕様書の各ZIPを配布資料にも出力します。入門資料は `配布資料/リバーシを自分の作戦で打ってみよう.pdf` があればPDFを、なければMarkdown版を収録します。

## 従来版のビルドとサンプルの作成

Windows x64 で .NET SDK と Python 3 を用意し、プロジェクト直下の PowerShell で実行します。対局ホストは .NET 8、検証用の HostChecks は .NET 10 を対象としています。

```powershell
dotnet publish ReversiHost -c Release -o Release
Compress-Archive -Path sample_player/*.py,sample_player/player.json -DestinationPath sample_player.zip
.\Release\ReversiHost.exe
```

黒と白の両方に作成した ZIP を指定するとサンプル同士が対局します。片方を空欄にすると、その色を人間が操作できます。

## 動作確認

上記の ZIP を作成後、次のコマンドで対局やエラー処理を検証できます。

```powershell
dotnet run --project HostChecks -- sample_player.zip (Get-Command python.exe).Source
```

## プレイヤーと資料

- [Python サンプル](sample_player/) と [JavaScript サンプル](sample_player_js/)
- [Python 強化版](strong_player/)、[C# 版 v2](strong_player_v2/)、[Python 版 v2](strong_player_v2_python/)
- [通信仕様 v0.4](reversi_interface_spec_v0.4.md) と [参加者向け資料・JSON 例](配布資料/)

配布物のうち、参加者用の軽量版ZIPだけをGitで管理しています。
