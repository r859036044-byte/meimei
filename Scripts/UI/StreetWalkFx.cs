using Godot;
using System.Collections.Generic;

/// <summary>
/// 深夜街頭（程式繪製，不用圖片）：路燈光暈往後流動、很多人影來來去去、（腳步部分已拿掉）。
/// 劇本："street": "1" 開始（淡入）、"2" 藍紅警示燈亮起（人影淡掉）、"0" 淡出並移除。
/// </summary>
public partial class StreetWalkFx : Control
{
    class Walker { public float X, Speed, Scale, Phase; public int Layer; public float Dir; }
    class Ripple { public Vector2 Pos; public float Age; }

    readonly List<Walker> _walkers = new();
    readonly List<Ripple> _ripples = new();
    readonly RandomNumberGenerator _rng = new();
    bool _inited;
    float _t, _scroll, _siren, _sirenTarget;
    float _prevL = 1f, _prevR = 1f;

    public StreetWalkFx()
    {
        Name = "StreetWalkFx";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Modulate = new Color(1, 1, 1, 0);
        _rng.Seed = 20261129;
    }

    void Init()
    {
        _inited = true;
        float w = Mathf.Max(Size.X, 1280f);
        int[] counts = { 9, 8, 6 };
        float[] scales = { 0.55f, 0.85f, 1.35f };
        float[] speeds = { 28f, 55f, 100f };
        for (int layer = 0; layer < 3; layer++)
            for (int i = 0; i < counts[layer]; i++)
            {
                _walkers.Add(new Walker
                {
                    Layer = layer,
                    X = _rng.RandfRange(-100f, w + 100f),
                    Dir = _rng.Randf() < 0.5f ? -1f : 1f,
                    Speed = speeds[layer] * _rng.RandfRange(0.7f, 1.3f),
                    Scale = scales[layer] * _rng.RandfRange(0.9f, 1.12f),
                    Phase = _rng.Randf() * 6.28f,
                });
            }
    }

    public void FadeIn(float sec = 1.2f)
    {
        CreateTween().TweenProperty(this, "modulate:a", 1.0f, sec);
    }

    public void SirenOn() { _sirenTarget = 1f; }

    public void StopAndFree(float sec = 1.0f)
    {
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 0.0f, sec);
        tw.TweenCallback(Callable.From(QueueFree));
    }

    public override void _Process(double delta)
    {
        float d = (float)delta;
        _t += d;
        _scroll += d * 45f;
        _siren = Mathf.MoveToward(_siren, _sirenTarget, d * 0.8f);
        if (!_inited && Size.X > 10f) Init();
        float w = Size.X;
        foreach (var wk in _walkers)
        {
            wk.X += wk.Dir * wk.Speed * d;
            wk.Phase += d * (4.5f + wk.Speed * 0.03f);
            if (wk.Dir > 0f && wk.X > w + 120f) wk.X = -120f;
            if (wk.Dir < 0f && wk.X < -120f) wk.X = w + 120f;
        }
        // 莉奈落腳時在地面留下一圈漣漪
        float sl = Mathf.Sin(_t * 5.5f), sr = Mathf.Sin(_t * 5.5f + Mathf.Pi);
        float k = Size.Y / 1080f;
        if (_prevL > 0f && sl <= 0f) _ripples.Add(new Ripple { Pos = new Vector2(Size.X * 0.5f - 46f * k, Size.Y * 0.9f) });
        if (_prevR > 0f && sr <= 0f) _ripples.Add(new Ripple { Pos = new Vector2(Size.X * 0.5f + 46f * k, Size.Y * 0.9f) });
        _prevL = sl; _prevR = sr;
        for (int i = _ripples.Count - 1; i >= 0; i--)
        {
            _ripples[i].Age += d;
            if (_ripples[i].Age > 0.9f) _ripples.RemoveAt(i);
        }
        QueueRedraw();
    }

    static Vector2[] Ellipse(float cx, float cy, float rx, float ry, int n = 20)
    {
        var p = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n;
            p[i] = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry);
        }
        return p;
    }

    void Glow(Vector2 c, float r, Color col)
    {
        for (int i = 6; i >= 1; i--)
        {
            float f = i / 6f;
            DrawCircle(c, r * f, new Color(col.R, col.G, col.B, col.A * (1f - f) * 0.5f + 0.012f));
        }
    }

    public override void _Draw()
    {
        float w = Size.X, h = Size.Y;
        if (w < 10f) return;
        float k = h / 1080f;

        // 夜空到柏油路的漸層
        DrawPolygon(new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h) },
            new[] { new Color(0.03f, 0.04f, 0.09f), new Color(0.03f, 0.04f, 0.09f), new Color(0.08f, 0.08f, 0.12f), new Color(0.08f, 0.08f, 0.12f) });
        // 地平線的微光
        DrawRect(new Rect2(0, h * 0.50f, w, h * 0.012f), new Color(0.35f, 0.40f, 0.55f, 0.10f));

        float vis = 1f - _siren;   // 警示燈亮起時，人影和腳步全部淡掉（白髮莉奈的立繪才是主角）

        // 路燈（往後流動；遠處慢）
        for (int layer = 0; layer < 2; layer++)
        {
            float spacing = layer == 0 ? 360f * k : 620f * k;
            float sp = layer == 0 ? 0.35f : 0.8f;
            float yTop = h * (layer == 0 ? 0.34f : 0.22f);
            float yBot = h * (layer == 0 ? 0.52f : 0.60f);
            float off = -(_scroll * sp) % spacing;
            for (float x = off - spacing; x < w + spacing; x += spacing)
            {
                DrawLine(new Vector2(x, yBot), new Vector2(x, yTop), new Color(0.02f, 0.02f, 0.04f, 0.9f), 5f * k * (layer + 1));
                Glow(new Vector2(x, yTop), 120f * k * (layer + 1) * 0.8f, new Color(1f, 0.82f, 0.5f, 0.22f * vis));
                DrawCircle(new Vector2(x, yTop), 6f * k * (layer + 1), new Color(1f, 0.93f, 0.75f, 0.9f * vis));
                // 濕地面的倒影
                DrawColoredPolygon(Ellipse(x, h * (layer == 0 ? 0.66f : 0.80f), 70f * k * (layer + 1), 12f * k * (layer + 1)), new Color(1f, 0.82f, 0.5f, 0.06f * vis));
            }
        }

        // 人影（遠→近）
        for (int layer = 0; layer < 3; layer++)
        {
            float ground = h * (0.60f + layer * 0.10f);
            float alpha = (layer == 0 ? 0.40f : layer == 1 ? 0.62f : 0.85f) * vis;
            foreach (var wk in _walkers)
            {
                if (wk.Layer != layer) continue;
                float s = wk.Scale * k;
                var c = new Color(0.01f, 0.01f, 0.03f, alpha);
                float sw = Mathf.Sin(wk.Phase) * 18f * s;
                float bob = Mathf.Abs(Mathf.Sin(wk.Phase)) * 4f * s;
                float x = wk.X;
                DrawLine(new Vector2(x, ground - 60f * s - bob), new Vector2(x + sw, ground), c, 10f * s);
                DrawLine(new Vector2(x, ground - 60f * s - bob), new Vector2(x - sw, ground), c, 10f * s);
                DrawColoredPolygon(Ellipse(x, ground - 105f * s - bob, 24f * s, 52f * s), c);
                DrawCircle(new Vector2(x + wk.Dir * 2f * s, ground - 168f * s - bob), 16f * s, c);
            }
        }

        // 警示燈：紅藍交替閃爍，從左右兩側打進來
        if (_siren > 0.01f)
        {
            float ph = _t * 3.2f;
            float red = Mathf.Clamp(Mathf.Sin(ph) * 1.6f, 0f, 1f);
            float blue = Mathf.Clamp(-Mathf.Sin(ph) * 1.6f, 0f, 1f);
            float a = _siren;
            var zero = new Color(0, 0, 0, 0);
            DrawPolygon(new[] { new Vector2(0, 0), new Vector2(w * 0.7f, 0), new Vector2(w * 0.7f, h), new Vector2(0, h) },
                new[] { new Color(1f, 0.10f, 0.15f, 0.55f * red * a), new Color(1f, 0.10f, 0.15f, 0f), new Color(1f, 0.10f, 0.15f, 0f), new Color(1f, 0.10f, 0.15f, 0.55f * red * a) });
            DrawPolygon(new[] { new Vector2(w * 0.3f, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(w * 0.3f, h) },
                new[] { new Color(0.1f, 0.3f, 1f, 0f), new Color(0.1f, 0.3f, 1f, 0.55f * blue * a), new Color(0.1f, 0.3f, 1f, 0.55f * blue * a), new Color(0.1f, 0.3f, 1f, 0f) });
            DrawRect(new Rect2(0, 0, w, h), new Color(red * 0.25f, 0.05f * blue, blue * 0.35f, 0.18f * a));
        }
    }
}
