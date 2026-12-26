using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Forms;

// 入れた WaftLeaf を、人と同じようにキーとマウスで使って確かめる。
// 使い方: E2E <パッケージファミリー名> <first|updated|store|demo> <出力先>
// first は新しく入れた直後、updated は新しい版を上書きした直後に実行する。
// store は Store に載せる画像を撮り、demo は README に載せる動きを見せる（録画は CI が行う）。

Win.SetProcessDpiAwarenessContext(-4);
// サーバー版の Windows では切られていることがあり、そのままだと動きを確かめられない
Console.WriteLine($"    Windows のアニメーション設定: {(Win.Animations ? "入" : "切。入れて試します")}");
Win.Animations = true;
var (family, stage, output) = (args[0], args[1], Directory.CreateDirectory(args[2]).FullName);
var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", family, "LocalCache", "Local", "WaftLeaf");
var failures = 0;
var shots = 0;

const string NoteTitle = "WaftLeaf 付箋", BoardTitle = "WaftLeaf";

// 「それまで使っていた別のアプリ」の役。画面いっぱいに置き、打鍵とクリックを数える
TextBox other = null!;
Form form = null!;
var clicks = 0;
var ready = new ManualResetEventSlim();
var ui = new Thread(() =>
{
    other = new TextBox { Multiline = true, Dock = DockStyle.Fill, Font = new("Segoe UI", 14), BorderStyle = BorderStyle.None };
    other.MouseDown += (_, _) => clicks++;
    form = new Form { Text = "Other app", WindowState = FormWindowState.Maximized, Controls = { other } };
    form.Shown += (_, _) => ready.Set();
    Application.Run(form);
}) { IsBackground = true };
ui.SetApartmentState(ApartmentState.STA);
ui.Start();
ready.Wait();
Thread.Sleep(500);

try
{
    if (stage == "first") First(); else if (stage == "updated") Updated(); else if (stage == "store") Showcase(); else Demo();
}
catch (Exception e)
{
    failures++;
    Console.WriteLine($"NG  途中で止まりました: {e.Message}");
    Shot("stopped");
}
foreach (var f in new[] { "log.txt", "notes.json", "settings.json" })
    if (File.Exists(Path.Combine(data, f))) File.Copy(Path.Combine(data, f), Path.Combine(output, f), true);
Console.WriteLine(failures == 0 ? "すべて成功" : $"{failures} 件の失敗");
return failures == 0 ? 0 : 1;

void First()
{
    Tour();
    var launch = Stopwatch.StartNew();
    Launch();
    Check("初めての起動で、ようこその付箋が出る", () => Notes().Count == 1, 30000);
    Console.WriteLine($"    起動から付箋が見えるまで {launch.ElapsedMilliseconds} ms");
    Check("案内も出る", () => GuideSays("出す"));
    Thread.Sleep(1200);
    Shot("welcome");
    ClickOn(InGuide("次へ"));
    Check("「次へ」は、その場面だけを飛ばす", () => GuideSays("隠す"));
    var welcome = Notes()[0].Bounds;
    Win.Click(welcome.X + 60, welcome.Bottom - 60);
    Check("「ようこそ」を使っている", () => Notes()[0].Handle == Win.GetForegroundWindow());
    ClickOn(InGuide("案内を終える"));
    Check("「×」で案内が終わり、ようこその付箋は残る", () => Guide() is null && Notes().Count == 1);
    Win.Type("z");
    Check("「×」を押した後も、付箋に書き続けられる", () => Saved().Any(n => n.Text.Contains('z')));
    Check("付箋は Alt+Tab に並ばない（LiltSpace の管理からも外れる）", () => (Notes()[0].ExStyle & 0x80) != 0);

    UseOther();
    var layout = Win.LayoutOfForeground();
    var speed = Stopwatch.StartNew();
    Win.Keys(Win.Alt, Win.Shift, (byte)'S');
    Check("別のアプリを使っていても Alt+Shift+S で新しい付箋が出る", () => Notes().Count == 2);
    Console.WriteLine($"    押してから付箋のウィンドウが出るまで {speed.ElapsedMilliseconds} ms");
    Win.Type("hello");
    Check("出した直後から打った文字が付箋に入る", () => Saved().Any(n => n.Text == "hello"));
    Check("別のアプリには文字が漏れていない", () => Other() == "");
    Thread.Sleep(600);
    Shot("new-note");
    Check("Alt+Shift で入力言語が切り替わらない", () => Win.LayoutOfForeground() == layout);

    Win.Keys(Win.Ctrl, (byte)'W');
    Check("Ctrl+W で隠れる", () => Notes().Count == 1 && Saved().Any(n => n is { Text: "hello", Hidden: true }));
    Check("隠した付箋のしおりが、画面の左端に残る", () => Shelf() is { } s && s.Bounds.X == Screen.PrimaryScreen!.WorkingArea.X);
    Check("しおりを押せるのは、見えている細い所だけ", () => Shelf() is { } s && Win.At(s.Bounds.X + 5, s.Bounds.Y + 24) == s.Handle && Win.At(s.Bounds.X + 24, s.Bounds.Y + 24) != s.Handle);
    Console.WriteLine($"    しおり {Shelf()?.Bounds}");
    Check("隠すと、それまで使っていたアプリに戻る", () => Win.GetForegroundWindow() == Handle());
    Win.Type("abc");
    Check("そのまま続きを打てる", () => Other() == "abc");

    Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
    Check("Alt+Shift+Z で最後の付箋に戻れる", () => Notes().Count == 2 && Win.GetForegroundWindow() != Handle());
    Thread.Sleep(500);
    Win.Type("x");
    Check("戻った付箋の末尾に続けて書ける", () => Saved().Any(n => n.Text == "hellox"));

    var peeled = Notes().First(n => n.Handle == Win.GetForegroundWindow()).Bounds;
    Win.Keys(Win.Ctrl, (byte)'D');
    Thread.Sleep(600);
    Shot("ask-peel");
    Check("Ctrl+D では、まだ剥がれない", () => Saved().All(n => !n.Peeled));
    var before = clicks;
    Win.Keys(Win.Enter);
    Thread.Sleep(150);
    var returned = Win.GetForegroundWindow() == Handle();
    // 重なっている「ようこそ」の付箋に当たらない、左端を押す
    Win.Click(peeled.X + 26, peeled.Y + peeled.Height / 2);
    var flying = Win.Grab(peeled);
    Check("剥がれて舞っている紙は、下のアプリへのクリックを邪魔しない", () => clicks == before + 1);
    Thread.Sleep(900);
    Check("剥がした紙が舞うのが見える", () => Win.Difference(flying, Win.Grab(peeled)) > 0.05, 0);
    flying.Save(Path.Combine(output, "first-peeling.png"));
    Check("剥がすと、それまで使っていたアプリに戻る", () => returned, 0);
    Check("Enter で剥がれ、ゴミ箱に入る", () => Saved().Any(n => n is { Text: "hellox", Peeled: true }));
    Thread.Sleep(900);

    Win.Keys(Win.Alt, Win.Shift, (byte)'W');
    Check("Alt+Shift+W で一覧が開く", () => Board() is not null);
    Thread.Sleep(700);
    Shot("board");
    Win.Keys(Win.Ctrl, Win.Tab);
    Thread.Sleep(500);
    Shot("trash");
    Win.Keys(Win.Enter);
    Check("ゴミ箱で Enter を押すと元に戻る", () => Saved().Any(n => n is { Text: "hellox", Peeled: false, Hidden: false }) && Notes().Count == 2);
    Check("元に戻しても、一覧の操作を続けられる", () => Win.GetForegroundWindow() == Board()?.Handle, 0);
    Check("一覧が画面からはみ出さない", () => Screen.PrimaryScreen!.WorkingArea.Contains(Board()!.Bounds), 0);

    Win.Keys((byte)Win.Ctrl, (byte)'3');
    Thread.Sleep(500);
    Shot("settings");
    var toggle = Element("自動起動");
    Check("自動起動は、はじめは切", () => Toggled(toggle) == ToggleState.Off && toggle.Current.IsEnabled);
    ((TogglePattern)toggle.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
    Check("自動起動を入れると、Windows に登録される", () => StartupState() == 2 && Toggled(toggle) == ToggleState.On);
    ((TogglePattern)toggle.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
    Check("切ると、登録も外れる", () => StartupState() is 0 or 1);

    Win.Keys(Win.Alt, Win.Shift, (byte)'W');
    Check("もう一度 Alt+Shift+W で一覧が閉じ、元のアプリに戻る", () => Board() is null && Win.GetForegroundWindow() == Handle());

    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    Check("Alt+Shift+Q で全部隠れる", () => Notes().Count == 0);
    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    Check("もう一度で全部出る", () => Notes().Count == 2);
    Thread.Sleep(600);

    var note = Notes()[0];
    // 「隠す」ボタンの上から引いても動かせる
    Win.Drag(new(note.Bounds.X + 180, note.Bounds.Y + 20), new(note.Bounds.X + 180 - 300, note.Bounds.Y + 220));
    Check("つかんで動かせ、場所が残る", () => Notes().Any(n => n.Handle == note.Handle && Math.Abs(n.Bounds.X - (note.Bounds.X - 300)) < 12)
        && Saved().Any(n => Math.Abs(n.X - (note.Bounds.X - 300)) < 12));

    ReturnsToLastUsed();
    ClosedByWindows();
    Tray();
    WritesAtOnce("一覧のボタンを押す", "boardbutton", () =>
    {
        Win.Keys(Win.Alt, Win.Shift, (byte)'W');
        Check("一覧が開く", () => Board()?.Handle == Win.GetForegroundWindow());
        Thread.Sleep(500);
        ClickOn(AutomationElement.FromHandle(Board()!.Handle).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button))
            .Cast<AutomationElement>().First(b => b.Current.Name.Contains("新しい付箋")));
    });
    Win.Keys(Win.Alt, Win.Shift, (byte)'W');
    Check("一覧へ戻れる", () => Board()?.Handle == Win.GetForegroundWindow());
    Win.Keys(Win.Alt, Win.Shift, (byte)'W');
    Check("一覧を閉じる", () => Board() is null);
    Lists();
    RightEdge();

    Launch();
    Check("もう一度起動しても、増えずに一覧が開く", () => Board() is not null && Process.GetProcessesByName("WaftLeaf").Length == 1);
    Win.Keys(Win.Esc);
    var app = Process.GetProcessesByName("WaftLeaf")[0];
    Console.WriteLine($"    使っているメモリ {app.WorkingSet64 / 1048576} MB（うち専有 {app.PrivateMemorySize64 / 1048576} MB）");
    UseOther();
    Thread.Sleep(3000);
    Dictionary<int, double> Threads() { app.Refresh(); return app.Threads.Cast<ProcessThread>().ToDictionary(t => t.Id, t => t.TotalProcessorTime.TotalMilliseconds); }
    var (cpu, threads) = (app.TotalProcessorTime, Threads());
    Thread.Sleep(5000);
    foreach (var (id, spent) in Threads().Select(t => (t.Key, t.Value - threads.GetValueOrDefault(t.Key))).OrderByDescending(t => t.Item2).Take(3)) Console.WriteLine($"    待機中に動いたスレッド {id}: {spent:0} ms");
    var idle = (app.TotalProcessorTime - cpu).TotalMilliseconds / 5000 * 100;
    Check($"何もしていない間は CPU を使わない（1コアの {idle:0.0}%）", () => idle < 3);

    // 更新した後も残っているかを見るための付箋
    UseOther();
    Win.Keys(Win.Alt, Win.Shift, (byte)'S');
    Check("更新の直前に付箋を足す", () => Notes().Count == 3);
    Win.Type("kept");
    Thread.Sleep(900);
}

void Updated()
{
    Launch();
    Check("更新した後も、付箋がすべて元どおり出る", () => Notes().Count == 3, 30000);
    Check("更新の直前に書いた文字が残っている", () => Saved().Any(n => n.Text == "kept") && Saved().Any(n => n.Text == "hellox"));
    Thread.Sleep(1000);
    Shot("after-update");
}

// 使っているアプリの代わりに、文字の行だけの書類を置く。返す関数で明暗を切り替える
Action<bool> Document()
{
    var night = false;
    Quit();
    if (!Win.Resize(1600, 900)) Console.WriteLine("    画面の大きさを変えられませんでした");
    form.Invoke(() =>
    {
        form.Controls.Clear();
        form.Text = "Document";
        form.WindowState = FormWindowState.Normal;
        form.WindowState = FormWindowState.Maximized;
        form.ShowIcon = false;
        form.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var page = new SolidBrush(night ? Color.FromArgb(0x38, 0x3E, 0x3A) : Color.White);
            using var line = new SolidBrush(night ? Color.FromArgb(0x4A, 0x51, 0x4C) : Color.FromArgb(0xDF, 0xE3, 0xDC));
            using var head = new SolidBrush(night ? Color.FromArgb(0x6B, 0x78, 0x6E) : Color.FromArgb(0xB9, 0xC4, 0xB6));
            e.Graphics.FillRectangle(page, 400, 40, 700, 900);
            e.Graphics.FillRectangle(head, 460, 95, 280, 22);
            for (var i = 0; i < 20; i++) e.Graphics.FillRectangle(line, 460, 155 + i * 34, i % 6 == 5 ? 320 : 580 - i * 37 % 90, 12);
        };
    });
    return on => form.Invoke(() =>
    {
        night = on;
        form.BackColor = on ? Color.FromArgb(0x2B, 0x30, 0x2C) : Color.FromArgb(0xE9, 0xEC, 0xE6);
        form.Invalidate();
    });
}

// README に載せる動き。出す、書く、色を変える、しおりにする、戻す、剥がす
void Demo()
{
    Document()(false);
    Seed("Light",
    [
        ("今日やること\n・見積もりの返信\n・図書館に本を返す", "wakaba", 90, 470, 270, 190, false),
        ("牛乳", "tsuyukusa", 1170, 320, 200, 150, false),
        ("自転車の空気を入れる", "usubeni", 100, 100, 250, 180, true),
    ]);
    Launch();
    Check("紹介用の付箋が並ぶ", () => Notes().Count == 2, 30000);
    Win.Move(760, 860);
    Thread.Sleep(2500);
    File.WriteAllText(Path.Combine(output, "demo-start.txt"), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());

    Win.Keys(Win.Alt, Win.Shift, (byte)'S');
    Thread.Sleep(1100);
    Win.Write("コーヒー豆を買う", 90);
    Thread.Sleep(800);
    Win.Keys(Win.Ctrl, (byte)'E');
    Thread.Sleep(1000);
    Win.Keys(Win.Ctrl, (byte)'W');
    Thread.Sleep(1600);
    Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
    Thread.Sleep(1500);
    Win.Keys(Win.Ctrl, (byte)'D');
    Thread.Sleep(900);
    Win.Keys(Win.Enter);
    Thread.Sleep(2600);
    Check("書いて、しおりにして、戻して、剥がすまでが済む", () => Notes().Count == 2 && Saved().Any(n => n.Peeled && n.Text == "コーヒー豆を買う"));
}

// 箇条書きの手助けと、隠した付箋を順に出すこと
void Lists()
{
    UseOther();
    var count = Notes().Count;
    List<string> Out() => [.. Saved().Where(n => n is { Hidden: false, Peeled: false }).Select(n => n.Text.ReplaceLineEndings("\n"))];
    const string list = "1. aa\n   1. bb\n2. cc";

    Win.Keys(Win.Alt, Win.Shift, (byte)'S');
    Check("箇条書き用の付箋が出る", () => Notes().Count == count + 1);
    Win.Write("1. aa", 20);
    Win.Keys(Win.Enter);
    Win.Keys(Win.Tab);
    Win.Write("bb", 20);
    Win.Keys(Win.Enter);
    Win.Keys(Win.Shift, Win.Tab);
    Win.Write("cc", 20);
    Check("Enter で番号が続き、Tab で入れ子になる", () => Out().Contains(list));
    Win.Keys(Win.Ctrl, (byte)'C');
    Check("選ばずにコピーすると、全文がそのまま写る", () => form.Invoke(() => Clipboard.GetText()).ReplaceLineEndings("\n") == list);
    Shot("list");
    Win.Keys(Win.Ctrl, (byte)'W');
    Check("箇条書きの付箋が隠れる", () => Notes().Count == count);
    foreach (var text in new[] { "second", "third" })
    {
        Win.Keys(Win.Alt, Win.Shift, (byte)'S');
        Check($"{text} の付箋が出る", () => Notes().Count == count + 1);
        Win.Write(text, 20);
        Check($"{text} が入る", () => Out().Contains(text));
        Win.Keys(Win.Ctrl, (byte)'W');
        Check($"{text} が隠れる", () => Notes().Count == count && Win.GetForegroundWindow() == Handle());
    }

    foreach (var text in new[] { "third", "second", list })
    {
        Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
        Check($"Alt+Shift+Z を続けて押すと、隠した付箋が1枚ずつ出る（{text[..5]}）", () => Out().Contains(text) && Out().Count == count + 1 && Notes().Count == count + 1
            && Notes().Any(n => n.Handle == Win.GetForegroundWindow()));
        Thread.Sleep(400);
    }
    Shot("leafed");
    Win.Keys(Win.Ctrl, (byte)'W');
    Check("順に出した後に隠すと、元のアプリに戻る", () => Notes().Count == count && Win.GetForegroundWindow() == Handle());

    Win.Keys(Win.Alt, Win.Shift, (byte)'A');
    Check("Alt+Shift+A でしおりが開き、キーを受け取る", () => Shelf() is { } s && s.Handle == Win.GetForegroundWindow() && s.Bounds.Width > 150);
    Win.Keys(Win.Esc);
    Check("Esc でやめると、元のアプリに戻ってしおりが細くなる", () => Win.GetForegroundWindow() == Handle() && Shelf() is { Bounds.Width: < 40 });
    Win.Keys(Win.Alt, Win.Shift, (byte)'A');
    Check("もう一度しおりを開ける", () => Shelf()?.Handle == Win.GetForegroundWindow());
    Win.Keys(Win.Down);
    Thread.Sleep(400);
    Shot("pick");
    Win.Keys(Win.Enter);
    Check("矢印で選んだ1枚だけが出て、そのまま書ける", () => Notes().Count == count + 1 && Out().Contains("third") && Notes().Any(n => n.Handle == Win.GetForegroundWindow()));
    Thread.Sleep(400);
    Win.Keys(Win.Ctrl, (byte)'W');
    Check("また隠せる", () => Notes().Count == count && Win.GetForegroundWindow() == Handle());

    for (var left = 3; left > 0; left--)
    {
        Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
        Check("片付ける付箋が出る", () => Notes().Count == count + 1 && Notes().Any(n => n.Handle == Win.GetForegroundWindow()));
        Thread.Sleep(500);
        Win.Keys(Win.Ctrl, (byte)'D');
        Thread.Sleep(500);
        Win.Keys(Win.Enter);
        Check("片付ける", () => Notes().Count == count && Win.GetForegroundWindow() == Handle());
    }
}

// 初めて入れた人と同じように、案内を最初から最後まで本物のキーで進む。終わったら、まだ入れていない状態へ戻す
void Tour()
{
    Launch();
    Check("初めての起動で、案内が手前に出る", () => GuideSays("出す") && Notes().Count == 1, 30000);
    UseOther();
    Win.Keys(Win.Alt, Win.Shift, (byte)'S');
    Check("案内どおりに付箋を出すと、次へ進む", () => GuideSays("隠す"));
    Check("出した付箋を使っている", () => Notes().Any(n => n.Handle == Win.GetForegroundWindow()));
    var guide = Guide()!.Bounds;
    using var trace = new Win.FrontTrace();
    Win.Click(guide.X + 300, guide.Bottom - 100);
    Win.Type("to");
    Check("案内の余白を押しても、付箋に書き続けられる", () => Saved().Any(n => n.Text == "to"));
    Console.WriteLine($"    案内 {Guide()?.Handle:X}、前にあった窓: {trace.Read()}");
    Check("見本が止まると「もう一度見る」が出る", () => !InGuide("もう一度見る").Current.IsOffscreen, 10000);
    ClickOn(InGuide("もう一度見る"));
    Win.Type("ur");
    Check("案内のボタンを押しても、付箋に書き続けられる", () => Saved().Any(n => n.Text == "tour"));
    Shot("guide-hide");
    Win.Keys(Win.Ctrl, (byte)'W');
    Check("隠すと、次へ進む", () => GuideSays("戻す"));
    Check("元のアプリに戻っても、案内は隠れない", () => Win.GetForegroundWindow() == Handle() && Guide() is { } g && Win.At(g.Bounds.X + g.Bounds.Width / 2, g.Bounds.Y + 90) == g.Handle, 0);
    Win.Keys(Win.Alt, Win.Shift, (byte)'A');
    Check("しおりが開く", () => Shelf()?.Handle == Win.GetForegroundWindow());
    Win.Keys(Win.Enter);
    Check("戻すと、次へ進む", () => GuideSays("剥がす"));
    Win.Keys(Win.Ctrl, (byte)'D');
    Thread.Sleep(400);
    Win.Keys(Win.Enter);
    Check("剥がすと、終わりの場面になる", () => GuideSays("これで全部です"));
    Thread.Sleep(400);
    Shot("guide-done");
    Check("元のアプリに戻っている", () => Win.GetForegroundWindow() == Handle());
    Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
    Check("Alt+Shift+Z で案内へ移れる", () => Guide()?.Handle == Win.GetForegroundWindow());
    Thread.Sleep(200);
    Win.Keys(Win.Enter);
    Check("Enter で案内が閉じ、元のアプリに戻る", () => Guide() is null && Win.GetForegroundWindow() == Handle());
    Quit();
    Launch();
    Check("2回目の起動では、案内が出ない", () => Notes().Count == 1 && Guide() is null, 30000);
    Thread.Sleep(1500);
    Check("しばらくしても出ない", () => Guide() is null, 0);
    Quit();
    foreach (var f in Directory.GetFiles(data, "*.json")) File.Delete(f);
}

AutomationElement InGuide(string name) => AutomationElement.FromHandle(Guide()!.Handle).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name))
    ?? throw new InvalidOperationException($"案内に {name} がない");

bool GuideSays(string heading) => Guide() is { } g && AutomationElement.FromHandle(g.Handle).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, heading)) is not null;

// Store のページに載せる画像。条件は 1366x768 以上の PNG
void Showcase()
{
    var Night = Document();
    Night(false);
    var today = new[]
    {
        ("今日やること\n・見積もりの返信\n・図書館に本を返す\n・夕方までに議事録を送る", "wakaba", 1200, 60, 290, 220, false),
        ("牛乳", "icho", 1270, 300, 200, 150, false),
        ("来週の定例で話す\n・新しい日程の候補\n・写真の差し替え", "tsuyukusa", 1160, 480, 280, 200, false),
        ("読みたい本\n森の図鑑、旅の随筆", "usubeni", 80, 520, 260, 170, false),
        ("母の誕生日は 3月8日\n花を予約する", "yogiri", 100, 100, 250, 180, true),
        ("自転車の空気を入れる", "kasumi", 100, 100, 250, 180, true),
        ("カレーの材料\nじゃがいも、玉ねぎ、にんじん", "icho", 100, 100, 250, 180, true),
    };
    Seed("Light", today);
    Launch();
    Check("紹介用の付箋が並ぶ", () => Notes().Count == 4, 30000);
    Thread.Sleep(1500);
    Shot("store-1-desk");

    var shelf = Shelf()!.Bounds;
    Win.Move(shelf.X + 5, shelf.Y + 24);
    Thread.Sleep(900);
    Shot("store-2-bookmarks");
    Win.Move(760, 800);
    Thread.Sleep(900);

    var leaf = Notes().MinBy(n => n.Bounds.Y)!.Bounds;
    Win.Click(leaf.X + 60, leaf.Bottom - 50);
    Thread.Sleep(300);
    Win.Keys(Win.Ctrl, (byte)'D');
    Thread.Sleep(500);
    Win.Keys(Win.Enter);
    Thread.Sleep(230);
    Shot("store-3-peel");
    Thread.Sleep(900);

    Win.Keys(Win.Alt, Win.Shift, (byte)'W');
    Check("一覧が開く", () => Board() is not null);
    Thread.Sleep(900);
    Shot("store-4-board");
    Win.Keys(Win.Esc);
    Thread.Sleep(400);

    Quit();
    Night(true);
    Seed("Dark", today);
    Launch();
    Check("暗い紙でも並ぶ", () => Notes().Count == 4, 30000);
    Thread.Sleep(1500);
    Shot("store-5-dark");
}

void Quit()
{
    foreach (var p in Process.GetProcessesByName("WaftLeaf")) { p.Kill(); p.WaitForExit(); }
}

void Seed(string brightness, IEnumerable<(string Text, string Paper, int X, int Y, int Width, int Height, bool Hidden)> notes)
{
    var now = DateTimeOffset.Now;
    var all = notes.Select((n, i) => (JsonNode)new JsonObject
    {
        ["id"] = Guid.NewGuid(), ["text"] = n.Text, ["paper"] = n.Paper, ["isHidden"] = n.Hidden, ["peeledAt"] = null,
        ["place"] = new JsonObject { ["x"] = n.X, ["y"] = n.Y, ["width"] = n.Width, ["height"] = n.Height },
        ["createdAt"] = now.AddMinutes(-7 * i - 2), ["updatedAt"] = now.AddMinutes(-7 * i - 2),
    }).ToArray();
    Directory.CreateDirectory(data);
    File.WriteAllText(Path.Combine(data, "notes.json"), new JsonObject { ["version"] = 1, ["notes"] = new JsonArray(all) }.ToJsonString());
    File.WriteAllText(Path.Combine(data, "settings.json"), new JsonObject { ["brightness"] = brightness, ["checkUpdates"] = false }.ToJsonString());
}

// 左隣にモニターがあるときに使う右端。1画面の試験機では自動で選ばれないので、設定で右に決めて試す
void RightEdge()
{
    var count = Notes().Count;
    Quit();
    var path = Path.Combine(data, "settings.json");
    var settings = JsonNode.Parse(File.Exists(path) ? File.ReadAllText(path) : "{}")!;
    settings["bookmarkSide"] = "Right";
    File.WriteAllText(path, settings.ToJsonString());
    NoticeByKeyboard();
    Check("突然終わっても、起動し直すと付箋がすべて戻る", () => Notes().Count == count, 30000);
    UseOther();
    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    var edge = Screen.PrimaryScreen!.WorkingArea.Right;
    Check("右端に決めると、しおりが右端に並ぶ", () => Notes().Count == 0 && Shelf() is { } s && Win.At(edge - 5, s.Bounds.Y + 24) == s.Handle && Win.At(edge - 24, s.Bounds.Y + 24) != s.Handle);
    Console.WriteLine($"    しおり {Shelf()?.Bounds}、画面の右端 {edge}");
    Thread.Sleep(600);
    var shelf = Shelf()!.Bounds;
    Win.Move(edge - 4, shelf.Y + 24);
    Check("右端のしおりは、端に付いたまま内側へ伸びる", () => Shelf() is { } s && Math.Abs(s.Bounds.Right - edge) <= 1 && s.Bounds.Width > 150);
    Thread.Sleep(400);
    Shot("bookmark-right-open");
    Win.Move(300, 500);
    Check("離れると、また細くなる", () => Shelf()!.Bounds.Width < 40);
    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    Check("全部出すと、しおりは消える", () => Notes().Count == count && Shelf() is null);
    Thread.Sleep(500);
}

// 付箋を呼び出した後で別のアプリに移り、付箋を直接クリックして書いた場合
void ReturnsToLastUsed()
{
    UseOther();
    Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
    Thread.Sleep(400);
    var second = form.Invoke(() =>
    {
        var f = new Form { Text = "Second app", StartPosition = FormStartPosition.Manual, Bounds = new(40, 420, 300, 200) };
        f.Show();
        return f;
    });
    Win.Click(190, 520);
    Thread.Sleep(300);
    var note = Notes().MaxBy(n => n.Bounds.X)!;
    Win.Click(note.Bounds.Right - 60, note.Bounds.Y + 100);
    Thread.Sleep(300);
    Win.Keys(Win.Ctrl, (byte)'W');
    Check("付箋を直接クリックして書いた後も、最後に使っていたアプリに戻る", () => Win.GetForegroundWindow() == form.Invoke(() => second.Handle));
    form.Invoke(second.Close);
    Thread.Sleep(500);
    var shelf = Shelf()!.Bounds;
    Win.Move(shelf.X + 5, shelf.Y + 24);
    Thread.Sleep(500);
    Shot("bookmark-open");
    Win.Click(shelf.X + 60, shelf.Y + 24);
    Check("しおりを乗せて開き、クリックで付箋が戻る", () => Notes().Count == 2 && Shelf() is null);
    Thread.Sleep(500);
    Check("戻した付箋に、そのまま書ける", () => Notes().Any(n => n.Handle == Win.GetForegroundWindow()));
    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    Check("書いている途中で全部隠すと、すぐ元のアプリに戻る", () => Notes().Count == 0 && Win.GetForegroundWindow() == Handle());
    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    Check("全部出しても、使っているアプリはそのまま", () => Notes().Count == 2 && Win.GetForegroundWindow() == Handle());
    Thread.Sleep(600);
}

// Alt+F4 で閉じた付箋は、消えたように見せず、隠した扱いにする
void ClosedByWindows()
{
    UseOther();
    Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
    Thread.Sleep(500);
    var count = Notes().Count;
    Win.Keys(Win.Alt, Win.F4);
    Check("Alt+F4 で閉じた付箋は、しおりになって残る", () => Notes().Count == count - 1 && Shelf() is not null && Saved().Count(n => n is { Hidden: true, Peeled: false }) == 1);
    Check("閉じた後は、元のアプリに戻る", () => Win.GetForegroundWindow() == Handle());
    Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
    Check("しおりになった付箋を、また出せる", () => Notes().Count == count && Shelf() is null);
    Thread.Sleep(500);
}

// ほかのアプリに Alt+Shift+S を取られた状態で起動すると出るお知らせに、キーボードだけで答える
void NoticeByKeyboard()
{
    form.Invoke(() => Win.RegisterHotKey(form.Handle, 1, 5, 'S'));
    try
    {
        Launch();
        Check("使えないキーがあると、お知らせが出る", () => Win.Windows("WaftLeaf お知らせ").Count == 1, 30000);
        UseOther();
        Shot("notice");
        Win.Keys(Win.Alt, Win.Shift, (byte)'Z');
        Check("Alt+Shift+Z でお知らせへ移れる", () => Win.Windows("WaftLeaf お知らせ").Any(w => w.Handle == Win.GetForegroundWindow()));
        Thread.Sleep(300);
        Shot("notice-active");
        Win.Keys(Win.Esc);
        Check("Esc でお知らせが閉じ、元のアプリに戻る", () => Win.Windows("WaftLeaf お知らせ").Count == 0 && Win.GetForegroundWindow() == Handle());
    }
    finally { form.Invoke(() => Win.UnregisterHotKey(form.Handle, 1)); }
}

void Tray()
{
    try
    {
        var icon = ShownTrayIcon();
        Check("トレイにアイコンがある", () => icon is not null);
        if (icon is null) { Shot("tray-missing"); return; }
        ClickOn(icon, right: true);
        Thread.Sleep(900);
        Shot("tray-menu");
        var menu = MenuTexts();
        Console.WriteLine($"    メニューの中身: {string.Join(" / ", menu)}");
        Check("右クリックすると、終了を含むメニューが出る", () => menu.Any(m => m.Contains("終了")), 0);
        Win.Keys(Win.Esc);
        Thread.Sleep(500);
        Shot("tray-menu-closed");
        // アイコンの置き場所は、メニューを閉じると一緒に閉じることがある
        WritesAtOnce("トレイを左クリックする", "trayclick", () =>
        {
            if (ShownTrayIcon() is { } again) ClickOn(again);
        });
        WritesAtOnce("トレイのメニューから選ぶ", "traymenu", () =>
        {
            if (ShownTrayIcon() is not { } again) return;
            ClickOn(again, right: true);
            Thread.Sleep(900);
            if (MenuItems().FirstOrDefault(e => e.Current.Name.StartsWith("新しい付箋")) is { } item) ClickOn(item);
        });
    }
    catch (ElementNotAvailableException e) { Console.WriteLine($"    （トレイの確認を途中でやめました: {e.Message}）"); }
}

// マウスで作っても、付箋をクリックし直さずに、そのまま書き始められること
void WritesAtOnce(string how, string text, Action make)
{
    UseOther();
    // 隠れているアイコンの枠は、閉じる動きの間も部品としては見つかる。閉じきってから開き直す
    Thread.Sleep(1500);
    var (count, other) = (Notes().Count, Other());
    using var trace = new Win.FrontTrace();
    make();
    Check($"{how}と、新しい付箋が出る", () => Notes().Count == count + 1);
    Win.Type(text);
    Check($"{how}と、すぐに打った文字が付箋に入る", () => Saved().Any(n => n.Text == text) && Other() == other);
    Console.WriteLine($"    前にあった窓: {trace.Read()}");
    Win.Keys(Win.Ctrl, (byte)'D');
    Thread.Sleep(300);
    Win.Keys(Win.Enter);
    Check("片付ける", () => Notes().Count == count);
}

AutomationElement? ShownTrayIcon()
{
    if (TrayIcon() is { } shown) return shown;
    // 新しいアイコンは「隠れているインジケーター」の中に入る
    var bar = AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"));
    var chevron = bar?.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)).Cast<AutomationElement>()
        .FirstOrDefault(b => b.Current.Name.Contains("hidden", StringComparison.OrdinalIgnoreCase) || b.Current.Name.Contains("隠れ"));
    if (chevron is null) return null;
    ClickOn(chevron);
    Thread.Sleep(1200);
    return TrayIcon();
}

static void ClickOn(AutomationElement e, bool right = false)
{
    var r = e.Current.BoundingRectangle;
    Win.Click((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2), right);
}

static List<string> MenuTexts() => [.. MenuItems().Select(e => e.Current.Name).Distinct()];

static List<AutomationElement> MenuItems()
{
    var id = Process.GetProcessesByName("WaftLeaf")[0].Id;
    return [.. AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, id)).Cast<AutomationElement>()
        .Where(w => !w.Current.Name.StartsWith("WaftLeaf"))
        .SelectMany(w => w.FindAll(TreeScope.Descendants, Condition.TrueCondition).Cast<AutomationElement>())
        .Where(e => e.Current.Name.Length > 0)];
}

AutomationElement? TrayIcon() => new[] { "Shell_TrayWnd", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow" }
    .Select(c => AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, c)))
    .Where(w => w is not null)
    .SelectMany(w => w!.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)).Cast<AutomationElement>())
    .FirstOrDefault(b => b.Current.Name.Contains("WaftLeaf") && b.Current.ClassName.Contains("NotifyItem") | b.Current.AutomationId.Contains("NotifyItem"));

AutomationElement Element(string name) => AutomationElement.FromHandle(Board()!.Handle)
    .FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, name), new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true)))
    ?? throw new InvalidOperationException($"{name} が見つからない");

static ToggleState Toggled(AutomationElement e) => ((TogglePattern)e.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState;

int? StartupState() => Microsoft.Win32.Registry.GetValue(
    $@"HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\{family}\WaftLeafStartup", "State", null) as int?;

void Launch() => Process.Start("explorer.exe", $@"shell:AppsFolder\{family}!App");
List<Win.Found> Notes() => Win.Windows(NoteTitle);
Win.Found? Guide() => Win.Windows("WaftLeaf 案内").FirstOrDefault();
Win.Found? Shelf() => Win.Windows("WaftLeaf しおり").FirstOrDefault();
Win.Found? Board() => Win.Windows(BoardTitle).FirstOrDefault();
string Other() => form.Invoke(() => other.Text);
nint Handle() => form.Invoke(() => form.Handle);

void UseOther()
{
    form.Invoke(() => { other.Clear(); });
    Win.Click(60, 400);
    Thread.Sleep(300);
}

List<(string Text, bool Hidden, bool Peeled, int X)> Saved()
{
    try
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "notes.json")));
        return [.. json.RootElement.GetProperty("notes").EnumerateArray().Select(n => (n.GetProperty("text").GetString()!, n.GetProperty("isHidden").GetBoolean(),
            n.GetProperty("peeledAt").ValueKind != JsonValueKind.Null, n.GetProperty("place").GetProperty("x").GetInt32()))];
    }
    catch (Exception e) when (e is IOException or JsonException) { return []; }
}

void Check(string what, Func<bool> ok, int wait = 6000)
{
    var clock = Stopwatch.StartNew();
    var passed = false;
    while (!(passed = ok()) && clock.ElapsedMilliseconds < wait) Thread.Sleep(40);
    Console.WriteLine($"{(passed ? "OK" : "NG")}  {what}");
    if (passed) return;
    failures++;
    Shot("failed");
}

void Shot(string name) => Win.Shot(Path.Combine(output, $"{stage}-{++shots:00}-{name}.png"));
