using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;

namespace WaftLeaf.App.Tests;

/// <summary>WAFTLEAF_SHOTS を指定したときだけ、画面を画像に残す。目で確かめるためのもので、合否には使わない。</summary>
static class Snapshot
{
    static readonly string? Folder = Environment.GetEnvironmentVariable("WAFTLEAF_SHOTS");

    public static void Save(this Window window, string name)
    {
        TestDesk.Settle(320);
        if (Folder is null) return;
        Directory.CreateDirectory(Folder);
        window.CaptureRenderedFrame()?.Save(Path.Combine(Folder, name + ".png"), new PngBitmapEncoderOptions());
    }
}
