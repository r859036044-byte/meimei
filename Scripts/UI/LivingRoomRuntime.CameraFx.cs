using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

/// <summary>
/// LivingRoom 劇情演出：鏡頭縮放（camZoom）＋衝擊特效（impact）
///
/// 劇本 JSON 用法（同一行可以一起寫，會同時進行；都在該行台詞出現「之前」播完）：
///   "camZoom": "倍率,幀數,焦點X,焦點Y"   鏡頭推近（只縮放背景＋立繪，不動台詞框、CG）
///                                         焦點 0~1（0.5,0.5＝畫面中心），省略就沿用上一次；
///                                         "1" 或 "1,1" ＝ 復原（幀數 1 ＝ 瞬間）
///   "impact":  "強度,幀數"                白閃＋畫面震動＋鏡頭衝撞，強度 1＝標準（可 0.3~2），幀數預設 30
///
/// 例：{ "text": "砰！", "se": "maoudamashii_impact09", "impact": "1.4,36", "camZoom": "1.2,14,0.5,0.42" }
/// 每段劇本播完（PlayDialogueAsync 結束）會自動把鏡頭復原。
/// </summary>
public partial class LivingRoomRuntime
{
    float   _camZoom  = 1f;                     // 目前鏡頭倍率
    float   _camPunch = 1f;                     // 衝擊時額外的瞬間放大
    Vector2 _camFocus = new(0.5f, 0.5f);        // 縮放焦點（0~1）
    float   _camTilt;                           // 鏡頭垂直平移（-1 最上 ~ 1 最下；正值＝往下看，內容往上移；放大後才看得出來）
    float   _bgBlurR;                           // 背景模糊半徑（像素，0＝不模糊）
    ShaderMaterial _bgBlurMat;
    float   _camPan;                            // 鏡頭水平平移（-1 最左 ~ 1 最右；放大後才看得出來）
    int     _impactSerial;                      // 新的衝擊會中斷舊的

    static float ParseF(string s, float def)
        => float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : def;

    List<Control> CameraTargets()
    {
        var list = new List<Control>();
        if (_bgImage != null) list.Add(_bgImage);
        if (_trueEndSpine != null) list.Add(_trueEndSpine);
        var pr = _panel?.GetNodeOrNull<Control>("PortraitFloatRoot");
        if (pr != null) list.Add(pr);
        var tf = _panel?.GetNodeOrNull<Control>("KitchenFoodFx");   // 餐桌前景層：跟著鏡頭一起縮放，才對得上背景
        if (tf != null) list.Add(tf);
        return list;
    }

    void ApplyCamera()
    {
        // 餐桌前景（桌面＋菜）一定要在立繪「正上方」：其他層後來插進來也不能讓莉奈（頭髮／身體）蓋到菜
        {
            var kf = _panel?.GetNodeOrNull<Control>("KitchenFoodFx");
            if (kf != null && _portraitLayer != null && GodotObject.IsInstanceValid(_portraitLayer) && _portraitLayer.GetParent() == _panel)
            {
                int want = _portraitLayer.GetIndex() + 1;
                if (kf.GetIndex() != want) _panel.MoveChild(kf, Mathf.Min(want, _panel.GetChildCount() - 1));
            }
        }
        float z = Mathf.Max(0.1f, _camZoom * _camPunch);
        foreach (var c in CameraTargets())
        {
            c.PivotOffset = new Vector2(c.Size.X * _camFocus.X, c.Size.Y * _camFocus.Y);
            c.Scale = new Vector2(z, z);
            // 平移：放大後內容比畫面寬，往左推內容＝鏡頭向右看（上限剛好到畫面邊緣，不會露出黑邊）
            c.Position = new Vector2(-_camPan * (z - 1f) * 0.5f * c.Size.X, -_camTilt * (z - 1f) * 0.5f * c.Size.Y);
        }
    }

    // 深夜街頭（StreetWalkFx）：street "1" 開始 / "2" 藍紅警示燈亮 / "0" 結束。放在立繪後面、對話框前面。
    void HandleStreetFx(string raw)
    {
        if (_panel == null || string.IsNullOrWhiteSpace(raw)) return;
        string v = raw.Trim();
        var ex = _panel.GetNodeOrNull<StreetWalkFx>("StreetWalkFx");
        if (v == "0") { ex?.StopAndFree(); return; }
        if (ex == null)
        {
            ex = new StreetWalkFx();
            _panel.AddChild(ex);
            if (_portraitLayer != null && GodotObject.IsInstanceValid(_portraitLayer) && _portraitLayer.GetParent() == _panel)
                _panel.MoveChild(ex, _portraitLayer.GetIndex());
            else PlaceFxBelowUi(ex);
            ex.FadeIn();
        }
        if (v == "2") ex.SirenOn();
    }

    /// <summary>劇本播完時呼叫：鏡頭、震動全部歸位。</summary>
    void ResetCameraFx()
    {
        _impactSerial++;
        _panel?.GetNodeOrNull<StreetWalkFx>("StreetWalkFx")?.QueueFree();
        KitchenFoodFx.Clear(_panel);   // 劇本播完：清掉餐桌前景
        _camTilt = 0f; _bgBlurR = 0f; if (_bgBlurMat != null) _bgBlurMat.SetShaderParameter("blur", 0f);
        _camZoom = 1f; _camPunch = 1f; _camPan = 0f; _camFocus = new Vector2(0.5f, 0.5f);
        ApplyCamera();
        if (_panel != null) _panel.Position = Vector2.Zero;
        _memoryA = 0f;
        if (_memoryFilter != null && GodotObject.IsInstanceValid(_memoryFilter)) _memoryFilter.Visible = false;
        _vignetteA = 0f;
        if (_vignette != null && GodotObject.IsInstanceValid(_vignette)) _vignette.Modulate = new Color(1, 1, 1, 0);
    }

    async Task HandleCameraFxAsync(DialogueSystem.DialogueLine line)
    {
        HandleStreetFx(line.street);
        Task zoom = Task.CompletedTask, hit = Task.CompletedTask;
        if (!string.IsNullOrWhiteSpace(line.camZoom)) zoom = CamZoomAsync(line.camZoom);
        if (!string.IsNullOrWhiteSpace(line.impact))  hit  = ImpactAsync(line.impact);
        Task pan = string.IsNullOrWhiteSpace(line.camPan) ? Task.CompletedTask : CamPanAsync(line.camPan);
        Task split = string.IsNullOrWhiteSpace(line.cgSplit) ? Task.CompletedTask : CGSplitAsync(line.cgSplit);
        Task vig = string.IsNullOrWhiteSpace(line.vignette) ? Task.CompletedTask : VignetteAsync(line.vignette);
        Task mem = string.IsNullOrWhiteSpace(line.memoryFilter) ? Task.CompletedTask : MemoryFilterAsync(line.memoryFilter);
        Task tilt = string.IsNullOrWhiteSpace(line.camTilt) ? Task.CompletedTask : CamTiltAsync(line.camTilt);
        Task blur = string.IsNullOrWhiteSpace(line.bgBlur) ? Task.CompletedTask : BgBlurAsync(line.bgBlur);
        // cgAsync 這句：CG 動畫不等，背景上下移／模糊也一起在背景跑，才會和 CG 同步
        if (line.cgAsync) await Task.WhenAll(zoom, hit, pan, split, vig, mem);
        else await Task.WhenAll(zoom, hit, pan, split, vig, mem, tilt, blur);
    }

    async Task CamZoomAsync(string raw)
    {
        var p = raw.Split(',');
        float target = Mathf.Max(0.1f, ParseF(p[0], 1f));
        float frames = p.Length > 1 ? ParseF(p[1], 20f) : 20f;
        if (p.Length > 3) _camFocus = new Vector2(Mathf.Clamp(ParseF(p[2], 0.5f), 0f, 1f), Mathf.Clamp(ParseF(p[3], 0.5f), 0f, 1f));
        else if (target <= 1.0001f) _camFocus = new Vector2(0.5f, 0.5f);

        float dur = frames / 60f;
        if (dur <= 0.02f) { _camZoom = target; ApplyCamera(); return; }
        float start = _camZoom, t = 0f;
        while (t < dur)
        {
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / dur, 0f, 1f);
            k = 1f - Mathf.Pow(1f - k, 3f);            // ease-out：一開始衝得快，最後慢慢停
            _camZoom = Mathf.Lerp(start, target, k);
            ApplyCamera();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _camZoom = target; ApplyCamera();
    }

    // ─────────────────────────────────────────────────────────────
    // 照片裂開：把某一層 CG 的圖從中間裂成兩片（鋸齒裂縫），往兩側歪斜、掉落
    // ─────────────────────────────────────────────────────────────
    Control _splitRoot;
    int     _splitLayer = -1;

    void FreeSplit()
    {
        if (_splitRoot != null && IsInstanceValid(_splitRoot)) _splitRoot.QueueFree();
        _splitRoot = null; _splitLayer = -1;
    }

    /// <summary>cgSplit："層,幀數"（層預設 1，幀數預設 100）。裂縫沿全家福「男主+爸爸 | 莉奈+媽媽」之間蔓延、撕開。</summary>
    async Task CGSplitAsync(string raw)
    {
        var p = raw.Split(',');
        int layer = (int)ParseF(p[0], 1f);
        float frames = p.Length > 1 ? ParseF(p[1], 100f) : 100f;
        if (layer < 0 || layer >= _cgImages.Length || _cgImages[layer] == null || _cgImages[layer].Texture == null) return;

        var tex = _cgImages[layer].Texture;
        FreeSplit();

        Vector2 sz = _panel.Size, ts = tex.GetSize();
        float W = sz.X, H = sz.Y;
        // 裂縫（歸一化 x,y）：頂端切在爸爸與媽媽之間，向下繞過男主頭、再穿過莉奈抱著哥哥手臂的地方
        float[,] cr = {
            {0.500f,0.00f},{0.514f,0.09f},{0.503f,0.18f},{0.521f,0.30f},{0.509f,0.40f},{0.486f,0.47f},
            {0.499f,0.54f},{0.469f,0.62f},{0.481f,0.72f},{0.460f,0.82f},{0.473f,0.91f},{0.464f,1.00f} };
        int n = cr.GetLength(0);
        var crack = new Vector2[n];
        for (int i = 0; i < n; i++) crack[i] = new Vector2(cr[i, 0] * W, cr[i, 1] * H);

        Vector2 UVOf(Vector2 pt) => new Vector2(pt.X / W * ts.X, pt.Y / H * ts.Y);

        var left = new System.Collections.Generic.List<Vector2> { new Vector2(0, 0) };
        left.AddRange(crack); left.Add(new Vector2(0, H));
        var right = new System.Collections.Generic.List<Vector2> { crack[0], new Vector2(W, 0), new Vector2(W, H) };
        for (int i = n - 1; i >= 1; i--) right.Add(crack[i]);

        _splitRoot = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _splitRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _panel.AddChild(_splitRoot);
        _panel.MoveChild(_splitRoot, _cgImages[layer].GetIndex() + 1);
        _splitLayer = layer;

        Vector2 pivot = crack[n - 1];
        Node2D MakePiece(System.Collections.Generic.List<Vector2> pts)
        {
            var holder = new Node2D { Position = pivot };
            var poly = new Polygon2D { Texture = tex };
            var arr = new Vector2[pts.Count]; var uv = new Vector2[pts.Count];
            for (int i = 0; i < pts.Count; i++) { arr[i] = pts[i] - pivot; uv[i] = UVOf(pts[i]); }
            poly.Polygon = arr; poly.UV = uv;
            holder.AddChild(poly);
            _splitRoot.AddChild(holder);
            return holder;
        }
        var pl = MakePiece(left);
        var pr = MakePiece(right);

        // 裂痕：白線（會由上往下蔓延）＋ 兩條小分岔
        var line = new Line2D { Width = 7f, DefaultColor = new Color(1f, 1f, 1f, 0.95f), Points = new Vector2[] { crack[0], crack[0] } };
        var br1  = new Line2D { Width = 4f, DefaultColor = new Color(1f, 1f, 1f, 0.9f) };
        var br2  = new Line2D { Width = 4f, DefaultColor = new Color(1f, 1f, 1f, 0.9f) };
        Vector2[] b1 = { crack[4], crack[4] + new Vector2(-0.030f * W, 0.045f * H), crack[4] + new Vector2(-0.052f * W, 0.040f * H) };
        Vector2[] b2 = { crack[7], crack[7] + new Vector2( 0.028f * W, 0.040f * H), crack[7] + new Vector2( 0.045f * W, 0.075f * H) };
        _splitRoot.AddChild(line); _splitRoot.AddChild(br1); _splitRoot.AddChild(br2);

        _cgImages[layer].Texture = null;

        // 碎片：沿裂縫迸出的小三角
        var rng = new RandomNumberGenerator(); rng.Randomize();
        const int shardN = 9;
        var sh = new Node2D[shardN]; var sv = new Vector2[shardN]; var sw = new float[shardN];
        for (int i = 0; i < shardN; i++)
        {
            float u = rng.RandfRange(0.06f, 0.94f) * (n - 1);
            int i0 = Mathf.Min((int)u, n - 2);
            Vector2 c = crack[i0].Lerp(crack[i0 + 1], u - i0);
            float r = rng.RandfRange(22f, 55f);
            var a = new Vector2(rng.RandfRange(-r, r), rng.RandfRange(-r, r));
            var b = new Vector2(rng.RandfRange(-r, r), rng.RandfRange(-r, r));
            var d = new Vector2(rng.RandfRange(-r, r), rng.RandfRange(-r, r));
            var poly = new Polygon2D { Texture = tex, Polygon = new[] { a, b, d }, UV = new[] { UVOf(c + a), UVOf(c + b), UVOf(c + d) } };
            var h = new Node2D { Position = c, Visible = false };
            h.AddChild(poly); _splitRoot.AddChild(h);
            sh[i] = h; sv[i] = new Vector2(rng.RandfRange(-380f, 380f), rng.RandfRange(-420f, -60f)); sw[i] = rng.RandfRange(-6f, 6f);
        }

        float dur = Mathf.Max(0.4f, frames / 60f), t = 0f;
        const float growEnd = 0.26f;                    // 前 26%：裂縫由上蔓延到底（照片微顫、越來越劇烈）
        const float snapEnd = 0.34f;                    // 之後：猛然撕開
        bool shardsOn = false; float shardT = 0f;
        while (t < dur)
        {
            float dt = (float)GetProcessDeltaTime();
            t += dt;
            float k = Mathf.Clamp(t / dur, 0f, 1f);
            if (k < growEnd)
            {
                float g = k / growEnd;
                float reveal = g * g * (3f - 2f * g) * (n - 1);          // 先慢後快的蔓延
                int full = Mathf.Min((int)reveal, n - 2);
                var pts = new System.Collections.Generic.List<Vector2>();
                for (int i = 0; i <= full; i++) pts.Add(crack[i]);
                pts.Add(crack[full].Lerp(crack[full + 1], reveal - full));
                line.Points = pts.ToArray();
                if (reveal > 4f)  br1.Points = b1;
                if (reveal > 7f)  br2.Points = b2;
                float shake = 1.5f + 4.5f * g;
                pl.Position = pivot + new Vector2(rng.RandfRange(-shake, shake), rng.RandfRange(-shake, shake));
                pr.Position = pivot + new Vector2(rng.RandfRange(-shake, shake), rng.RandfRange(-shake, shake));
            }
            else
            {
                if (!shardsOn)
                {
                    shardsOn = true; line.Points = crack;
                    foreach (var s in sh) s.Visible = true;
                }
                float m = (k - growEnd) / (1f - growEnd);                 // 0→1
                float sn = Mathf.Clamp(m / ((snapEnd - growEnd) / (1f - growEnd) * 1.6f), 0f, 1f);
                float snap = 1f - Mathf.Pow(1f - sn, 3f);                  // 猛然撕開（快速 ease-out）
                float slow = m * m;                                        // 之後越掉越快
                float rotL = Mathf.DegToRad(9f * snap + 7f * m);
                float rotR = Mathf.DegToRad(5f * snap + 4f * m);
                pl.Rotation = -rotL; pr.Rotation = rotR;
                // 男主＋爸爸（左）較重：下墜更多；莉奈＋媽媽（右）被甩開、掉得較少
                pl.Position = pivot + new Vector2(-95f * snap - 40f * m, 26f * snap + 190f * slow);
                pr.Position = pivot + new Vector2( 95f * snap + 40f * m, -8f * snap +  80f * slow);
                float shade = Mathf.Lerp(1f, 0.68f, m);
                var tint = new Color(shade, shade, shade * 1.03f, 1f);
                pl.Modulate = tint; pr.Modulate = tint;
                line.Width = Mathf.Lerp(14f, 0f, Mathf.Clamp(m * 4f, 0f, 1f));
                line.Modulate = new Color(1, 1, 1, Mathf.Clamp(1f - m * 3f, 0f, 1f));
                br1.Modulate = line.Modulate; br2.Modulate = line.Modulate;
                shardT += dt;
                for (int i = 0; i < shardN; i++)
                {
                    sv[i] += new Vector2(0f, 1500f * dt);
                    sh[i].Position += sv[i] * dt;
                    sh[i].Rotation += sw[i] * dt;
                    sh[i].Modulate = new Color(1, 1, 1, Mathf.Clamp(1f - shardT / 1.1f, 0f, 1f));
                }
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        line.QueueFree(); br1.QueueFree(); br2.QueueFree();
        foreach (var s in sh) if (IsInstanceValid(s)) s.QueueFree();
    }

    /// <summary>camPan："X,幀數,倍率"。X：-1 最左 ~ 1 最右；倍率省略＝目前倍率（還沒放大就用 1.35）。"0" ＝ 回正並復原倍率。</summary>
    async Task CamPanAsync(string raw)
    {
        var p = raw.Split(',');
        float targetPan = Mathf.Clamp(ParseF(p[0], 0f), -1f, 1f);
        float frames = p.Length > 1 ? ParseF(p[1], 60f) : 60f;
        float targetZoom = p.Length > 2 ? Mathf.Max(1f, ParseF(p[2], 1.35f)) : (_camZoom > 1.001f ? _camZoom : 1.35f);
        if (p.Length == 1 && Mathf.Abs(targetPan) < 0.001f) targetZoom = 1f;
        _camFocus = new Vector2(0.5f, 0.5f);

        float dur = frames / 60f;
        if (dur <= 0.02f) { _camPan = targetPan; _camZoom = targetZoom; ApplyCamera(); return; }
        float p0 = _camPan, z0 = _camZoom, t = 0f;
        while (t < dur)
        {
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / dur, 0f, 1f);
            k = k * k * (3f - 2f * k);                  // ease-in-out：像人慢慢轉頭
            _camPan  = Mathf.Lerp(p0, targetPan, k);
            _camZoom = Mathf.Lerp(z0, targetZoom, k);
            ApplyCamera();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _camPan = targetPan; _camZoom = targetZoom; ApplyCamera();
    }

    /// <summary>camTilt："Y,幀數"。Y：-1 最上 ~ 1 最下（正值＝視角往下看，背景往上移）；需要鏡頭已放大（camZoom）才看得出來。"0" ＝ 回正。</summary>
    int _tiltSerial, _blurSerial;   // 新的視角／模糊指令開始時，舊的（背景跑的）自動中止
    async Task CamTiltAsync(string raw)
    {
        int mySerial = ++_tiltSerial;
        var p = raw.Split(',');
        float target = Mathf.Clamp(ParseF(p[0], 0f), -1f, 1f);
        float dur = (p.Length > 1 ? ParseF(p[1], 60f) : 60f) / 60f;
        if (dur <= 0.02f) { _camTilt = target; ApplyCamera(); return; }
        float s0 = _camTilt, t = 0f;
        while (t < dur)
        {
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / dur, 0f, 1f); k = k * k * (3f - 2f * k);   // ease-in-out：像低頭
            if (mySerial != _tiltSerial) return;
            _camTilt = Mathf.Lerp(s0, target, k); ApplyCamera();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _camTilt = target; ApplyCamera();
    }

    /// <summary>bgBlur："半徑px,幀數"。背景模糊（對焦到眼前的人身上）；"0,幀數" ＝ 清晰。</summary>
    async Task BgBlurAsync(string raw)
    {
        int mySerial = ++_blurSerial;
        if (_bgImage == null) return;
        var p = raw.Split(',');
        float target = Mathf.Max(0f, ParseF(p[0], 10f));
        float dur = (p.Length > 1 ? ParseF(p[1], 40f) : 40f) / 60f;
        if (_bgBlurMat == null)
        {
            _bgBlurMat = new ShaderMaterial { Shader = new Shader { Code = @"
shader_type canvas_item;
uniform float blur = 0.0;
varying vec4 vcol;
void vertex() { vcol = COLOR; }
void fragment() {
    vec4 c = texture(TEXTURE, UV);
    if (blur > 0.05) {
        vec2 px = TEXTURE_PIXEL_SIZE * blur;
        vec4 sum = c; float w = 1.0;
        for (int i = 0; i < 12; i++) {
            float a = 6.2831853 * float(i) / 12.0;
            vec2 o = vec2(cos(a), sin(a)) * px;
            sum += texture(TEXTURE, UV + o * 0.5);
            sum += texture(TEXTURE, UV + o);
            w += 2.0;
        }
        c = sum / w;
    }
    COLOR = c * vcol;
}" } };
            _bgBlurMat.SetShaderParameter("blur", 0f);
        }
        _bgImage.Material = _bgBlurMat;
        float start = _bgBlurR, t = 0f;
        while (t < dur)
        {
            t += (float)GetProcessDeltaTime();
            if (mySerial != _blurSerial) return;
            _bgBlurR = Mathf.Lerp(start, target, Mathf.Clamp(t / dur, 0f, 1f));
            _bgBlurMat.SetShaderParameter("blur", _bgBlurR);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _bgBlurR = target; _bgBlurMat.SetShaderParameter("blur", target);
    }

    async Task ImpactAsync(string raw)
    {
        if (_panel == null) return;
        var p = raw.Split(',');
        float s   = Mathf.Clamp(ParseF(p[0], 1f), 0.05f, 3f);
        float dur = (p.Length > 1 ? ParseF(p[1], 30f) : 30f) / 60f;
        if (dur < 0.1f) dur = 0.1f;
        int serial = ++_impactSerial;

        // 白閃
        var flash = new ColorRect
        {
            Color = new Color(1f, 1f, 1f, Mathf.Clamp(0.55f + 0.25f * s, 0f, 0.9f)),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _panel.AddChild(flash);
        if (_fadeOverlay != null && _fadeOverlay.GetParent() == _panel) _panel.MoveChild(_fadeOverlay, _panel.GetChildCount() - 1);
        float flashA = flash.Color.A, flashDur = Mathf.Min(0.28f, dur);

        var rng = new RandomNumberGenerator(); rng.Randomize();
        float amp = 34f * s;            // 震動幅度（px）
        float punch = 0.07f * s;        // 衝撞放大量
        float t = 0f;
        while (t < dur)
        {
            if (serial != _impactSerial) break;
            t += (float)GetProcessDeltaTime();
            float k = Mathf.Clamp(t / dur, 0f, 1f);
            float decay = (1f - k) * (1f - k);

            _panel.Position = new Vector2(rng.RandfRange(-1f, 1f), rng.RandfRange(-1f, 1f)) * amp * decay;
            // 衝撞：瞬間放大後彈回
            _camPunch = 1f + punch * Mathf.Exp(-7f * k) * Mathf.Cos(k * 18f);
            ApplyCamera();
            if (GodotObject.IsInstanceValid(flash))
                flash.Color = new Color(1f, 1f, 1f, flashA * Mathf.Clamp(1f - t / flashDur, 0f, 1f));

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (GodotObject.IsInstanceValid(flash)) flash.QueueFree();
        if (serial == _impactSerial)
        {
            _panel.Position = Vector2.Zero;
            _camPunch = 1f; ApplyCamera();
        }
    }

    // ── 視角黑霧（四周變暗的暈影）─────────────────────────────
    // 劇本："vignette": "強度,幀數"   強度 0~1（0＝關掉），幀數預設 30
    TextureRect _vignette;
    float _vignetteA;

    void EnsureVignette()
    {
        if (_vignette != null && GodotObject.IsInstanceValid(_vignette)) return;
        var g = new Gradient();
        g.SetColor(0, new Color(0, 0, 0, 0));
        g.SetOffset(0, 0.38f);
        g.SetColor(1, new Color(0, 0, 0, 1));
        g.SetOffset(1, 1.0f);
        g.AddPoint(0.72f, new Color(0, 0, 0, 0.55f));
        var tex = new GradientTexture2D
        {
            Gradient = g, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1.08f, 1.0f),
            Width = 512, Height = 288,
        };
        _vignette = new TextureRect
        {
            Texture = tex, StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0),
        };
        _vignette.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _panel.AddChild(_vignette);
        // 放在台詞框和名字欄下面（蓋住背景／立繪／CG，但不蓋台詞）
        PlaceFxBelowUi(_vignette);
    }

    async Task VignetteAsync(string raw)
    {
        if (_panel == null) return;
        var p = raw.Split(',');
        float target = Mathf.Clamp(ParseF(p[0], 0.85f), 0f, 1f);
        float dur = (p.Length > 1 ? ParseF(p[1], 30f) : 30f) / 60f;
        EnsureVignette();
        PlaceFxBelowUi(_vignette);
        float start = _vignetteA, t = 0f;
        while (t < dur)
        {
            t += (float)GetProcessDeltaTime();
            _vignetteA = Mathf.Lerp(start, target, Mathf.Clamp(t / dur, 0f, 1f));
            _vignette.Modulate = new Color(1, 1, 1, _vignetteA);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _vignetteA = target; _vignette.Modulate = new Color(1, 1, 1, target);
    }

    // ── 回憶濾鏡（泛黃褪色、柔光、四周微暗）──────────────────
    // 劇本："memoryFilter": "強度,幀數"   強度 0~1（0＝關掉），幀數預設 30
    ColorRect _memoryFilter;
    ShaderMaterial _memoryMat;
    float _memoryA;

    const string MemoryShader = @"
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear_mipmap;
uniform float amount : hint_range(0.0, 1.0) = 0.0;
void fragment() {
    vec2 uv = SCREEN_UV;
    vec3 base = textureLod(screen_tex, uv, 0.0).rgb;
    vec3 soft = textureLod(screen_tex, uv, 2.5).rgb;
    vec3 c = mix(base, soft, 0.25);
    float g = dot(c, vec3(0.299, 0.587, 0.114));
    vec3 sepia = vec3(g * 1.08, g * 0.95, g * 0.78);
    c = mix(c, sepia, 0.28);
    c = mix(vec3(g), c, 0.93);
    c = (c - 0.5) * 0.95 + 0.5 + 0.02;
    float d = distance(uv, vec2(0.5));
    c *= 1.0 - smoothstep(0.1, 0.6, d) * 0.92;                   // 四周黑霧，視線集中在中間
    COLOR = vec4(mix(base, clamp(c, 0.0, 1.0), amount), 1.0);
}";

    void EnsureMemoryFilter()
    {
        if (_memoryFilter != null && GodotObject.IsInstanceValid(_memoryFilter)) return;
        _memoryMat = new ShaderMaterial { Shader = new Shader { Code = MemoryShader } };
        _memoryMat.SetShaderParameter("amount", 0f);
        _memoryFilter = new ColorRect
        {
            Color = Colors.White, Material = _memoryMat,
            MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false,
        };
        _memoryFilter.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _panel.AddChild(_memoryFilter);
        PlaceFxBelowUi(_memoryFilter);
    }

    /// <summary>特效層（暈影／回憶濾鏡）要放在台詞框和名字欄「下面」，不然名字欄會被一起壓暗。</summary>
    void PlaceFxBelowUi(Control fx)
    {
        if (fx == null || _panel == null) return;
        int idx = int.MaxValue;
        foreach (var ui in new Control[] { _dialogueBox, _nameBarGO })
            if (ui != null && GodotObject.IsInstanceValid(ui) && ui.GetParent() == _panel) idx = System.Math.Min(idx, ui.GetIndex());
        if (idx != int.MaxValue && fx.GetIndex() > idx) _panel.MoveChild(fx, idx);
    }

    async Task MemoryFilterAsync(string raw)
    {
        if (_panel == null) return;
        var p = raw.Split(',');
        float target = Mathf.Clamp(ParseF(p[0], 1f), 0f, 1f);
        float dur = (p.Length > 1 ? ParseF(p[1], 30f) : 30f) / 60f;
        EnsureMemoryFilter();
        PlaceFxBelowUi(_memoryFilter);
        _memoryFilter.Visible = true;
        float start = _memoryA, t = 0f;
        while (t < dur)
        {
            t += (float)GetProcessDeltaTime();
            _memoryA = Mathf.Lerp(start, target, Mathf.Clamp(t / dur, 0f, 1f));
            _memoryMat.SetShaderParameter("amount", _memoryA);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        _memoryA = target; _memoryMat.SetShaderParameter("amount", target);
        _memoryFilter.Visible = target > 0.001f;
    }
}
