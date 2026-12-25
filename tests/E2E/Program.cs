using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Automation;
using System.Windows.Forms;

// 入れた WaftLeaf を、人と同じようにキーとマウスで使って確かめる。
// 使い方: E2E <パッケージファミリー名> <first|updated> <出力先>
// first は新しく入れた直後、updated は新しい版を上書きした直後に実行する。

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
    if (stage == "first") First(); else Updated();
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
    var launch = Stopwatch.StartNew();
    Launch();
    Check("初めての起動で、ようこその付箋が出る", () => Notes().Count == 1, 30000);
    Console.WriteLine($"    起動から付箋が見えるまで {launch.ElapsedMilliseconds} ms");
    Thread.Sleep(1200);
    Shot("welcome");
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
    Check("隠した付箋のしおりが、画面の左端に残る", () => Shelf() is { } s && s.Bounds.X == Screen.PrimaryScreen!.WorkingArea.X && s.Bounds.Width is > 15 and < 25);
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
    // 重なっている「ようこそ」の付箋に当たらない、左端を押す
    Win.Click(peeled.X + 26, peeled.Y + peeled.Height / 2);
    var flying = Win.Grab(peeled);
    Check("剥がれて舞っている紙は、下のアプリへのクリックを邪魔しない", () => clicks == before + 1);
    Thread.Sleep(900);
    Check("剥がした紙が舞うのが見える", () => Win.Difference(flying, Win.Grab(peeled)) > 0.05, 0);
    flying.Save(Path.Combine(output, "first-peeling.png"));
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
    Check("もう一度 Alt+Shift+W で一覧が閉じる", () => Board() is null);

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
    Tray();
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

    // 保存を待たずに更新が来た場合に備え、打った直後に終える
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

// 左隣にモニターがあるときに使う右端。1画面の試験機では自動で選ばれないので、設定で右に決めて試す
void RightEdge()
{
    var count = Notes().Count;
    foreach (var p in Process.GetProcessesByName("WaftLeaf")) { p.Kill(); p.WaitForExit(); }
    var path = Path.Combine(data, "settings.json");
    var settings = JsonNode.Parse(File.Exists(path) ? File.ReadAllText(path) : "{}")!;
    settings["bookmarkSide"] = "Right";
    File.WriteAllText(path, settings.ToJsonString());
    Launch();
    Check("突然終わっても、起動し直すと付箋がすべて戻る", () => Notes().Count == count, 30000);
    UseOther();
    Win.Keys(Win.Alt, Win.Shift, (byte)'Q');
    var edge = Screen.PrimaryScreen!.WorkingArea.Right;
    Check("右端に決めると、しおりが右端に並ぶ", () => Notes().Count == 0 && Shelf() is { } s && Math.Abs(s.Bounds.Right - edge) <= 1 && s.Bounds.Width < 40);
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

void Tray()
{
    try
    {
        var icon = TrayIcon();
        if (icon is null)
        {
            // 新しいアイコンは「隠れているインジケーター」の中に入る
            var bar = AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"));
            var chevron = bar?.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)).Cast<AutomationElement>()
                .FirstOrDefault(b => b.Current.Name.Contains("hidden", StringComparison.OrdinalIgnoreCase) || b.Current.Name.Contains("隠れ"));
            if (chevron is not null) { var c = chevron.Current.BoundingRectangle; Win.Click((int)(c.X + c.Width / 2), (int)(c.Y + c.Height / 2)); Thread.Sleep(1200); }
            icon = TrayIcon();
        }
        Check("トレイにアイコンがある", () => icon is not null);
        if (icon is null) { Shot("tray-missing"); return; }
        var r = icon.Current.BoundingRectangle;
        var (x, y) = ((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
        Win.Click(x, y, right: true);
        Thread.Sleep(900);
        Shot("tray-menu");
        Win.Keys(Win.Esc);
        Thread.Sleep(500);
        Shot("tray-menu-closed");
        var count = Notes().Count;
        if (TrayIcon() is null) { Console.WriteLine("    （左クリックは、アイコンの置き場所が閉じたため確かめていません）"); return; }
        Win.Click(x, y);
        Check("トレイを左クリックすると新しい付箋が出る", () => Notes().Count == count + 1);
        Win.Keys(Win.Ctrl, (byte)'D');
        Thread.Sleep(300);
        Win.Keys(Win.Enter);
        Check("片付ける", () => Notes().Count == count);
    }
    catch (ElementNotAvailableException e) { Console.WriteLine($"    （トレイの確認を途中でやめました: {e.Message}）"); }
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
