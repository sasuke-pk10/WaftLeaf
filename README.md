# WaftLeaf

ショートカットひとつで呼び出せる、葉のような付箋。Windows 10 / 11 用。

紙を貼るように出て、剥がすと風に乗って舞っていきます。いつも画面の一番手前にあり、使わないときはまとめて隠せます。

## 使い方

| したいこと | キー |
| --- | --- |
| 新しい付箋を出す | `Alt+Shift+S`（タスクトレイのアイコンを左クリックでも） |
| 一覧を開く・閉じる | `Alt+Shift+W` |
| 全部隠す・出す | `Alt+Shift+Q` |
| 最後に使った付箋へ | `Alt+Shift+Z` |
| 次の付箋へ | 付箋に書いている間に `Ctrl+Tab` |
| この付箋を隠す | 付箋に書いている間に `Ctrl+W` |
| この付箋を剥がす | 付箋に書いている間に `Ctrl+D`、`Enter` で確定、`Esc` でやめる |

キーはすべて設定で変えられます。

- 書いたものは自動で保存されます
- 剥がした付箋は、一覧の「ゴミ箱」に 12時間残ります（1時間・24時間・7日にも変えられます）
- 紙は6色。明るい紙と暗い紙を、Windows の設定に合わせて切り替えます
- 付箋の枚数に上限はありません
- 付箋はこの PC の中だけにあります。アンインストールすると消えるので、残したいときは設定の「付箋を書き出す」を使ってください

動作環境: Windows 10 バージョン 2004 以降、または Windows 11（x64 / Arm64）

[プライバシーポリシー](PRIVACY.md) · [困ったとき](SUPPORT.md)

## 開発

.NET 10 SDK があれば、Windows でも Mac でも動かせます。Mac では見た目と動きだけを確かめられます（どこでも効くキー、自動起動、更新は Windows のみ）。

```sh
WAFTLEAF_DATA=/tmp/waftleaf dotnet run --project src/App -f net10.0   # 普段の付箋に触れずに試す
dotnet test tests/Core.Tests
./tools/test-ui.sh                                                    # 画面の試験
```

- `src/Core` 付箋と設定の中身、保存、更新の流れ
- `src/App` 画面と動き。`Desk` が付箋への操作の入口、`Shell` がキー・一覧・お知らせをつなぐ
- `tests/E2E` 入れたアプリを実際のキーとマウスで使う試験。GitHub Actions の Windows で動かす
- `design` デザインの原案と仕様。`design/icon` を変えたら `tools/build-icons.py` で画像を作り直す
- Microsoft Store への出し方は [docs/store.md](docs/store.md)

同梱している書体とライブラリのライセンスは [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) にあります。
