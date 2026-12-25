#!/usr/bin/env python3
"""design/icon の SVG から、アプリとストア用のアイコン画像を作る。Mac の Google Chrome で描画する。

使い方: python3 tools/build-icons.py [SVGのあるフォルダ]
"""
import base64, json, pathlib, re, struct, subprocess, sys, tempfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
SOURCE = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "design/icon"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
TARGETS = [16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256]


def svg_for(size):
    """小さい大きさには、その画素に合わせて描いた版を使う。"""
    name = "icon-16" if size < 20 else "icon-24" if size < 30 else "icon-32" if size < 44 else "icon"
    return (SOURCE / f"{name}.svg").read_text()


def render(jobs):
    """jobs: {名前: (svg, 画像の幅, 絵の幅, 色)} → {名前: PNG}"""
    page = """<!doctype html><meta charset=utf-8><pre id=out></pre><script>
const jobs = %s; const out = {};
(async () => { for (const [name, [svg, size, art, color]] of Object.entries(jobs)) {
  const img = new Image(); img.src = 'data:image/svg+xml;base64,' + svg; await img.decode();
  const c = document.createElement('canvas'); c.width = c.height = size;
  const g = c.getContext('2d'); const at = Math.round((size - art) / 2); g.drawImage(img, at, at, art, art);
  if (color) { g.globalCompositeOperation = 'source-in'; g.fillStyle = color; g.fillRect(0, 0, size, size); }
  out[name] = c.toDataURL('image/png').split(',')[1];
} document.getElementById('out').textContent = 'BEGIN' + JSON.stringify(out) + 'END'; })();
</script>"""
    # width/height を外し、描く大きさどおりに線を計算させる
    packed = {}
    for name, (svg, size, art, color) in jobs.items():
        svg = re.sub(r"(<svg\b[^>]*?)\s(?:width|height)=\"[^\"]*\"", r"\1", re.sub(r"(<svg\b[^>]*?)\s(?:width|height)=\"[^\"]*\"", r"\1", svg, count=1), count=1)
        svg = svg.replace("<svg", f'<svg width="{art}" height="{art}"', 1)
        packed[name] = [base64.b64encode(svg.encode()).decode(), size, art, color]
    with tempfile.TemporaryDirectory() as d:
        html = pathlib.Path(d, "p.html")
        html.write_text(page % json.dumps(packed))
        dom = subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--no-first-run", f"--user-data-dir={d}/profile",
                              "--virtual-time-budget=10000", "--dump-dom", html.as_uri()], capture_output=True, text=True, timeout=60).stdout
    found = re.search(r"BEGIN(\{.*?\})END</pre>", dom, re.S)
    if not found:
        sys.exit("アイコンを描画できませんでした")
    return {k: base64.b64decode(v) for k, v in json.loads(found.group(1)).items()}


def ico(images):
    """images: [(大きさ, PNG)]"""
    head, body = struct.pack("<HHH", 0, 1, len(images)), b""
    offset = 6 + 16 * len(images)
    for size, png in images:
        head += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(png), offset + len(body))
        body += png
    return head + body


jobs = {}
for s in sorted({*TARGETS, 20, 40}):
    jobs[f"app{s}"] = (svg_for(s), s, s, None)
tray = (SOURCE / "tray.svg").read_text()
for s in (16, 20, 24, 32, 40, 48):
    jobs[f"light{s}"] = (tray, s, s, "#1f2a24")
    jobs[f"dark{s}"] = (tray, s, s, "#ffffff")
# スタートのタイルとストアの画像。周りに余白を取る
for name, size, share in [("Square150x150Logo", 150, .56), ("Square44x44Logo", 44, 1), ("StoreLogo", 50, .92)]:
    for scale in (100, 200, 400):
        px = size * scale // 100
        jobs[f"{name}.scale-{scale}"] = (svg_for(px), px, round(px * share), None)
jobs["store300"] = (svg_for(300), 300, 264, None)

png = render(jobs)
assets, images = ROOT / "src/App/Assets", ROOT / "packaging/Images"
images.mkdir(parents=True, exist_ok=True)
(assets / "app.ico").write_bytes(ico([(s, png[f"app{s}"]) for s in (16, 20, 24, 32, 40, 48, 64, 256)]))
for tone in ("light", "dark"):
    (assets / f"tray-{tone}.ico").write_bytes(ico([(s, png[f"{tone}{s}"]) for s in (16, 20, 24, 32, 40, 48)]))
for name, data in png.items():
    if ".scale-" in name:
        (images / f"{name}.png").write_bytes(data)
for s in TARGETS:
    for form in ("", "_altform-unplated", "_altform-lightunplated"):
        (images / f"Square44x44Logo.targetsize-{s}{form}.png").write_bytes(png[f"app{s}"])
(ROOT / "packaging/store-logo-300.png").write_bytes(png["store300"])
print(f"{len(png)} 枚を描画し、app.ico / tray-*.ico / packaging/Images に書き出しました")
