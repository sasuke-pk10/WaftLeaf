using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using WaftLeaf.App.Notes;
using WaftLeaf.App.Platform;
using WaftLeaf.Core;

[assembly: AvaloniaTestApplication(typeof(WaftLeaf.App.Tests.TestSetup))]

namespace WaftLeaf.App.Tests;

public static class TestSetup
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

sealed class FakePlatform : IPlatform, IUpdateSource
{
    public bool ReduceMotion { get; set; } = true;
    public bool TaskbarIsLight => true;
    public bool IsQuiet { get; set; }
    public PixelPoint? WorkingAt { get; set; }
    public bool LaunchedAtLogin { get; set; }
    public Window? DialogOwner { get; set; }
    public IUpdateSource Updates => this;
    public bool FromStore { get; set; } = true;
    public UpdateCheck NextCheck = UpdateCheck.UpToDate;
    public HashSet<Hotkey> Taken = [];
    public int ReturnedFocus;

    public IReadOnlyList<HotkeyAction> RegisterHotkeys(IReadOnlyDictionary<HotkeyAction, Hotkey> keys, Action<HotkeyAction> pressed)
    {
        (Registered, Press) = (keys.ToDictionary(), pressed);
        return [.. keys.Where(k => Taken.Contains(k.Value)).Select(k => k.Key)];
    }

    public Dictionary<HotkeyAction, Hotkey> Registered = [];
    public Action<HotkeyAction> Press = _ => { };
    public void MakeNote(Window window, bool takesFocus) { }
    public void MakeOverlay(Window window) { }
    public void ClipTo(Window window, PixelSize size) { }
    public void Raise(Window window) { }
    readonly HashSet<Window> _used = [];

    // 仮の画面では、ほかへ移っても前のウィンドウがフォーカスを失わない。本物と同じように失わせる
    public void TakeFocus(Window window)
    {
        foreach (var before in _used.Where(w => w.IsActive && w != window))
        {
            var impl = typeof(TopLevel).GetProperty("PlatformImpl", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(before);
            // 閉じた後のウィンドウには何も届かない
            ((Action?)impl?.GetType().GetProperty("Deactivated")!.GetValue(impl))?.Invoke();
        }
        _used.Add(window);
        window.Activate();
    }
    public void ReturnFocus() => ReturnedFocus++;
    public LaunchAtLogin Launch = LaunchAtLogin.Off;
    public Task<LaunchAtLogin> GetLaunchAtLoginAsync() => Task.FromResult(Launch);
    public Task<LaunchAtLogin> SetLaunchAtLoginAsync(bool on) => Task.FromResult(Launch = on ? LaunchAtLogin.On : LaunchAtLogin.Off);
    public Task<UpdateCheck> CheckAsync() => Task.FromResult(NextCheck);
    public Task<UpdateInstall> InstallAsync() => Task.FromResult(UpdateInstall.Completed);
}

/// <summary>保存先を毎回新しくした机。<see cref="Reopen"/> で「アプリを終了して起動し直す」を再現する。</summary>
sealed class TestDesk : IDisposable
{
    public readonly string Directory = System.IO.Directory.CreateTempSubdirectory("waftleaf").FullName;
    public readonly FakePlatform Platform = new();
    public Desk Desk;

    /// <summary>保存先のファイルと同じ名前のフォルダを置き、保存に失敗する状態にする。</summary>
    public void BlockSaving(bool block)
    {
        var path = Path.Combine(Directory, "notes.json");
        if (block) { File.Delete(path); System.IO.Directory.CreateDirectory(path); }
        else System.IO.Directory.Delete(path);
    }

    public TestDesk() => Desk = new(Directory, Platform, TimeProvider.System);

    public void Reopen()
    {
        foreach (var w in Desk.OpenNotes.ToList()) w.Close();
        Desk.Dispose();
        Desk = new(Directory, Platform, TimeProvider.System);
        Desk.Start();
        Settle();
    }

    public NoteWindow Only => Assert.Single(Desk.OpenNotes);

    /// <summary>タイマーも進めながら待つ。</summary>
    public static async Task WaitAsync(int milliseconds)
    {
        await Task.Delay(milliseconds);
        Settle(20);
    }

    public static void Settle(int milliseconds = 0)
    {
        var until = Environment.TickCount64 + milliseconds;
        do
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            if (milliseconds > 0) Thread.Sleep(8);
        } while (Environment.TickCount64 < until);
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        foreach (var w in Desk.OpenNotes.ToList()) w.Close();
        Desk.Dispose();
        System.IO.Directory.Delete(Directory, true);
    }
}
