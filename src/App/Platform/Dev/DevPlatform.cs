using Avalonia;
using Avalonia.Controls;
using WaftLeaf.Core;

namespace WaftLeaf.App.Platform.Dev;

/// <summary>Windows 以外で、見た目と動きを確かめるための実装。自動起動と更新は働かない。</summary>
sealed class DevPlatform : IPlatform
{
    sealed class NoStore : IUpdateSource
    {
        public bool FromStore => false;
        public Task<UpdateCheck> CheckAsync() => Task.FromResult(UpdateCheck.NotFromStore);
        public Task<UpdateInstall> InstallAsync() => Task.FromResult(UpdateInstall.Failed);
    }

    public DevPlatform() { if (OperatingSystem.IsMacOS()) MacFocus.Watch(); }

    public IUpdateSource Updates { get; } = new NoStore();
    public bool ReduceMotion => false;
    public bool IsQuiet => false;
    public PixelPoint? WorkingAt => null;
    public bool LaunchedAtLogin => false;
    public Window? DialogOwner { get; set; }
    public bool TaskbarIsLight => true;
    public IReadOnlyList<HotkeyAction> RegisterHotkeys(IReadOnlyDictionary<HotkeyAction, Hotkey> keys, Action<HotkeyAction> pressed) =>
        OperatingSystem.IsMacOS() ? MacHotkeys.Register(keys, pressed) : [];
    public void MakeNote(Window window, bool takesFocus) { }
    public void MakeOverlay(Window window) { }
    public void ClipTo(Window window, PixelSize size) { }
    public void Raise(Window window) => (window.Topmost, window.Topmost) = (false, true);
    public void TakeFocus(Window window) => window.Activate();
    public void ReturnFocus() { if (OperatingSystem.IsMacOS()) MacFocus.Return(); }
    public Task<LaunchAtLogin> GetLaunchAtLoginAsync() => Task.FromResult(LaunchAtLogin.Unavailable);
    public Task<LaunchAtLogin> SetLaunchAtLoginAsync(bool on) => Task.FromResult(LaunchAtLogin.Unavailable);
}
