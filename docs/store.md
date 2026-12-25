# Microsoft Store への出し方

## 最初の1回

1. [Partner Center](https://partner.microsoft.com/dashboard) の「アプリとゲーム」→「新しい製品」→「MSIX または PWA アプリ」で、名前 `WaftLeaf` を予約する
2. 「製品管理」→「製品 ID」の3つの値を、GitHub の Settings → Secrets and variables → Actions → **Variables** に登録する

   | 変数 | Partner Center の項目 |
   | --- | --- |
   | `STORE_PACKAGE_NAME` | Package/Identity/Name |
   | `STORE_PUBLISHER` | Package/Identity/Publisher |
   | `STORE_PUBLISHER_DISPLAY_NAME` | Package/Properties/PublisherDisplayName |

## 出すたびに

1. `Directory.Build.props` の `<Version>` を上げて `main` に入れる（Store は前より大きい版しか受け付けない）
2. Actions の「Microsoft Store に出すファイルを作る」を実行し、できた `.msixbundle` を取得する
3. Partner Center の「パッケージ」にそのまま上げる。署名は、受け付けた後に Microsoft が行う
4. 下の文面を入れて申請する。毎回、次の3つも入っているか確かめる（どれも必須）
   - **価格**: 無料。試用版はなし
   - **年齢区分**: 質問にすべて答える。暴力・性的表現・賭け事・課金・利用者どうしのやり取り・位置情報・個人情報の共有は、どれも「なし」
   - **スクリーンショット**: 1枚以上（4枚以上を推奨）。PNG、1366×768 以上、50 MB 以下。CI の成果物 `use-x64` に、そのまま使える `store-1-desk.png` などが入っている（1920×1080）

## 申請に入れる文面

- カテゴリ: 仕事効率化
- プライバシーポリシー: `https://github.com/sasuke-pk10/WaftLeaf/blob/main/PRIVACY.md`
- サポート: `https://github.com/sasuke-pk10/WaftLeaf/blob/main/SUPPORT.md`
- 個人情報: 使わない
- 「Windows が自動バックアップで OneDrive に含めてよい」は外す（付箋をこの PC の外へ出さないという説明と合わせる）
- 300×300 のロゴ: `packaging/store-logo-300.png`

### 短い説明

> ショートカットひとつで呼び出せる、葉のような付箋。

### 説明

> 思いついたら Alt+Shift+S。どのアプリを使っていても、紙の付箋がふわりと貼られて、そのまま書き始められます。
>
> 書き終えたら Ctrl+W で隠す。もういらなければ Ctrl+D と Enter で剥がす。剥がした紙はめくれて、葉のように舞い落ちます。どちらも済んだら、すぐ元のアプリに戻ります。
>
> ・いつも一番手前。邪魔なときは Alt+Shift+Q で全部まとめて隠せます
> ・隠した付箋は、画面の端に紙の色のしおりで残ります。カーソルを乗せれば中身が見え、クリックで元の場所へ
> ・一覧（Alt+Shift+W）から、検索、並べ替え、出し入れ。キーボードだけで使えます
> ・剥がした付箋はゴミ箱に 12時間。間違えても元に戻せます（1時間から7日まで選べます）
> ・紙は6色。明るい紙と暗い紙があります
> ・ショートカットはすべて変えられます。紙の色もキーボードで変えられます（Ctrl+E）
> ・付箋の枚数に上限はありません
>
> 付箋はこの PC の中だけに保存され、どこにも送りません。

### 機能（箇条書き欄）

- どこからでもショートカットで呼び出し
- めくれて舞う、紙の動き
- キーボードだけで使える一覧と検索
- 元に戻せるゴミ箱
- 明るい紙と暗い紙の6色

### 検索キーワード

付箋 / メモ / ふせん / sticky notes / ショートカット / デスクトップ / 最前面

### 審査員向けメモ

```text
WaftLeaf is a desktop sticky notes app. The user interface is in Japanese.

Why runFullTrust is required:
WaftLeaf is a Win32 desktop app built with .NET and Avalonia. It registers global hotkeys (RegisterHotKey), keeps note windows above other windows, and runs a system tray icon. It does not install hooks, does not read input meant for other apps, and does not require administrator rights.

Startup task:
"WaftLeafStartup" is declared with Enabled="false". Users can turn it on in the app's settings or in Windows Settings > Apps > Startup.

Updates and network:
The app makes no network calls of its own. It only uses Windows.Services.Store.StoreContext to check for an update and installs it after the user presses "更新して再起動" (Update and restart). No data is collected.

How to test:
1. Launch WaftLeaf. A welcome note appears near the top right of the screen.
2. Press Alt+Shift+S in any app to add a note, and type.
3. Press Ctrl+W to hide it, then Alt+Shift+Z to bring it back.
4. Press Ctrl+D, then Enter, to peel it off. It moves to the trash.
5. Press Alt+Shift+W to open the list. The tabs are Notes, Trash and Settings.
6. Right-click the tray icon and choose 終了 to quit.
```
