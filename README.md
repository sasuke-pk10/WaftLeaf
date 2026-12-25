<div align="center">

<img src="packaging/store-logo-300.png" width="112" alt="">

# WaftLeaf

**ショートカットひとつで呼び出せる、葉のような付箋。**

Windows 10 / 11 · 無料 · Microsoft Store で審査中

<img src="docs/images/demo.gif" width="720" alt="付箋を出して書き、色を変え、しおりにしまい、また出して、最後に剥がす様子">

</div>

どのアプリを使っていても、`Alt+Shift+S` で紙の付箋がふわりと貼られ、そのまま書き始められます。
いらなくなったら剥がすだけ。紙はめくれて、葉のように舞い落ちます。隠しても剥がしても、すぐ元のアプリに戻ります。

## できること

<table>
<tr>
<td width="50%" valign="top">
<img src="docs/images/bookmarks.png" alt="画面の左端に、隠した付箋のしおりが並んでいる">
<h4>隠した付箋は、しおりになる</h4>
画面の端に、紙の色で細く残ります。カーソルを乗せると中身が見え、クリックで元の場所へ。
</td>
<td width="50%" valign="top">
<img src="docs/images/board.png" alt="一覧に付箋がカードで並んでいる">
<h4>一覧は、キーボードだけで</h4>
<code>Alt+Shift+W</code> で開いて、検索、並べ替え、出し入れ、片付けまで。
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="docs/images/dark.png" alt="暗い画面に、深い色の付箋が並んでいる">
<h4>暗い紙でも、色で見分けられる</h4>
紙は6色。明るい紙と暗い紙を、Windows の設定に合わせて切り替えます。
</td>
<td width="50%" valign="top">
<h4>ほかにも</h4>
<ul>
<li>いつも一番手前。邪魔なときは <code>Alt+Shift+Q</code> でまとめて隠せます</li>
<li>書いたものは自動で保存されます</li>
<li>剥がした付箋はゴミ箱に 12時間。1時間・24時間・7日にも変えられます</li>
<li>ショートカットはすべて変えられます</li>
<li>付箋の枚数に上限はありません</li>
<li>新しい版が出たら、更新するか確かめるお知らせが出ます</li>
</ul>
</td>
</tr>
</table>

## キーの一覧

**どのアプリを使っていても**

| したいこと | キー |
| --- | --- |
| 新しい付箋を出す | `Alt+Shift+S`（タスクトレイのアイコンを左クリックでも） |
| 一覧を開く・閉じる | `Alt+Shift+W` |
| 全部隠す・出す | `Alt+Shift+Q` |
| 最後に使った付箋へ | `Alt+Shift+Z`（お知らせが出ているときは、先にお知らせへ移り、`Enter` か `Esc` で答えられます） |

**付箋に書いている間**

| したいこと | キー |
| --- | --- |
| この付箋を隠す | `Ctrl+W` |
| この付箋を剥がす | `Ctrl+D`、`Enter` で確定、`Esc` でやめる |
| 紙を次の色に変える | `Ctrl+E` |
| 次の付箋へ | `Ctrl+Tab` |

## 付箋はどこに保存される？

**この PC の中だけです。** WaftLeaf が付箋の中身をどこかへ送ることはありません。通信は、Microsoft Store を通じた更新の確認だけで、自動の確認は設定で切れます。

- 剥がした付箋は、ゴミ箱に残る時間が過ぎるか、ゴミ箱を空にすると一覧から消えます
- 万一に備えた控えを、使った日ごとに新しい3つまで残します。消した付箋も、控えが入れ替わるまではそこに残ります
- 保存ファイルは暗号化していません。パスワードなどは書かないでください
- アンインストールすると、付箋も控えもすべて消えます。残したいときは、設定の「付箋を書き出す」を使ってください（書き出したファイルを読み込むことはできません）

くわしくは[プライバシーポリシー](PRIVACY.md)にあります。

## 知っておくと便利なこと

- PC を起動した後は、WaftLeaf を起動するまで付箋もショートカットも出ません。いつも使うなら、設定で「自動起動」を入れてください
- しおりは左端に出ます。左隣にモニターがあるときは右端、両隣にあるときは一番外側の端です。設定で左か右に決めることもでき、上下に引いて動かせます
- 画面とメニューは日本語だけです

動作環境: Windows 10 バージョン 2004 以降、または Windows 11（x64）

困ったときは [SUPPORT.md](SUPPORT.md) をどうぞ。

## 開発

.NET 10 と [Avalonia](https://avaloniaui.net/) で作っています。.NET 10 SDK があれば、Windows でも Mac でも動かせます。Mac では見た目と動きだけを確かめられます（自動起動と更新は Windows のみ）。

```sh
WAFTLEAF_DATA=/tmp/waftleaf dotnet run --project src/App -f net10.0   # 普段の付箋に触れずに試す
dotnet test tests/Core.Tests
./tools/test-ui.sh                                                    # 画面の試験
```

| 場所 | 中身 |
| --- | --- |
| `src/Core` | 付箋と設定の中身、保存、更新の流れ |
| `src/App` | 画面と動き。`Desk` が付箋への操作の入口、`Shell` がキー・一覧・お知らせをつなぐ |
| `tests/E2E` | 入れたアプリを実際のキーとマウスで使う試験。GitHub Actions の Windows で動かす |
| `design` | デザインの原案と仕様。`design/icon` を変えたら `tools/build-icons.py` で画像を作り直す |
| [`docs/store.md`](docs/store.md) | Microsoft Store への出し方 |

上の画像と動きも、`tests/E2E` が Windows で撮ったものです。

同梱している書体とライブラリのライセンスは [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) にあります。
