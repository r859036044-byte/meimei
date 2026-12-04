using Godot;
using System.Threading.Tasks;

/// <summary>
/// 序章「沙發聊天」運鏡（MainMenuRuntime 第 N 段）
///
/// 劇本 JSON 用法（只放開關，不用寫鏡頭參數）：
///   { "sofaTalk": "1", ... }   這句開始：換成程式畫的沙發後牆背景，鏡頭開始自動運鏡
///   { "sofaTalk": "0", ... }   這句開始：鏡頭回正、牆背景淡掉
/// 開著的期間，每一句台詞會依說話的人自動換鏡頭：
///   莉奈說話 → 對著臉推近（4 種構圖輪流）；男主說話 → 退開一點的反應鏡頭；
///   男主內心 → 慢推到臉；旁白 → 拉到手機。每個鏡頭到位後還會繼續緩慢推進。
/// 鏡頭是轉動 _camRoot（CG 圖層＋牆背景的共同父層），不動立繪、對話框，也不影響 CG 呼吸晃動。
/// 要調整構圖／速度，改下面「可調參數」就好。
/// </summary>
public partial class MainMenuRuntime
{
    // ═══ 可調參數 ═══════════════════════════════════════════════
    // 莉奈的臉、手機在畫面上的位置（0~1，CG 是 KeepAspectCentered，所以 X 略偏離 CG 原圖的 0.52）
    static readonly Vector2 SofaFace  = new(0.517f, 0.27f);
    static readonly Vector2 SofaPhone = new(0.517f, 0.52f);
    const float SofaShotFrames = 48f;     // 一般換鏡頭的幀數（60＝1 秒），數字大＝更慢更穩
    const float SofaPunchFrames = 14f;    // 重點鏡頭（sofaTalk "2"）的幀數，要快
    const float SofaDriftZoom  = 0.03f;   // 鏡頭到位後繼續慢推的倍率
    const float SofaDriftSec   = 10f;     // 慢推持續秒數

    // 鏡頭：zoom＝倍率；P＝要對準的點；T＝那一點最後落在畫面的位置（對話框蓋住畫面下方約 24%）
    // 一般對話：看得到莉奈上半身，各鏡頭只差一點點；重點鏡頭才拉近到臉
    readonly struct SofaShot
    {
        public readonly float Zoom; public readonly Vector2 P, T;
        public SofaShot(float z, Vector2 p, Vector2 t) { Zoom = z; P = p; T = t; }
    }
    // 莉奈的頭頂在 CG 圖最上緣（約 3.5% 高度）。每個鏡頭用這個算法決定「P 這一點最後落在哪」，
    // 保證頭頂會露在畫面內（距離上緣 SofaHeadMargin），而且不會超過放大後多出來的邊（不露邊）。
    // 牆背景圖往上多畫了 400px（SofaWallFx 的 OffsetTop = -400），所以 CG 可以整張往下移、上方露出牆而不露邊（0.25×1080 ≒ 270px）
    const float SofaTopOverscan = 0.25f;
    const float SofaOpenHeadTop = 0.13f;   // 開場鏡頭頭頂離畫面上緣的比例（0.13 ≒ 140px）。要 CG 更往下就調大；調太大膝蓋會露出來
    const float SofaHeadTop    = 0.035f;   // CG 上頭頂位置（0~1）
    const float SofaHeadMargin = 0.10f;    // 頭頂離畫面上緣預留多少（0.10 ≒ 108px）。覺得鏡頭還太下面就調大、太上面就調小
    static Vector2 SofaHeadSafe(float z, Vector2 p, float x)
        => new(x, Mathf.Min(SofaHeadMargin + z * (p.Y - SofaHeadTop), p.Y * z - 0.002f + SofaTopOverscan));
    static readonly Vector2 SofaBust = new(0.517f, 0.38f);   // 上半身中心
    static readonly SofaShot[] SofaLinaiShots =
    {
        new(1.32f, SofaBust, SofaHeadSafe(1.32f, SofaBust, 0.50f)),
        new(1.38f, SofaBust, SofaHeadSafe(1.38f, SofaBust, 0.48f)),
        new(1.30f, SofaBust, SofaHeadSafe(1.30f, SofaBust, 0.53f)),
    };
    static readonly SofaShot[] SofaHimShots =
    {
        new(1.35f, new Vector2(0.5f, 0.75f), new Vector2(0.5f, SofaOpenHeadTop + 1.35f * (0.75f - SofaHeadTop))),   // 開場鏡頭：倍率 1.35，CG 整張往下移，頭頂離畫面上緣 SofaOpenHeadTop
        new(1.20f, SofaBust, SofaHeadSafe(1.20f, SofaBust, 0.50f)),
    };
    static readonly SofaShot SofaThinkShot = new(1.28f, SofaBust, SofaHeadSafe(1.28f, SofaBust, 0.50f));   // 男主內心
    static readonly SofaShot SofaNarrShot  = new(1.24f, SofaPhone, SofaHeadSafe(1.24f, SofaPhone, 0.50f));  // 旁白
    // 偷看鏡頭（sofaTalk "3"）：鏡頭慢慢往下滑到裙子，之後的台詞都不換鏡頭，直到下一個 "2"（被抓包）把鏡頭馬上拉回臉
    const float SofaPeekFrames = 100f;   // 往下滑的幀數（60＝1 秒）
    static readonly SofaShot SofaPeekShot = new(1.30f, new Vector2(0.5f, 1.0f), new Vector2(0.5f, 1.0f));
    bool _sofaPeek;
    static readonly SofaShot SofaPunchShot = new(1.50f, SofaFace, SofaHeadSafe(1.50f, SofaFace, 0.50f));   // 重點（sofaTalk "2"）：稍微拉近到臉（只有 1.5 倍，還沒走近）
    // 走近鏡頭（sofaTalk "4"）：男主走到莉奈身邊，CG 慢慢放大到近距離，之後的台詞都維持這個近鏡頭，直到 "0"（被絆倒）
    const float SofaApproachFrames = 150f;   // 走近花的幀數（60＝1 秒）
    const float SofaWalkBob = 0.006f;        // 走路時鏡頭上下輕晃的幅度（0.006 ≒ 6px），要關掉就設 0
    static readonly SofaShot SofaCloseShot = new(1.95f, SofaFace, SofaHeadSafe(1.95f, SofaFace, 0.50f));

    // ═══ 狀態 ═══════════════════════════════════════════════════
    Control _camRoot;                 // 鏡頭根節點：BuildUI 建立，包住牆背景＋全部 CG 圖層（平常是原樣）
    SofaWallFx _sofaWall;
    bool  _sofaTalkOn;
    int   _sofaSerial, _sofaLinai, _sofaHim;
    float _sofaZoom = 1f;
    Vector2 _sofaFocus = new(0.5f, 0.5f), _sofaOff;
    int   _sofaShotKey = -1;          // 目前鏡頭編號，連續同一個鏡頭就不重播切換

    static Vector2 SofaClamp(Vector2 off, float z, Vector2 p)
    {   // 放大後內容比畫面大，偏移不能超過多出來的範圍，不然會露出邊
        float e = Mathf.Max(0f, z - 1f);
        return new Vector2(Mathf.Clamp(off.X, -(1f - p.X) * e, p.X * e), Mathf.Clamp(off.Y, -(1f - p.Y) * e, p.Y * e + SofaTopOverscan));
    }

    void SofaApply(float z, Vector2 p, Vector2 off)
    {
        if (_camRoot == null || !IsInstanceValid(_camRoot)) return;
        off = SofaClamp(off, z, p);
        _sofaZoom = z; _sofaFocus = p; _sofaOff = off;
        var sz = _camRoot.Size;
        _camRoot.PivotOffset = new Vector2(p.X * sz.X, p.Y * sz.Y);
        _camRoot.Scale = new Vector2(z, z);
        _camRoot.Position = new Vector2(off.X * sz.X, off.Y * sz.Y);
    }

    /// <summary>每句台詞開始時呼叫（序章播放迴圈）：處理 sofaTalk 開關，並依說話者換鏡頭。</summary>
    void SofaTalkStep(PrologueLine line)
    {
        string m = line.sofaTalk?.Trim();
        bool punch = m == "2";
        bool peek = m == "3";
        bool approach = m == "4";
        if (m == "1" || m == "2" || m == "0") _sofaPeek = false;
        if (peek || approach) _sofaPeek = true;
        if (m == "1") SofaTalkStart();
        else if (m == "0") { SofaTalkStop(Replaying); return; }
        if (!_sofaTalkOn || Replaying || string.IsNullOrEmpty(line.text)) return;

        string spk = (line.speaker ?? "").Trim();
        SofaShot s; int key;
        if (_sofaPeek && !peek && !approach) return;   // 偷看／走近中：維持目前的鏡頭，直到下一個 "2"／"0"
        if (approach)                 { s = SofaCloseShot; key = 60; }
        else if (peek)                { s = SofaPeekShot; key = 50; }
        else if (punch)               { s = SofaPunchShot; key = 40; }
        else if (spk == "莉奈")       { int i = _sofaLinai++ % SofaLinaiShots.Length; s = SofaLinaiShots[i]; key = i; }
        else if (spk == "男主")       { int i = _sofaHim++ % SofaHimShots.Length;     s = SofaHimShots[i];   key = 10 + i; }
        else if (spk.StartsWith("男主")) { s = SofaThinkShot; key = 20; }   // 男主（內心）
        else                          { s = SofaNarrShot; key = 30; }
        if (key == _sofaShotKey) return;   // 同一個鏡頭：讓它繼續慢推
        bool firstShot = _sofaShotKey == -1;   // 沙發聊天的第一個鏡頭：直接到位，不要從全景慢慢推（一開始就不會看到裙底）
        _sofaShotKey = key;
        _ = SofaGoShotAsync(s, punch, firstShot, approach ? SofaApproachFrames : peek ? SofaPeekFrames : -1f, approach);
    }

    void SofaTalkStart()
    {
        if (_sofaTalkOn || _camRoot == null) return;
        _sofaTalkOn = true; _sofaLinai = _sofaHim = 0; _sofaShotKey = -1; _sofaPeek = false;
        _sofaSerial++;
        _sofaWall = new SofaWallFx { Name = "SofaWall" };
        _camRoot.AddChild(_sofaWall);
        _camRoot.MoveChild(_sofaWall, 0);                       // 在 CG 圖層後面
        ApplyStretchAnchor(_sofaWall, Vector2.Zero, Vector2.One, Vector2.Zero, Vector2.Zero);
        SofaApply(1f, new Vector2(0.5f, 0.5f), Vector2.Zero);
        if (!Replaying)
        {
            _sofaWall.Modulate = new Color(1, 1, 1, 0);
            var tw = CreateTween();
            tw.TweenProperty(_sofaWall, "modulate:a", 1f, 0.35f);
        }
    }

    /// <summary>immediate＝true：馬上歸位（讀檔快轉、播完序章）；否則 0.4 秒內鏡頭回正、牆背景淡掉。</summary>
    void SofaTalkStop(bool immediate)
    {
        if (!_sofaTalkOn && _sofaWall == null) { if (immediate) SofaApplyReset(); return; }
        _sofaTalkOn = false; _sofaShotKey = -1;
        int my = ++_sofaSerial;
        if (immediate || _camRoot == null || !IsInstanceValid(_camRoot)) { SofaApplyReset(); return; }
        _ = SofaEaseOutAsync(my);
    }

    void SofaApplyReset()
    {
        if (_sofaWall != null && IsInstanceValid(_sofaWall)) _sofaWall.QueueFree();
        _sofaWall = null;
        _sofaZoom = 1f; _sofaFocus = new Vector2(0.5f, 0.5f); _sofaOff = Vector2.Zero;
        if (_camRoot != null && IsInstanceValid(_camRoot))
        { _camRoot.Scale = Vector2.One; _camRoot.Position = Vector2.Zero; _camRoot.PivotOffset = Vector2.Zero; }
    }

    async Task SofaEaseOutAsync(int my)
    {
        float z0 = _sofaZoom; Vector2 p0 = _sofaFocus, o0 = _sofaOff;
        var wall = _sofaWall;
        float dur = 0.4f, t = 0f;
        while (t < dur)
        {
            if (my != _sofaSerial) return;
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / dur, 0f, 1f); k = k * k * (3f - 2f * k);
            SofaApply(Mathf.Lerp(z0, 1f, k), p0.Lerp(new Vector2(0.5f, 0.5f), k), o0.Lerp(Vector2.Zero, k));
            if (wall != null && IsInstanceValid(wall)) wall.Modulate = new Color(1, 1, 1, 1f - k);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (my == _sofaSerial) SofaApplyReset();
    }

    async Task SofaGoShotAsync(SofaShot s, bool punch, bool instant = false, float frames = -1f, bool walk = false)
    {
        int my = ++_sofaSerial;
        float z0 = _sofaZoom; Vector2 p0 = _sofaFocus, o0 = _sofaOff;
        Vector2 o1 = s.T - s.P;   // P 這一點要移到 T：以 P 為轉動中心，偏移量就是 T-P
        float dur = instant ? 0f : (frames > 0f ? frames : (punch ? SofaPunchFrames : SofaShotFrames)) / 60f, t = 0f;
        while (t < dur)
        {
            if (my != _sofaSerial || !_sofaTalkOn) return;
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / dur, 0f, 1f); k = punch ? 1f - Mathf.Pow(1f - k, 3f) : k * k * (3f - 2f * k);   // 重點：先快後慢；一般：平滑起停
            Vector2 oo = o0.Lerp(o1, k);
            if (walk) oo.Y += SofaWalkBob * Mathf.Sin(t * 11f) * (1f - k);   // 走路的上下輕晃，越靠近越小
            SofaApply(Mathf.Lerp(z0, s.Zoom, k), p0.Lerp(s.P, k), oo);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (instant) SofaApply(s.Zoom, s.P, o1);
        // 到位後繼續慢推，直到下一個鏡頭開始
        t = 0f;
        while (t < SofaDriftSec)
        {
            if (my != _sofaSerial || !_sofaTalkOn) return;
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / SofaDriftSec, 0f, 1f); k = k * (2f - k);
            SofaApply(s.Zoom + SofaDriftZoom * k, s.P, o1);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}

/// <summary>
/// 程式畫的「沙發後面的牆」：淡紫灰牆面＋天花板飾線＋左邊窗簾＋右邊立燈（參考 bg_LivingRoom 的牆色與黑色描線）。
/// 放在沙發 CG 的後面；全程用 _Draw 畫，沒有任何圖檔。要換顏色改 _Draw 裡的 Color。
/// </summary>
public partial class SofaWallFx : Control
{
    static readonly Color Line = new(0.08f, 0.08f, 0.12f, 0.85f);

    bool _hasTex;
    public SofaWallFx() { MouseFilter = MouseFilterEnum.Ignore; }

    // 背景圖：Resources/Backgrounds/bg_SofaWall.png，放大＋模糊；找不到圖就用下面程式畫的牆
    public override void _Ready()
    {
        Texture2D tex = null;
        const string path = "res://Resources/Backgrounds/bg_SofaWall.png";
        if (ResourceLoader.Exists(path)) tex = GD.Load<Texture2D>(path);
        else
        {
            var img = Image.LoadFromFile(ProjectSettings.GlobalizePath(path));
            if (img != null) tex = ImageTexture.CreateFromImage(img);
        }
        if (tex == null) return;
        _hasTex = true;
        var tr = new TextureRect { Texture = tex, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore };
        tr.SetAnchorsPreset(LayoutPreset.FullRect);
        tr.OffsetLeft = -80; tr.OffsetTop = -400; tr.OffsetRight = 80; tr.OffsetBottom = 50;   // 放大：多出邊，模糊才不會露邊
        var sh = new Shader { Code = @"shader_type canvas_item;
uniform float radius = 3.4;   // 取樣間距（像素），搭配 ±5 格 ≒ 高斯 sigma 約 8px
void fragment(){ vec2 px = TEXTURE_PIXEL_SIZE * radius; vec4 c = vec4(0.0); float ws = 0.0;
  for(int x=-5;x<=5;x++) for(int y=-5;y<=5;y++){
    float w = exp(-(float(x*x+y*y)) / (2.0 * 2.5 * 2.5));
    c += texture(TEXTURE, UV + vec2(float(x),float(y))*px) * w; ws += w; }
  COLOR = c / ws; }" };
        tr.Material = new ShaderMaterial { Shader = sh };
        AddChild(tr);
    }

    public override void _Draw()
    {
        if (_hasTex) return;
        var sz = Size; float W = sz.X, H = sz.Y;
        if (W < 2f || H < 2f) return;

        // 牆面：上亮下暗
        var top = new Color(0.95f, 0.94f, 0.97f); var bot = new Color(0.83f, 0.82f, 0.88f);
        DrawPolygon(new[] { new Vector2(0, 0), new Vector2(W, 0), new Vector2(W, H), new Vector2(0, H) }, new[] { top, top, bot, bot });

        // 窗簾（左邊）：交錯的亮暗布條＋皺褶線＋綁帶
        float cw = W * 0.27f, cy0 = H * 0.07f, cy1 = H * 0.98f;
        int n = 8;
        for (int i = 0; i < n; i++)
        {
            float x0 = cw * i / n, x1 = cw * (i + 1) / n;
            var c = (i % 2 == 0) ? new Color(0.98f, 0.98f, 1f) : new Color(0.89f, 0.89f, 0.95f);
            var c2 = c.Darkened(0.06f);
            DrawPolygon(new[] { new Vector2(x0, cy0), new Vector2(x1, cy0), new Vector2(x1, cy1), new Vector2(x0, cy1) }, new[] { c, c, c2, c2 });
        }
        for (int i = 1; i < n; i++)
        {
            float x = cw * i / n; var pts = new Vector2[7];
            for (int j = 0; j < 7; j++) pts[j] = new Vector2(x + Mathf.Sin(j * 1.1f + i) * 4f, Mathf.Lerp(cy0, cy1, j / 6f));
            DrawPolyline(pts, new Color(Line.R, Line.G, Line.B, 0.35f), 2f, true);
        }
        DrawRect(new Rect2(0, H * 0.40f, cw, 14f), new Color(0.78f, 0.74f, 0.86f));   // 綁帶
        DrawRect(new Rect2(0, H * 0.40f, cw, 14f), Line, false, 2f);
        DrawLine(new Vector2(cw, cy0), new Vector2(cw, cy1), Line, 3f, true);

        // 天花板飾線
        DrawRect(new Rect2(0, 0, W, H * 0.07f), new Color(0.98f, 0.98f, 1f));
        DrawLine(new Vector2(0, H * 0.07f), new Vector2(W, H * 0.07f), Line, 4f, true);
        DrawLine(new Vector2(0, H * 0.052f), new Vector2(W, H * 0.052f), new Color(Line.R, Line.G, Line.B, 0.45f), 2f, true);

        // 立燈（右邊）：光暈＋燈罩＋燈桿
        float lx = W * 0.88f, sy0 = H * 0.10f, sy1 = H * 0.24f;
        for (int i = 6; i >= 1; i--)
            DrawCircle(new Vector2(lx, (sy0 + sy1) * 0.5f), 70f * i, new Color(1f, 0.95f, 0.72f, 0.05f));
        DrawLine(new Vector2(lx, sy1), new Vector2(lx, H), Line, 6f, true);
        var shade = new[] { new Vector2(lx - W * 0.05f, sy0), new Vector2(lx + W * 0.05f, sy0), new Vector2(lx + W * 0.085f, sy1), new Vector2(lx - W * 0.085f, sy1) };
        DrawPolygon(shade, new[] { new Color(1f, 0.97f, 0.86f), new Color(1f, 0.97f, 0.86f), new Color(1f, 0.93f, 0.74f), new Color(1f, 0.93f, 0.74f) });
        DrawPolyline(new[] { shade[0], shade[1], shade[2], shade[3], shade[0] }, Line, 3f, true);
    }
}
