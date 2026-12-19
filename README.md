# リバーシAI演習

Windows 用の対局ホストと、Python・JavaScript・C# のプレイヤーを使ってリバーシの戦略を試す社内演習です。

## 対局を始める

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

配布用 ZIP、PDF、ビルド済みの実行ファイルは管理対象外です。
