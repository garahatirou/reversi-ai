"""軽量版キットを作成。--all で通常版と仕様書セットも更新する。"""
import argparse
import shutil
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

kit = Path(__file__).resolve().parent
root = kit.parent
docs = root / "配布資料"
release = root / "Release"


def player(name, files):
    buffer = BytesIO()
    with ZipFile(buffer, "w", ZIP_DEFLATED) as archive:
        for filename in files:
            source = root / name / filename
            if name == "corner_player":
                source = kit / "corner_bot.py" if filename == "bot.py" else root / "sample_player" / filename
            archive.write(source, filename)
    return buffer.getvalue()


def add_interface(archive, prefix):
    name = "プレイヤーモジュール仕様_v0.4.md"
    archive.write(docs / name, prefix + name)
    for path in sorted((docs / "json-samples").glob("*.json")):
        archive.write(path, prefix + "json-samples/" + path.name)


def build(output, host):
    temporary = output.with_suffix(".tmp")
    with ZipFile(temporary, "w", ZIP_DEFLATED, compresslevel=9) as archive:
        archive.write(host, "ReversiHost.exe")
        for name in ("README.md", "はじめに.txt", "replays/01-baseline.json", "replays/02-corner.json"):
            archive.write(kit / name, name)
        for name in ("sample_player", "corner_player"):
            archive.writestr(f"players/{name}.zip", player(name, ["player.json", "bot.py", "reversi.py"]))
        archive.writestr("players/sample_player_js.zip", player("sample_player_js", ["player.json", "bot.js", "reversi.js"]))
        strong = "strong_player_v2_python"
        archive.writestr(f"players/{strong}.zip", player(strong, [
            "player.json", "bot.py", "board.py", "strategy.py", "search.py", "README.md"]))
        add_interface(archive, "資料/")
        for stem in ("プレイヤーモジュール作成ガイド", "プレイヤーモジュール作成ガイド_JavaScript版"):
            archive.write(docs / (stem + ".md"), "資料/" + stem + ".md")
            if (docs / (stem + ".pdf")).exists():
                archive.write(docs / (stem + ".pdf"), "資料/" + stem + ".pdf")
        guide = docs / "リバーシAI演習_参加者ガイド.pdf"
        if not guide.exists():
            guide = guide.with_suffix(".rtf")
        archive.write(guide, guide.name)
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
    parser = argparse.ArgumentParser()
    parser.add_argument("--all", action="store_true")
    args = parser.parse_args()
    light = release / "reversi-starter-kit-light.zip"
    build(light, release / "Light/ReversiHost.exe")
    shutil.copyfile(light, docs / light.name)
    if args.all:
        build(docs / "reversi-starter-kit.zip", release / "ReversiHost.exe")
        interface = docs / "reversi-player-interface-v0.4.zip"
        with ZipFile(interface.with_suffix(".tmp"), "w", ZIP_DEFLATED) as archive:
            add_interface(archive, "")
        interface.with_suffix(".tmp").replace(interface)
