using Avalonia;
using Avalonia.Controls;
using WaftLeaf.Core;

namespace WaftLeaf.App.Platform;

public enum LaunchAtLogin { Off, On, BlockedByUser, Unavailable }

/// <summary>OS ごとに違うもの。Windows 以外は、見た目と操作感を開発機で確かめるための簡易実装。</summary>
public interface IPlatform
{
    IUpdateSource Updates { get; }

    /// <summary>OS の設定で、アニメーションを減らすよう求められているか。</summary>
    bool ReduceMotion { get; }

    /// <summary>全画面の動画や発表の最中で、こちらから話しかけるべきでないか。</summary>
    bool IsQuiet { get; }

    /// <summary>サインイン時の自動起動で始まったか。</summary>
    bool LaunchedAtLogin { get; }

    /// <summary>Store の確認画面の持ち主にするウィンドウ。</summary>
    Window? DialogOwner { get; set; }

    /// <summary>どこでも効くキーを登録し直す。空を渡すとすべて外す。戻り値は、ほかのアプリに使われていて登録できなかった操作。</summary>
    IReadOnlyList<HotkeyAction> RegisterHotkeys(IReadOnlyDictionary<HotkeyAction, Hotkey> keys, Action<HotkeyAction> pressed);

    /// <summary>付箋として振る舞うウィンドウにする（Alt+Tab に並べない、LiltSpace のスペース切り替えの対象にしない）。</summary>
    /// <param name="takesFocus">クリックされたときに、使っているアプリからフォーカスを受け取るか。</param>
    void MakeNote(Window window, bool takesFocus = true);

    /// <summary>見えるだけで、クリックもフォーカスも受けないウィンドウにする。</summary>
    void MakeOverlay(Window window);

    /// <summary>窓の左上からこの大きさの外では、何も見せず、クリックも下のアプリへ通す。</summary>
    void ClipTo(Window window, PixelSize size);

    /// <summary>フォーカスを動かさずに、ほかの付箋より手前へ出す。</summary>
    void Raise(Window window);

    /// <summary>別のアプリを使っている最中でも、キー入力を受け取れるようにする。</summary>
    void TakeFocus(Window window);

    /// <summary>いま使っている場所（使っているウィンドウの中央か、カーソル）。分からなければ null。</summary>
    PixelPoint? WorkingAt { get; }

    /// <summary>直前まで使っていた別のアプリへ戻る。すでに別のアプリを使っているなら、何もしない。</summary>
    void ReturnFocus();

    /// <summary>タスクバーが明るい配色か。トレイのアイコンの色を選ぶ。</summary>
    bool TaskbarIsLight { get; }

    Task<LaunchAtLogin> GetLaunchAtLoginAsync();
    Task<LaunchAtLogin> SetLaunchAtLoginAsync(bool on);
}
