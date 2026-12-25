using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using SkiaSharp;
using WaftLeaf.App.Paper;
using WaftLeaf.Core;

namespace WaftLeaf.App.Tests;

public class PaperTests
{
    [Fact]
    public void どの紙も_明るい版と暗い版の両方で文字が読める()
    {
        foreach (var kind in Papers.All)
            foreach (var tone in new[] { kind.Light, kind.Dark })
            {
                Assert.True(Contrast(tone.Ink, tone.Front) >= 4.5, $"{kind.Name} 本文 {Contrast(tone.Ink, tone.Front):0.0}");
                Assert.True(Contrast(tone.Faint, tone.Front) >= 4.5, $"{kind.Name} 補助 {Contrast(tone.Faint, tone.Front):0.0}");
            }
    }

    [AvaloniaFact]
    public void 動いている間の紙も_止まっている紙と同じ色()
    {
        foreach (var kind in Papers.All)
        {
            var color = kind.Light.Front;
            var sheet = new Border { Width = 260, Height = 210, Background = new SolidColorBrush(color) };
            var window = new Window { Width = 300, Height = 300, Content = sheet };
            window.Show();
            TestDesk.Settle();
            using var sprite = PaperSprite.Capture(sheet, 1, default, kind.Light.Back);
            using var drawn = new SKBitmap(260, 210);
            using (var canvas = new SKCanvas(drawn)) sprite.Draw(canvas, Motion.At(MotionKind.Paste, 1, 260, 210));
            var seen = drawn.GetPixel(130, 105);
            window.Close();
            Assert.Equal((kind.Name, color.R, color.G, color.B), (kind.Name, seen.Red, seen.Green, seen.Blue));
        }
    }

    [AvaloniaFact]
    public void 動いている紙と影は_用意した範囲からはみ出さない()
    {
        const int margin = 700;
        foreach (var (w, h) in new[] { (180, 120), (260, 210), (700, 520) })
        {
            var sheet = new Border { Width = w, Height = h, Background = Brushes.White };
            var window = new Window { Width = w + 20, Height = h + 20, Content = sheet };
            window.Show();
            TestDesk.Settle();
            using var sprite = PaperSprite.Capture(sheet, 1, default, Colors.White);
            window.Close();
            foreach (var (kind, travel) in new (MotionKind, Avalonia.Vector)[] { (MotionKind.Paste, default), (MotionKind.Peel, default), (MotionKind.Hide, default), (MotionKind.Call, default), (MotionKind.Hide, new(-400, 150)) })
            {
                var area = Motion.Extent(kind, new(w, h), travel);
                using var drawn = new SKBitmap(w + margin * 2, h + margin * 2);
                using var canvas = new SKCanvas(drawn);
                canvas.Translate(margin, margin);
                for (var i = 0; i <= 17; i++) sprite.Draw(canvas, Motion.At(kind, i / 17.0, w, h, travel));
                canvas.Flush();
                for (var y = 0; y < drawn.Height; y += 3)
                    for (var x = 0; x < drawn.Width; x += 3)
                        if (drawn.GetPixel(x, y).Alpha > 3 && !area.Contains(new Avalonia.Point(x - margin, y - margin)))
                            Assert.Fail($"{kind} {w}x{h}: ({x - margin}, {y - margin}) が {area} の外");
            }
        }
    }

    [AvaloniaFact]
    public void 付箋の見た目を画像に残す()
    {
        foreach (var dark in new[] { false, true })
        {
            using var t = new TestDesk();
            t.Desk.Settings.Brightness = dark ? PaperBrightness.Dark : PaperBrightness.Light;
            t.Desk.NewNote();
            t.Only.Write("リリース前の最終確認\n・設定の差分を洗い出す\n・手順書の更新時刻をそろえる\n・高 DPI 環境で見る");
            t.Only.Save(dark ? "note-writing-dark" : "note-writing");
            t.Only.AskPeel();
            t.Only.Save(dark ? "note-ask-dark" : "note-ask");
            t.Only.CancelPeel();
            TestDesk.Settle(300);
            Assert.False(t.Only.IsConfirming);
        }
    }

    static double Contrast(Color a, Color b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    static double Linear(byte v) => v / 255.0 is var s && s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
}
