# WaftLeaf のアイコン

緑の付箋の束の左上に、文字の書かれた黄色い付箋が1枚、葉の形で浮いている。

- `icon.svg` 48px 以上。文字の線は3本
- `icon-32.svg` `icon-24.svg` 線がつぶれないよう2本に減らした版
- `icon-16.svg` 線を省いた版
- `tray.svg` トレイ用の単色。アプリの中の印（`Theme.axaml` の `LeafIcon`）も同じ輪郭

変えたら `python3 tools/build-icons.py` で画像を作り直す。
