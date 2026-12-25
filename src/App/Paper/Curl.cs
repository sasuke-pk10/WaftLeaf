using SkiaSharp;

namespace WaftLeaf.App.Paper;

/// <summary>紙のめくれ具合。紙を円柱に巻きつけた形で表す。</summary>
/// <param name="AngleDegrees">めくれが進む向き。0 は右から左、90 は下から上、45 は右下の角から左上。</param>
/// <param name="Lifted">めくれる端から測った、浮いた部分の長さ（px）。0 なら平ら。</param>
/// <param name="Radius">巻きの半径（px）。小さいほど硬く折れ、大きいほどふわりと曲がる。</param>
public readonly record struct Curl(float AngleDegrees, float Lifted, float Radius);

public readonly record struct Corners(float TopLeft, float TopRight, float BottomRight, float BottomLeft);

/// <summary>付箋の絵を、めくれた紙として描く。</summary>
public static class CurlPainter
{
    const string Source = """
        uniform shader front;
        uniform float2 size;
        uniform float2 dir;
        uniform float fold;
        uniform float lifted;
        uniform float radius;
        uniform float4 corners; // 左上・右上・右下・左下
        uniform float3 back;
        uniform float opacity;

        const float PI = 3.14159265;

        // 紙の縁までの距離。内側は負
        float edge(float2 p) {
            float2 h = size * 0.5;
            float2 c = p - h;
            float r = c.x < 0.0 ? (c.y < 0.0 ? corners.x : corners.w) : (c.y < 0.0 ? corners.y : corners.z);
            float2 q = abs(c) - h + r;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
        }

        float inside(float2 p) { return clamp(0.5 - edge(p), 0.0, 1.0); }

        half4 over(half4 top, half4 bottom) { return top + bottom * (1.0 - top.a); }

        half4 main(float2 p) {
            float t = dot(p, dir) - fold;
            half4 color = half4(0.0);

            // 巻き上がった紙が、下の面に落とす影
            float soft = 4.0 + radius * 0.55;
            float shade = (1.0 - smoothstep(-soft * 0.6, soft, edge(p + dir * (PI * radius - 2.0 * t)))) * 0.30 * smoothstep(0.0, radius, lifted);

            if (t <= 0.0) {
                float a = inside(p);
                color = front.eval(p) * a;
                color.rgb *= 1.0 - shade;
            }

            if (t > 0.0 && t < radius) {
                float theta = asin(t / radius);
                float2 q = p + dir * (radius * theta - t);
                float a = inside(q);
                half4 c = front.eval(q) * a;
                float light = 1.0 - 0.30 * pow(t / radius, 2.0);
                color = half4(c.rgb * light * (1.0 - shade), c.a);
            }

            if (t < radius && lifted > 0.0) {
                float around = t > 0.0 ? radius * (PI - asin(t / radius)) : PI * radius - t;
                float2 q = p + dir * (around - t);
                float a = inside(q);
                float n = clamp(t / radius, -1.2, 1.0);
                float light = 0.93 + 0.11 * exp(-pow((n + 0.10) * 2.2, 2.0)) - 0.26 * smoothstep(0.25, 1.0, n);
                // 裏面には表の文字がわずかに透ける
                half3 ghost = front.eval(q).rgb;
                half3 paper = mix(half3(back), ghost, 0.10) * light;
                color = over(half4(paper * a, a), color);
            }
            // 折り目の輪郭を1pxでなめらかにする
            if (lifted > 0.0) color *= clamp(radius - t + 0.5, 0.0, 1.0);
            return color * opacity;
        }
        """;

    static readonly SKRuntimeEffect Effect = SKRuntimeEffect.CreateShader(Source, out var error) ?? throw new InvalidOperationException(error);

    /// <summary><paramref name="front"/> の左上を原点として描く。めくれた紙は原点の外へはみ出すことがある。</summary>
    public static void Draw(SKCanvas canvas, SKImage front, SKSize size, Curl curl, SKColor back, Corners corners, float opacity = 1)
    {
        var angle = curl.AngleDegrees * MathF.PI / 180;
        var dir = new SKPoint(MathF.Cos(angle), MathF.Sin(angle));
        var far = MathF.Max(0, dir.X) * size.Width + MathF.Max(0, dir.Y) * size.Height;
        var radius = MathF.Max(1, curl.Radius);

        using var image = front.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear),
            SKMatrix.CreateScale(size.Width / front.Width, size.Height / front.Height));
        var uniforms = new SKRuntimeEffectUniforms(Effect)
        {
            ["size"] = new[] { size.Width, size.Height },
            ["dir"] = new[] { dir.X, dir.Y },
            ["fold"] = far - curl.Lifted,
            ["lifted"] = MathF.Max(0, curl.Lifted),
            ["radius"] = radius,
            ["corners"] = new[] { corners.TopLeft, corners.TopRight, corners.BottomRight, corners.BottomLeft },
            ["back"] = new[] { back.Red / 255f, back.Green / 255f, back.Blue / 255f },
            ["opacity"] = opacity,
        };
        using var shader = Effect.ToShader(uniforms, new SKRuntimeEffectChildren(Effect) { ["front"] = image });
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(Bounds(size, curl), paint);
    }

    /// <summary>めくれた紙が占める範囲。紙の四隅を円柱に沿って動かした先を含む。</summary>
    public static SKRect Bounds(SKSize size, Curl curl)
    {
        var angle = curl.AngleDegrees * MathF.PI / 180;
        float dx = MathF.Cos(angle), dy = MathF.Sin(angle), radius = MathF.Max(1, curl.Radius);
        var fold = MathF.Max(0, dx) * size.Width + MathF.Max(0, dy) * size.Height - curl.Lifted;
        var bounds = new SKRect(0, 0, size.Width, size.Height);
        foreach (var (x, y) in new[] { (0f, 0f), (size.Width, 0f), (size.Width, size.Height), (0f, size.Height) })
        {
            var past = x * dx + y * dy - fold;
            if (past <= 0) continue;
            var t = past < MathF.PI * radius ? radius * MathF.Sin(past / radius) : MathF.PI * radius - past;
            bounds.Union(SKRect.Create(x + dx * (t - past) - radius, y + dy * (t - past) - radius, radius * 2, radius * 2));
        }
        bounds.Inflate(1, 1);
        return bounds;
    }
}
