# Microsoft Store への出し方

## 最初の1回

1. [Partner Center](https://partner.microsoft.com/dashboard) の「アプリとゲーム」→「新しい製品」→「MSIX または PWA アプリ」で、名前 `WaftLeaf` を予約する
2. 「製品管理」→「製品 ID」の Package/Identity/Publisher（`CN=` で始まる値）を、`packaging/publisher.local` に1行で書く。このファイルは Git に入らない

## 出すたびに

1. `Directory.Build.props` の `<Version>` を上げて `main` に入れる（Store は前より大きい版しか受け付けない）
2. `main` の CI がすべて成功したら、確かめ終えたものを受け取り、発行者だけを差し替える（Mac でも Windows でもよい）

   ```sh
   mkdir -p dist/upload
   gh run download <CI の番号> -n msix-x64 -D dist/x64
   python3 packaging/identify.py dist/x64/v1.msix dist/upload/WaftLeaf-v<版>-store-x64.msix
   ```

   出すのは x64 だけ。Arm の Windows 11 では、x64 のまま動く

3. できたものを Partner Center の「パッケージ」に上げる。署名は、受け付けた後に Microsoft が行う
4. 下の文面を入れて申請する。毎回、次の3つも入っているか確かめる（どれも必須）
   - **価格**: 無料。試用版はなし
   - **年齢区分**: 質問にすべて答える。暴力・性的表現・賭け事・課金・利用者どうしのやり取り・位置情報・個人情報の共有は、どれも「なし」
   - **スクリーンショット**: 1枚以上（4枚以上を推奨）。PNG、1366×768 以上、50 MB 以下。CI の成果物 `use-x64` に、そのまま使える `store-` で始まる画像が入っている（1600×900）

## 申請に入れる文面

- カテゴリ: 仕事効率化
- プライバシーポリシー: `https://github.com/sasuke-pk10/WaftLeaf/blob/main/PRIVACY.md`
- Web サイトとサポートの連絡先: 任意なので、いまは空にしておく
- 個人情報の質問: 「Yes」。集めていないが、`runFullTrust` を使うアプリはプライバシーポリシーが必須で、「Yes」にしないと URL を入れられない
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
> ・隠した付箋は、画面の端に紙の色のしおりで残ります。カーソルを乗せれば中身が見え、クリックで元の場所へ。Alt+Shift+A なら、矢印で選んで Enter で出せます
> ・箇条書き、番号、チェック、見出し。マークダウンの印で見た目が整い、コピーすれば書いたままの文字になります
> ・一覧（Alt+Shift+W）から、検索、並べ替え、出し入れ。キーボードだけで使えます
> ・剥がした付箋はゴミ箱に 12時間。間違えても元に戻せます（1時間から7日まで選べます）
> ・紙は6色。明るい紙と暗い紙があります
> ・付箋を出す・隠すなどのショートカットは変えられます。紙の色もキーボードで変えられます（Ctrl+E）
> ・付箋の枚数に上限はありません
>
> 付箋はこの PC の中だけに保存され、どこにも送りません。

### この版の新しい点（1.1.0）

初めての公開では、この欄を空にする。1.0.0 は公開していないので、1.1.0 でも入れない。

> ・初めて入れたときに、触って覚える短い案内が出るようになりました
> ・箇条書き、番号、チェックが Enter で続くようになりました。Tab で入れ子にできます
> ・見出し、太字、コードなど、マークダウンの印を付けた所の見た目が整います。文字はそのままなので、コピーしても崩れません
> ・何も選ばずに Ctrl+C を押すと、付箋を丸ごとコピーします
> ・Alt+Shift+A でしおりを開き、矢印で選んで Enter で付箋を出せます
> ・Alt+Shift+Z を続けて押すと、隠した付箋を新しい順に出せます

### 機能（箇条書き欄）

- どこからでもショートカットで呼び出し
- めくれて舞う、紙の動き
- キーボードだけで使える一覧と検索
- 元に戻せるゴミ箱
- Enter で続く箇条書きとチェック
- 明るい紙と暗い紙の6色

### 検索キーワード

メモ / ふせん / 付箋アプリ / ショートカット / デスクトップ / 最前面

7つまで。ほかの会社の製品名は、一般的な言葉に見えても入れない（「sticky notes」は Microsoft の製品名にあたる。ポリシー 10.1.3）

### runFullTrust の理由（500字まで。パッケージを上げると「申請オプション」に欄が出る）

```text
WaftLeaf is a Win32 desktop sticky notes app (.NET, Avalonia) packaged as MSIX. It runs as a full-trust process to:
- register global hotkeys (RegisterHotKey) to add a note or open the list from any app
- show topmost, transparent windows for notes and animations
- show a system tray icon with a menu
It installs no system-wide hooks and reads no input meant for other apps. One hook, limited to its own UI thread, keeps focus in the note being typed. No admin rights. Notes stay on this PC.
```

### 審査員向けメモ

```text
WaftLeaf is a desktop sticky notes app. The user interface is in Japanese.

Why runFullTrust is required:
WaftLeaf is a Win32 desktop app built with .NET and Avalonia. It registers global hotkeys (RegisterHotKey), keeps note windows above other windows, and runs a system tray icon. It installs no system-wide hooks and does not read input meant for other apps. One hook (WH_CBT), limited to its own UI thread, keeps focus in the note being typed when another WaftLeaf window is clicked. It does not require administrator rights.

Startup task:
"WaftLeafStartup" is declared with Enabled="false". Users can turn it on in the app's settings or in Windows Settings > Apps > Startup.

Updates and network:
The app makes no network calls of its own. It only uses Windows.Services.Store.StoreContext to check for an update and installs it after the user presses "更新して再起動" (Update and restart). No data is collected.

How to test:
1. Launch WaftLeaf. A welcome note appears near the top right of the screen. On the first launch only, a short guide also appears at the bottom center. It moves on when you press the keys it shows, or press 代わりにやる to let the app do it. 次へ goes to the next page, and × closes the guide.
2. Press Alt+Shift+S in any app to add a note, and type.
3. Press Ctrl+W to hide it, then Alt+Shift+Z to bring it back.
4. Press Ctrl+D, then Enter, to peel it off. It moves to the trash.
5. Press Alt+Shift+W to open the list. The tabs are Notes, Trash and Settings.
6. Right-click the tray icon and choose 終了 to quit.
```
