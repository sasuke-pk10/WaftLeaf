#!/usr/bin/env python3
"""MSIX の発行者だけを差し替える。追加の道具は要らず、Mac でも動く。

使い方: python3 packaging/identify.py <元の .msix> <出力する .msix> [--publisher CN=...]

--publisher を省くと、Git に入れない packaging/publisher.local の1行目を使う。
AppxManifest.xml と、そのハッシュのほかは1バイトも変えない。だから、CI が Windows で確かめた中身のまま Store に出せる。
"""

import argparse
import base64
import hashlib
import re
import zipfile
from pathlib import Path
from xml.etree import ElementTree
from xml.sax.saxutils import quoteattr

BLOCK = 64 * 1024
MANIFEST, MAP = "AppxManifest.xml", "AppxBlockMap.xml"


def replace_once(pattern, new, text):
    text, count = re.subn(pattern, lambda _: new, text, flags=re.S)
    assert count == 1, f"{pattern} が {count} か所ある"
    return text


def blocks(data):
    return [base64.b64encode(hashlib.sha256(data[at:at + BLOCK]).digest()).decode() for at in range(0, len(data), BLOCK)]


def identify(source, target, publisher):
    with zipfile.ZipFile(source) as old, zipfile.ZipFile(target, "w") as new:
        assert "AppxSignature.p7x" not in old.namelist(), "署名済みのものは差し替えられない"
        manifest = replace_once(r'(?<=\s)Publisher="[^"]*"', f"Publisher={quoteattr(publisher)}", old.read(MANIFEST).decode("utf-8-sig")).encode()
        entry = "".join([f'<File Name="{MANIFEST}" Size="{len(manifest)}" LfhSize="{30 + len(MANIFEST)}">', *(f'<Block Hash="{h}"/>' for h in blocks(manifest)), "</File>"])
        block_map = replace_once(rf'<File Name="{MANIFEST}".*?</File>', entry, old.read(MAP).decode("utf-8-sig")).encode()
        changed = {MANIFEST: manifest, MAP: block_map}

        entries = sorted(old.infolist(), key=lambda i: i.header_offset)
        ends = [i.header_offset for i in entries[1:]] + [old.start_dir]
        for info, end in zip(entries, ends):
            if info.filename in changed:
                made = zipfile.ZipInfo(info.filename, info.date_time)
                made.create_system = 0
                new.writestr(made, changed[info.filename])
                continue
            # 圧縮し直すとハッシュの一覧と合わなくなるので、元のバイト列のまま写す
            old.fp.seek(info.header_offset)
            info.header_offset, info.extra = new.start_dir, b""
            new.fp.seek(new.start_dir)
            new.fp.write(old.fp.read(end - old.fp.tell()))
            new.start_dir = new.fp.tell()
            new.filelist.append(info)
            new.NameToInfo[info.filename] = info


def check(package, publisher):
    """できたものを開き直し、すべての中身がハッシュの一覧と合うか確かめる。"""
    with zipfile.ZipFile(package) as made:
        listed = {f.get("Name").replace("\\", "/"): f for f in ElementTree.fromstring(made.read(MAP)).iterfind("{*}File")}
        # ZIP の中の名前は、空白などが %20 の形になっている
        names = {re.sub("%([0-9A-Fa-f]{2})", lambda m: chr(int(m[1], 16)), n): n for n in made.namelist()}
        assert set(names) - {MAP, "[Content_Types].xml"} == set(listed), "ハッシュの一覧と中身のファイルが違う"
        for name, file in listed.items():
            assert [b.get("Hash") for b in file.iterfind("{*}Block")] == blocks(made.read(names[name])), f"{name} のハッシュが違う"
        identity = ElementTree.fromstring(made.read(MANIFEST)).find("{*}Identity")
        assert identity.get("Publisher") == publisher
        return identity.attrib, len(listed)


def main():
    args = argparse.ArgumentParser()
    args.add_argument("source", type=Path)
    args.add_argument("target", type=Path)
    args.add_argument("--publisher")
    args = args.parse_args()
    publisher = args.publisher or (Path(__file__).parent / "publisher.local").read_text("utf-8").splitlines()[0].strip()
    identify(args.source, args.target, publisher)
    identity, count = check(args.target, publisher)
    print(f"{args.target}  {identity['Name']} {identity['Version']} {identity['ProcessorArchitecture']}  {count} files  {args.target.stat().st_size / 1e6:.1f} MB")


main()
