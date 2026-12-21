"""ビルド済みの軽量版と参加者用ファイルだけをまとめる。"""
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

kit = Path(__file__).resolve().parent
root = kit.parent
docs = root / "配布資料"
release = root / "Release"
output = release / "reversi-starter-kit-light.zip"


def player(name, files):
    buffer = BytesIO()
    with ZipFile(buffer, "w", ZIP_DEFLATED) as archive:
        for filename in files:
            source = root / name / filename
            if name == "corner_player":
                source = kit / "corner_bot.py" if filename == "bot.py" else root / "sample_player" / filename
            archive.write(source, filename)
    return buffer.getvalue()


def build():
    temporary = output.with_suffix(".tmp")
    with ZipFile(temporary, "w", ZIP_DEFLATED, compresslevel=9) as archive:
        archive.write(release / "Light/ReversiHost.exe", "ReversiHost.exe")
        for name in ("README.md", "はじめに.txt", "replays/01-baseline.json", "replays/02-corner.json"):
            archive.write(kit / name, name)
        for name in ("sample_player", "corner_player"):
            archive.writestr(f"players/{name}.zip", player(name, ["player.json", "bot.py", "reversi.py"]))
        strong = "strong_player_v2_python"
        archive.writestr(f"players/{strong}.zip", player(strong, [
            "player.json", "bot.py", "board.py", "strategy.py", "search.py", "README.md"]))
        for name in ("プレイヤーモジュール仕様_v0.4.md", "プレイヤーモジュール作成ガイド.md"):
            archive.write(docs / name, "資料/" + name)
        for path in sorted((docs / "json-samples").glob("*.json")):
            archive.write(path, "資料/json-samples/" + path.name)
        intro = docs / "リバーシを自分の作戦で打ってみよう.pdf"
        if not intro.exists():
            intro = docs / "reversi-intro.md"
        archive.write(intro, intro.name)
    with ZipFile(temporary) as archive:
        if archive.testzip() is not None:
            raise ValueError("配布ZIPの検証に失敗しました。")
    temporary.replace(output)
    print(output)


if __name__ == "__main__":
    build()
