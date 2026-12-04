using Godot;

/// <summary>TrainingRoomRuntime — 衣服長按脫掉／穿回：
///  衣服模式（👗）下，在衣服上按住不動 ClothLongPressSec 秒 → 滑鼠旁出現「脫掉」氣泡，按氣泡就把衣服脫下來，
///  衣服會出現在床的左邊；同樣長按左邊的衣服 → 出現「穿回去」氣泡，按下去就穿回去。
///  脫掉時只是把「衣服／左帶／右帶／蝴蝶結2」圖層藏起來，其他系統不用動。</summary>
public partial class TrainingRoomRuntime
{
    [ExportGroup("衣服：長按脫掉／穿回")]
    [Export] public bool ClothOffEnabled = true;
    [Export(PropertyHint.Range, "0.2,3,0.05")] public float ClothLongPressSec = 0.7f;   // 按住不動多久出現氣泡（秒）
    [Export] public float ClothLongPressMovePx = 10f;                                    // 按住期間移動超過這麼多 px 就不算長按（拖衣擺時不會誤觸）
    [Export] public float ClothBubbleHoldSec = 3f;                                       // 氣泡沒按會自己收掉的時間（秒）
    [Export] public Vector2 ClothBedAnchorPx = new Vector2(300f, 1560f);                // 脫下來的衣服放的位置（人物畫布 px，2000x3200；在床上、莉奈左腿外側）
    [Export] public Vector2 ClothBedOffsetPx = Vector2.Zero;                             // 微調（畫布 px）
    [Export] public float ClothBedScale = 0.95f;                                          // 床上衣服的大小（1＝跟穿在身上一樣大；折起來之後高度只剩一半）
    [Export] public float ClothBedRotMaxDeg = 22f;                                       // 每次脫下來隨機歪斜的最大角度
    [Export(PropertyHint.Range, "0,0.6,0.01")] public float ClothWrinkleDark = 0.24f;   // 褶皺線的深淺
    [Export(PropertyHint.Range, "0,1,0.01")] public float ClothBedAlpha = 0.95f;
    [Export] public string ClothOffLabel = "脫掉";
    [Export] public string ClothOnLabel = "穿回去";
    // 占位，之後再想：莉奈脫衣／穿衣時的台詞
    [Export] public string[] ClothOffGirlLines = { "咦、咦？衣服…要脫掉嗎…", "等、等一下…好害羞…" };
    [Export] public string[] ClothOnGirlLines = { "…穿回去了。", "哼，這樣比較安心…" };

    bool _clothOff;
    TextureRect _clothBed;
    Image _clothBedImg;
    float _clothBedRotDeg;
    bool _clothHold; float _clothHoldT; Vector2 _clothHoldPos; bool _clothHoldOnBed;
    Button _clothBubble; float _clothBubbleT; bool _clothBubbleOnBed;
    static readonly string[] ClothOffLayerNames = { "衣服", "衣服/左帶", "衣服/右帶", "蝴蝶結2" };

    /// <summary>衣服模式的輸入（排在最前面）。回傳 true＝這個事件被用掉（點到氣泡）。長按的判定不吃事件，拖衣擺照常。</summary>
    bool ClothOffInput(InputEvent e)
    {
        if (!ClothOffEnabled || !_dragTool) { ClothOffCancel(); return false; }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            if (mb.Pressed)
            {
                if (_clothBubble != null && IsInstanceValid(_clothBubble) && _clothBubble.Visible)
                {
                    bool hit = _clothBubble.GetGlobalRect().HasPoint(mb.Position);
                    bool onBed = _clothBubbleOnBed;
                    HideClothBubble();
                    if (hit) { if (onBed) ClothPutOn(); else ClothTakeOff(); return true; }
                }
                Vector2 w = ScreenToWorld(mb.Position);
                if (_clothOff) { if (ClothBedHit(mb.Position)) { _clothHold = true; _clothHoldT = 0f; _clothHoldPos = mb.Position; _clothHoldOnBed = true; } }
                else if (IsPointOnLayer("衣服", w)) { _clothHold = true; _clothHoldT = 0f; _clothHoldPos = mb.Position; _clothHoldOnBed = false; }
            }
            else _clothHold = false;
        }
        else if (e is InputEventMouseMotion mm && _clothHold && mm.Position.DistanceTo(_clothHoldPos) > ClothLongPressMovePx) _clothHold = false;
        return false;
    }

    void ClothOffCancel() { _clothHold = false; HideClothBubble(); }

    void HideClothBubble() { if (_clothBubble != null && IsInstanceValid(_clothBubble)) _clothBubble.Visible = false; }

    void ShowClothBubble(Vector2 pos, bool onBed)
    {
        if (_clothBubble == null || !IsInstanceValid(_clothBubble))
        {
            _clothBubble = BratMakeBtn("", () => { });
            _clothBubble.MouseFilter = Control.MouseFilterEnum.Ignore;   // 點擊由 ClothOffInput 自己判斷（_Input 先吃掉事件，按鈕收不到）
            _clothBubble.CustomMinimumSize = new Vector2(110f, 40f);
            _clothBubble.AddThemeFontSizeOverride("font_size", 20);
            _clothBubble.ZIndex = 100;
            (UiRoot ?? _canvas).AddChild(_clothBubble);
        }
        _clothBubble.Text = I18n.T(onBed ? ClothOnLabel : ClothOffLabel);
        _clothBubble.Size = _clothBubble.CustomMinimumSize;
        var vp = GetViewport().GetVisibleRect().Size;
        _clothBubble.Position = new Vector2(Mathf.Clamp(pos.X - 55f, 4f, vp.X - 114f), Mathf.Clamp(pos.Y - 56f, 4f, vp.Y - 44f));
        _clothBubble.Visible = true;
        _clothBubbleT = ClothBubbleHoldSec; _clothBubbleOnBed = onBed;
    }

    void ClothTakeOff()
    {
        if (_clothOff) return;
        _clothOff = true;
        _clothBedFresh = true;
        GD.Print("[Cloth] 衣服脫掉");
        BratSay(ClothOffGirlLines, false);
    }

    void ClothPutOn()
    {
        if (!_clothOff) return;
        _clothOff = false;
        if (_clothPoseApplied) { _clothPoseApplied = false; for (int i = 0; i < 2; i++) { _rotT[i] = 0f; _stT[i] = 0f; _hemTargetA[i] = 0f; } }   // 穿回去：回到沒被動過的樣子
        foreach (var n in ClothOffLayerNames)
            if (Layers.TryGetValue(n, out var c) && c != null) c.Visible = true;
        GD.Print("[Cloth] 衣服穿回去");
        BratSay(ClothOnGirlLines, false);
    }

    bool _clothBedFresh;

    bool ClothBedHit(Vector2 screen)
    {
        if (_clothBed == null || !IsInstanceValid(_clothBed) || !_clothBed.Visible || _clothBedImg == null) return false;
        Vector2 local = _clothBed.GetGlobalTransform().AffineInverse() * screen;
        int px = (int)(local.X * _clothBedImg.GetWidth() / Mathf.Max(1f, _clothBed.Size.X));
        int py = (int)(local.Y * _clothBedImg.GetHeight() / Mathf.Max(1f, _clothBed.Size.Y));
        if (px < 0 || py < 0 || px >= _clothBedImg.GetWidth() || py >= _clothBedImg.GetHeight()) return false;
        return _clothBedImg.GetPixel(px, py).A > 0.4f;
    }

    /// <summary>每幀：長按計時、氣泡逾時、脫掉時把衣服圖層藏起來並更新床上的衣服。</summary>
    void ClothOffUpdate(float dt)
    {
        if (_clothHold)
        {
            _clothHoldT += dt;
            if (_clothHoldT >= ClothLongPressSec) { _clothHold = false; ShowClothBubble(_clothHoldPos, _clothHoldOnBed); }
        }
        if (_clothBubble != null && IsInstanceValid(_clothBubble) && _clothBubble.Visible)
        {
            _clothBubbleT -= dt;
            if (_clothBubbleT <= 0f || !_dragTool) _clothBubble.Visible = false;
        }
        if (!Layers.TryGetValue("衣服", out var cloth) || cloth is not TextureRect ct || ct.Texture == null) return;
        if (_clothOff)
        {
            if (_clothBedFresh || _clothBed == null || !IsInstanceValid(_clothBed))
            {   // 脫下的那一刻，先把「穿在她身上現在的樣子」（衣擺被拉起、肩帶被拉開都算）拍下來，再藏起圖層
                _clothBedFresh = false; _clothSnapBusy = true;
                _ = ClothSnapAsync(ct);
            }
            if (!_clothSnapBusy)
                foreach (var n in ClothOffLayerNames)
                    if (Layers.TryGetValue(n, out var c) && c != null && c.Visible) c.Visible = false;
        }
        if (_clothBed != null && IsInstanceValid(_clothBed)) ClothBedPlace(ct);
    }

    [Export] public int ClothCreaseMin = 0;   // 褶皺線條數量（最少）
    [Export] public int ClothCreaseMax = 0;   // 褶皺線條數量（最多）
    [Export] public Color ClothBedTint = new Color(0.90f, 0.91f, 1.0f);   // 床上的衣服和夜晚背景融合的顏色（乘上去；越偏藍越暗＝越有夜晚感，白色＝不處理）
    [Export] public bool ClothBedAboveDuvet = false;
    [Export(PropertyHint.Range, "0,0.5,0.01")] public float ClothShadeDeepen = 0f;   // 加深衣服原本的三角形褶皺（陰影）的程度
    bool _clothSnapBusy, _clothPoseSaved, _clothPoseApplied;
    [ExportGroup("衣服：脫下來的樣子")]
    [Export] public float ClothBedStrapDeg = 80f;             // 脫下來的衣服：肩帶滑下來的角度
    [Export] public float ClothBedStrapStretchV = 0f;         // 肩帶往下拉的量（貼圖 V，0＝不額外拉）
    [Export(PropertyHint.Range, "0,1,0.05")] public float ClothBedHemPullFrac = 0.6f;   // 裙擺被往上拉起來的程度（占最大拉起量）
    float _clothBedDs = ClothFoldDownscale;   // 床上衣服圖相對原圖的縮小比例（快照是 0.5，沒快照是 ClothFoldDownscale）

    /// <summary>用一個透明的 SubViewport 把衣服（含肩帶、現在被拉開的 shader 狀態）原樣畫出來，回傳畫面上的圖（半解析度）。</summary>
    async System.Threading.Tasks.Task ClothSnapAsync(TextureRect cloth)
    {
        Image snap = null;
        try
        {
            // 脫下來的衣服：肩帶都滑下來、裙擺被拉起來的樣子（她身上已經被玩弄過就照現況，沒動過才套這個預設）
            float used = Mathf.Abs(_rotT[0]) + Mathf.Abs(_rotT[1]) + Mathf.Abs(_stT[0]) + Mathf.Abs(_stT[1]) + _hemTargetA[0] + _hemTargetA[1];
            if (used < 0.001f)
            {
                _clothPoseSaved = true;
                _clothPoseApplied = true;
                for (int i = 0; i < 2; i++) { _rotT[i] = ClothBedStrapDeg; _stT[i] = ClothBedStrapStretchV; _hemTargetA[i] = ClothHemPullMax * ClothBedHemPullFrac; }
                for (int i = 0; i < 12; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);   // 等圖層自己轉到位
            }
            var sz = new Vector2I(Mathf.Max(8, (int)(cloth.Size.X * 0.5f)), Mathf.Max(8, (int)(cloth.Size.Y * 0.5f)));
            var vp = new SubViewport { Size = sz, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true };
            var wrap = new Control { Scale = new Vector2(0.5f, 0.5f), MouseFilter = Control.MouseFilterEnum.Ignore };
            vp.AddChild(wrap);
            foreach (var n in new[] { "衣服", "衣服/左帶", "衣服/右帶" })
            {
                if (!Layers.TryGetValue(n, out var l) || l == null) continue;
                if (n != "衣服" && l.GetParent() == cloth) continue;   // 帶子如果是衣服的子節點，複製衣服時已經一起帶進來
                var d = (Control)l.Duplicate(0);
                d.Position = n == "衣服" ? Vector2.Zero : l.Position - cloth.Position;
                d.Modulate = Colors.White; d.Visible = true;
                wrap.AddChild(d);
            }
            AddChild(vp);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            snap = vp.GetTexture().GetImage();
            vp.QueueFree();
        }
        catch (System.Exception e) { GD.PrintErr("[Cloth] 快照失敗：" + e.Message); }
        _clothSnapBusy = false;
        if (!_clothOff) return;   // 快照期間已經穿回去了
        if (!Layers.TryGetValue("衣服", out var cl) || cl is not TextureRect ct) return;
        ClothBedBuild(ct, snap);
    }

    void ClothBedBuild(TextureRect cloth, Image snap = null)
    {
        _clothBedFresh = false;
        if (_clothBed != null && IsInstanceValid(_clothBed)) { _clothBed.GetParent()?.RemoveChild(_clothBed); _clothBed.QueueFree(); }
        Image src;
        bool fromSnap = snap != null && snap.GetWidth() > 8;
        if (fromSnap) { src = snap; if (src.GetFormat() != Image.Format.Rgba8) src.Convert(Image.Format.Rgba8); }
        else { src = cloth.Texture.GetImage(); if (src.IsCompressed()) src.Decompress(); }
        if (fromSnap)
        {   // 穿在身上時胸口／裙擺有一點透明（透出皮膚）；放到床上是一整件不透明的衣服，不然下面的影子會從胸口透出來變成一塊暗暗的
            for (int y = 0; y < src.GetHeight(); y++) for (int x = 0; x < src.GetWidth(); x++)
            {
                var c = src.GetPixel(x, y);
                if (c.A <= 0.01f) continue;
                if (c.A < 0.97f) { c.A = c.A > 0.3f ? 1f : Mathf.Min(1f, c.A * 3.3f); src.SetPixel(x, y, c); }
            }
        }
        _clothBedDs = fromSnap ? 0.5f : ClothFoldDownscale;
        _clothBedImg = ClothFoldImage(src, fromSnap);
        _clothBedRotDeg = Rf(-ClothBedRotMaxDeg, ClothBedRotMaxDeg);
        _clothBed = new TextureRect
        {
            Name = "ClothOnBed", Texture = ImageTexture.CreateFromImage(_clothBedImg), MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            Size = new Vector2(_clothBedImg.GetWidth(), _clothBedImg.GetHeight()),
        };
        _clothBed.PivotOffset = _clothBed.Size * 0.5f;
        // 放在人物根節點裡（畫布座標）、排在所有圖層最底下：自動吃到人物的夜晚濾鏡和光影濾鏡，而且在人物後面
        _charRoot.AddChild(_clothBed);
        _charRoot.MoveChild(_clothBed, 0);
        ClothBedFixOrder();
    }

    /// <summary>床上的衣服要排在「蓋著的被子」上面（被子蓋著時才看得到衣服、不會被被子蓋住），但還是在前髮和人物下面。</summary>
    void ClothBedFixOrder()
    {
        if (!ClothBedAboveDuvet) return;   // 預設不改圖層：衣服在被子下面（蓋著時被被子蓋住），「在上面」指的是床上的位置
        if (_clothBed == null || !IsInstanceValid(_clothBed) || _clothBed.GetParent() != _charRoot) return;
        if (_duvet == null || !IsInstanceValid(_duvet) || _duvet.GetParent() != _charRoot) return;
        int want = _duvet.GetIndex() + 1;
        if (_clothBed.GetIndex() != want && _clothBed.GetIndex() != want - 1) _charRoot.MoveChild(_clothBed, Mathf.Min(want, _charRoot.GetChildCount() - 1));
        else if (_clothBed.GetIndex() < _duvet.GetIndex()) _charRoot.MoveChild(_clothBed, _duvet.GetIndex());
    }

    [Export(PropertyHint.Range, "0.4,0.8,0.01")] public float ClothFoldFrac = 0.74f;   // 折完剩原本高度的幾成（0.66＝只把下面約 1/3 的裙擺往上折，上半身保持原樣；0.5＝對折）
    [Export(PropertyHint.Range, "0,0.4,0.01")] public float ClothDrapeShift = 0.14f;   // 腰線上下錯開的幅度（占衣服寬度）
    [Export(PropertyHint.Range, "0.7,1.3,0.01")] public float ClothDrapeNarrow = 1.12f;   // 上半身收窄程度（越大越窄）
    [Export] public bool ClothDrapeEnabled = false;   // 把衣服扭成上下錯開的樣子（預設關：直接用她身上被拉開的樣子）
    [Export] public bool ClothFoldEnabled = false;   // 折起來（false＝原樣複製出來放在床邊）
    const float ClothFoldDownscale = 0.7f;   // 折好的圖縮成原圖的幾成（省記憶體；顯示時再放大回來）

    [Export] public Color ClothLineColor = new Color(0.55f, 0.42f, 0.50f);   // 衣服外框線顏色（和角色線稿同色系）
    [Export(PropertyHint.Range, "0,0.6,0.01")] public float ClothShadowAlpha = 0.12f;   // 衣服在床上的陰影濃度

    [Export(PropertyHint.Range, "0,40,1")] public float ClothFoldTiltDeg = 16f;   // 折線的歪斜角度（度）：每一刀在 ±這個角度內隨機，所以是斜著折

    /// <summary>雙線性取樣（用預乘 alpha，邊緣不會有黑邊／鋸齒）。</summary>
    static Color SampleBilinear(Image im, float x, float y)
    {
        int w = im.GetWidth(), h = im.GetHeight();
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        Color Px(int xx, int yy) { xx = Mathf.Clamp(xx, 0, w - 1); yy = Mathf.Clamp(yy, 0, h - 1); var c = im.GetPixel(xx, yy); return new Color(c.R * c.A, c.G * c.A, c.B * c.A, c.A); }
        var a = Px(x0, y0).Lerp(Px(x0 + 1, y0), fx);
        var b = Px(x0, y0 + 1).Lerp(Px(x0 + 1, y0 + 1), fx);
        var m = a.Lerp(b, fy);
        return m.A > 0.001f ? new Color(m.R / m.A, m.G / m.A, m.B / m.A, m.A) : new Color(0, 0, 0, 0);
    }

    /// <summary>沿一條線把圖折起來：線上取圖的 (px,py)（0~1），朝法線方向的一邊翻過來蓋在另一邊上。
    /// frac：折線位置（沿法線方向，從 0＝這個方向的最遠端到 1＝最近端，frac 越小折得越多）；angleDeg：折線歪斜角（0＝水平線，下面往上折）；
    /// 折完裁掉透明邊，折線附近加柔和暗部／反光，翻過來那片的邊緣加一道細影。</summary>
    Image FoldAcross(Image src, float px, float py, float frac, float angleDeg, bool sideFold)
    {
        int w = src.GetWidth(), h = src.GetHeight();
        float ang = Mathf.DegToRad(angleDeg);
        // 法線：預設朝下（0,1），轉 angleDeg；折掉「法線正方向」那一側
        var n = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
        // 取圖在法線方向上的範圍，折線放在 frac 的位置
        float dmin = float.MaxValue, dmax = float.MinValue;
        foreach (var c in new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(0, h), new Vector2(w, h) })
        { float d = c.Dot(n); dmin = Mathf.Min(dmin, d); dmax = Mathf.Max(dmax, d); }
        float line = Mathf.Lerp(dmin, dmax, frac);
        var res = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        float d0 = ClothWrinkleDark;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var q = new Vector2(x + 0.5f, y + 0.5f);
                float d = q.Dot(n) - line;
                if (d > 0f) continue;                       // 被折走的一側：留白
                Color c = src.GetPixel(x, y);
                var m = q - n * (2f * d);                   // 這個點對應被翻過來的位置
                int mx = (int)m.X, my = (int)m.Y;
                if (mx >= 0 && my >= 0 && mx < w && my < h)
                {
                    var f = SampleBilinear(src, m.X - 0.5f, m.Y - 0.5f);
                    if (f.A > 0.05f)
                    {
                        var o = f.A >= 1f ? f : f.Lerp(c, 1f - f.A); o.A = Mathf.Max(f.A, c.A);
                        float k = 0f;
                        float dd = -d;                                          // 離折線多遠（折過來那片上）
                        if (dd < 12f) k += d0 * 1.4f * Mathf.Pow(1f - dd / 12f, 2f);   // 折線處圓起來的暗部
                        else if (dd < 20f) k -= d0 * 0.5f * (1f - (dd - 12f) / 8f);   // 稍微離開一點：反光
                        c = new Color(Mathf.Clamp(o.R * (1f - k), 0f, 1f), Mathf.Clamp(o.G * (1f - k), 0f, 1f), Mathf.Clamp(o.B * (1f - k * 0.65f), 0f, 1f), o.A);
                        if (k < 0f) c = new Color(Mathf.Min(1f, o.R - k), Mathf.Min(1f, o.G - k), Mathf.Min(1f, o.B - k), o.A);
                    }
                }
                else if (c.A > 0.05f)
                {
                    float dd = -d; if (dd < 10f) { float k = d0 * 1.1f * Mathf.Pow(1f - dd / 10f, 2f); c = new Color(c.R * (1f - k), c.G * (1f - k), c.B * (1f - k * 0.65f), c.A); }
                }
                res.SetPixel(x, y, c);
            }
        // 裁掉透明邊
        int x0 = w, x1 = -1, y0 = h, y1 = -1;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (res.GetPixel(x, y).A > 0.05f) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        if (x1 < x0 || y1 < y0) return src;
        return res.GetRegion(new Rect2I(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
    }

    /// <summary>把衣服圖「折好」：合成肩帶 → 裁掉透明邊 → 只把裙擺往上折一截（上半身保持原樣）→ 折線處柔和的陰影和反光 → 幾道柔和的順向褶皺（一暗一亮）→ 外框線 → 床上的柔影。每次褶皺位置不同。</summary>
    Image ClothFoldImage(Image src, bool snapshot = false)
    {
        int w0 = src.GetWidth(), h0 = src.GetHeight();
        if (!snapshot) foreach (var n in new[] { "衣服/左帶", "衣服/右帶" })   // 肩帶也合成進來（快照已經包含了）
            if (Layers.TryGetValue(n, out var sl) && sl is TextureRect st && st.Texture != null)
            {
                var si = st.Texture.GetImage(); if (si.IsCompressed()) si.Decompress();
                if (si.GetWidth() == w0 && si.GetHeight() == h0) src.BlendRect(si, new Rect2I(0, 0, w0, h0), Vector2I.Zero);
            }
        int x0 = w0, x1 = 0, y0 = h0, y1 = 0;
        for (int y = 0; y < h0; y += 2)
            for (int x = 0; x < w0; x += 2)
                if (src.GetPixel(x, y).A > 0.05f) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        if (x1 <= x0 || y1 <= y0) return src;
        var crop = src.GetRegion(new Rect2I(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        float ds = snapshot ? 1f : ClothFoldDownscale;   // 快照本來就是半解析度
        if (ds < 1f) crop.Resize(Mathf.Max(8, (int)(crop.GetWidth() * ds)), Mathf.Max(8, (int)(crop.GetHeight() * ds)), Image.Interpolation.Bilinear);
        // ①② 斜著折兩次：第一刀從下面斜斜折上來（裙擺翻上去），第二刀從側邊再斜折一次
        // 風琴折：兩刀都從下面往上折（第二刀把剛折出來的那疊再往上折一次），肩帶和上半身一直保持原樣
        // 隨手放著、裙擺一角被拉開翻上來的樣子：只斜斜折一刀，折掉的是一個角（不是對折），所以輪廓不會方方正正
        float sgn = GD.Randf() < 0.5f ? 1f : -1f;
        Image body = ClothFoldEnabled ? FoldAcross(crop, 0.5f, 0.5f, Rf(0.62f, 0.72f), sgn * Rf(38f, 55f), false) : crop;   // 不折：直接把身上穿的樣子複製出來
        if (!ClothFoldEnabled && ClothDrapeEnabled)
        {
            // 一半被拉起、一半往下垂：腰線上下往相反方向錯開、上半身收窄一點，裙擺往另一邊自然散開
            int bw = body.GetWidth(), bh = body.GetHeight();
            float sg = GD.Randf() < 0.5f ? 1f : -1f;
            float A = bw * ClothDrapeShift * sg;
            int extra = (int)Mathf.Abs(A) + 4;
            int nw = bw + extra * 2;
            var dr = Image.CreateEmpty(nw, bh, false, Image.Format.Rgba8);
            float wy = bh * 0.42f, sp = bh * 0.13f;
            for (int y = 0; y < bh; y++)
            {
                float t = (y - wy) / sp;
                float th = (float)System.Math.Tanh(t);
                float dx = -A * th;                                         // 上半身往一邊、下半身往另一邊
                float up = Mathf.Clamp(0.5f - th * 0.5f, 0f, 1f);           // 越上面越接近 1
                float sx = Mathf.Lerp(1f, ClothDrapeNarrow, up);            // 上半身收窄（>1 是被拉緊／縮進來）
                float cx = bw * 0.5f;
                float lean = Mathf.Sin(y / (float)bh * Mathf.Pi) * A * 0.35f; // 整體輕輕彎一下
                for (int x = 0; x < nw; x++)
                {
                    float srcX = (x - extra - dx - lean - cx) / (1f / sx) + cx;
                    srcX = (x - extra - dx - lean - cx) * sx + cx;
                    if (srcX < 0 || srcX >= bw) continue;
                    dr.SetPixel(x, y, SampleBilinear(body, srcX - 0.5f, y));
                }
            }
            body = dr;
        }
        if (ClothFoldEnabled)
        // 邊緣不要太工整：用低頻雜訊把整件衣服輕微扭一下（邊緣變得歪歪的，像隨手疊的）
        {
            int bw = body.GetWidth(), bh = body.GetHeight();
            var nz = new FastNoiseLite { Seed = (int)(GD.Randi() & 0x7fffffff), Frequency = 0.007f, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth };
            var warped = Image.CreateEmpty(bw, bh, false, Image.Format.Rgba8);
            float amp = Mathf.Min(bw, bh) * 0.03f;
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    float ox = nz.GetNoise2D(x, y) * amp, oy = nz.GetNoise2D(x + 500f, y - 300f) * amp;
                    warped.SetPixel(x, y, SampleBilinear(body, x + ox, y + oy));
                }
            body = warped;
        }
        int w = body.GetWidth(), H = body.GetHeight();
        const int Pad = 14;
        int foldY = (int)(H * 0.9f);
        float d0 = ClothWrinkleDark;
        void Shade(int x, int y, float k)   // k>0 變暗、k<0 變亮
        {
            var c = body.GetPixel(x, y);
            if (c.A <= 0.05f) return;
            if (k >= 0f) body.SetPixel(x, y, new Color(c.R * (1f - k), c.G * (1f - k), c.B * (1f - k * 0.65f), c.A));
            else { float l = -k; body.SetPixel(x, y, new Color(Mathf.Min(1f, c.R + l), Mathf.Min(1f, c.G + l), Mathf.Min(1f, c.B + l), c.A)); }
        }
        // ③ 幾道柔和的順向褶皺：垂直於折線、微彎，暗線旁邊貼一條亮線
        int creases = ClothFoldEnabled ? 0 : GD.RandRange(ClothCreaseMin, ClothCreaseMax);   // 褶皺「群」的數量（每群是從一點散開的 2~3 條短線）   // 在拉開的衣服上補幾道柔和的褶皺線
        // 加深衣服原本手繪的褶皺陰影（那些三角形的暗面）：比整件衣服的底色暗的地方，用硬邊（賽璐璐）再壓一層
        if (ClothShadeDeepen > 0.001f && !ClothFoldEnabled)
        {
            var lums = new System.Collections.Generic.List<float>();
            for (int y = 0; y < H; y += 3) for (int x = 0; x < w; x += 3) { var c = body.GetPixel(x, y); if (c.A > 0.9f) lums.Add(c.R * 0.3f + c.G * 0.59f + c.B * 0.11f); }
            if (lums.Count > 50)
            {
                lums.Sort(); float baseL = lums[(int)(lums.Count * 0.8f)];
                for (int y = 0; y < H; y++) for (int x = 0; x < w; x++)
                {
                    var c = body.GetPixel(x, y); if (c.A < 0.5f) continue;
                    float d = baseL - (c.R * 0.3f + c.G * 0.59f + c.B * 0.11f);
                    float t = Mathf.SmoothStep(0.025f, 0.06f, d);
                    if (t <= 0f) continue;
                    float k = ClothShadeDeepen * t;
                    body.SetPixel(x, y, new Color(c.R * (1f - k * 0.9f), c.G * (1f - k), c.B * (1f - k * 0.55f), c.A));
                }
            }
        }
        // 賽璐璐風格的布料褶皺：一小群從一點往外散開的短線（像布被捏起來的三角形皺），方向大致左右但每群、每條都不一樣；
        // 線兩端收尖，兩條線之間的三角形壓一層硬邊淡暗面。位置隨機，只畫在衣服裡面。
        for (int i = 0; i < creases; i++)
        {
            int ox = 0, oy = 0; bool found = false;
            for (int tries = 0; tries < 30 && !found; tries++)
            {
                ox = (int)(Rf(0.12f, 0.88f) * w); oy = (int)(Rf(0.30f, 0.90f) * H);
                found = body.GetPixel(ox, oy).A > 0.9f;
            }
            if (!found) continue;
            float baseA = Mathf.DegToRad(Rf(-38f, 38f)) + (GD.Randf() < 0.5f ? 0f : Mathf.Pi);   // 往左或往右
            int nStr = GD.RandRange(2, 3);
            float[] angs = new float[nStr];
            for (int k = 0; k < nStr; k++) angs[k] = baseA + Mathf.DegToRad(Rf(-13f, 13f)) * (k == 0 ? 0.3f : 1f);
            System.Array.Sort(angs);
            float lenMax = 0f;
            for (int k = 0; k < nStr; k++)
            {
                float len = Rf(0.11f, 0.26f) * w, bend = Rf(-0.22f, 0.22f) * len;
                lenMax = Mathf.Max(lenMax, len);
                for (float t = 0f; t <= len; t += 0.5f)
                {
                    float u = t / len;
                    float px0 = ox + Mathf.Cos(angs[k]) * t - Mathf.Sin(angs[k]) * bend * Mathf.Sin(u * Mathf.Pi);
                    float py0 = oy + Mathf.Sin(angs[k]) * t + Mathf.Cos(angs[k]) * bend * Mathf.Sin(u * Mathf.Pi);
                    float rad = 1.1f * (1f - u) + 0.35f;   // 從起點往尖端漸細
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                    {
                        if (dx * dx + dy * dy > rad * rad) continue;
                        int px = (int)px0 + dx, py = (int)py0 + dy;
                        if (px < 0 || py < 0 || px >= w || py >= H) continue;
                        var c = body.GetPixel(px, py); if (c.A <= 0.9f) continue;
                        body.SetPixel(px, py, new Color(Mathf.Lerp(c.R, 0.58f, 0.55f), Mathf.Lerp(c.G, 0.45f, 0.55f), Mathf.Lerp(c.B, 0.50f, 0.55f), c.A));
                    }
                }
            }
            // 第一條和最後一條線之間的三角形：硬邊淡暗面
            float a0 = angs[0], a1 = angs[nStr - 1];
            if (a1 - a0 > 0.05f)
            {
                int R = (int)(lenMax * 0.85f);
                for (int dy = -R; dy <= R; dy++) for (int dx = -R; dx <= R; dx++)
                {
                    float r = Mathf.Sqrt(dx * dx + dy * dy); if (r > R || r < 1f) continue;
                    float ang = Mathf.Atan2(dy, dx); while (ang < a0 - 0.01f) ang += Mathf.Tau; while (ang > a0 + Mathf.Tau - 0.01f) ang -= Mathf.Tau;
                    if (ang < a0 || ang > a1) continue;
                    int px = ox + dx, py = oy + dy; if (px < 0 || py < 0 || px >= w || py >= H) continue;
                    var c = body.GetPixel(px, py); if (c.A <= 0.9f) continue;
                    float kk = d0 * 0.3f;
                    body.SetPixel(px, py, new Color(c.R * (1f - kk * 0.7f), c.G * (1f - kk), c.B * (1f - kk * 0.9f), c.A));
                }
            }
        }
        // ④ 外框線（和角色線稿一樣的深色細線）＋床上的柔影
        int W2 = w + Pad * 2, H2 = H + Pad * 2;
        var alpha = new float[W2 * H2];
        for (int y = 0; y < H; y++) for (int x = 0; x < w; x++) alpha[(y + Pad) * W2 + x + Pad] = body.GetPixel(x, y).A;
        {   // 外框用「模糊過的」alpha 來算，輪廓才圓滑，不會毛毛的
            var t2 = new float[W2 * H2];
            for (int pass = 0; pass < 3; pass++)
            {
                for (int y = 0; y < H2; y++) for (int x = 0; x < W2; x++) { float sm = 0; for (int k = -2; k <= 2; k++) sm += alpha[y * W2 + Mathf.Clamp(x + k, 0, W2 - 1)]; t2[y * W2 + x] = sm / 5f; }
                for (int y = 0; y < H2; y++) for (int x = 0; x < W2; x++) { float sm = 0; for (int k = -2; k <= 2; k++) sm += t2[Mathf.Clamp(y + k, 0, H2 - 1) * W2 + x]; alpha[y * W2 + x] = sm / 5f; }
            }
            for (int i = 0; i < alpha.Length; i++) alpha[i] = alpha[i] > 0.45f ? 1f : alpha[i] * 0.5f;
        }
        const int OutlineR = 2;   // 外框粗細（圖上 px；顯示時會被縮小約 3 倍，要和角色線稿一樣粗）
        var outA = new float[W2 * H2];   // 外框：離衣服 1.6px 內的透明處
        for (int y = 0; y < H2; y++)
            for (int x = 0; x < W2; x++)
            {
                if (alpha[y * W2 + x] > 0.2f) continue;
                float best = 0f;
                for (int dy = -OutlineR; dy <= OutlineR; dy++)
                    for (int dx = -OutlineR; dx <= OutlineR; dx++)
                    {
                        int px = x + dx, py = y + dy;
                        if (px < 0 || py < 0 || px >= W2 || py >= H2) continue;
                        float a = alpha[py * W2 + px];
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        if (a > 0.2f && dist <= OutlineR) best = Mathf.Max(best, Mathf.Clamp(OutlineR - dist + 0.5f, 0f, 1f));
                    }
                outA[y * W2 + x] = best;
            }
        var sh = new float[W2 * H2];   // 影子：衣服的 alpha 平移後做 5x5 盒狀模糊兩次
        var tmp = new float[W2 * H2];
        for (int y = 0; y < H2; y++) for (int x = 0; x < W2; x++) { int sx = x - 3, sy = y - 5; sh[y * W2 + x] = (sx >= 0 && sy >= 0 && sx < W2 && sy < H2) ? Mathf.Max(alpha[sy * W2 + sx], outA[sy * W2 + sx]) : 0f; }
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < H2; y++) for (int x = 0; x < W2; x++) { float sum = 0; for (int k = -2; k <= 2; k++) { int px = Mathf.Clamp(x + k, 0, W2 - 1); sum += sh[y * W2 + px]; } tmp[y * W2 + x] = sum / 5f; }
            for (int y = 0; y < H2; y++) for (int x = 0; x < W2; x++) { float sum = 0; for (int k = -2; k <= 2; k++) { int py = Mathf.Clamp(y + k, 0, H2 - 1); sum += tmp[py * W2 + x]; } sh[y * W2 + x] = sum / 5f; }
        }
        var final = Image.CreateEmpty(W2, H2, false, Image.Format.Rgba8);
        var shadowCol = new Color(0.16f, 0.12f, 0.34f);
        for (int y = 0; y < H2; y++)
            for (int x = 0; x < W2; x++)
            {
                Color c = new Color(shadowCol.R, shadowCol.G, shadowCol.B, sh[y * W2 + x] * ClothShadowAlpha);
                float oa = outA[y * W2 + x];
                if (oa > 0f) c = new Color(ClothLineColor.R, ClothLineColor.G, ClothLineColor.B, Mathf.Max(c.A, oa)).Lerp(c, 0f);
                int bx = x - Pad, by = y - Pad;
                if (bx >= 0 && by >= 0 && bx < w && by < H)
                {
                    var b = body.GetPixel(bx, by);
                    if (b.A > 0.001f)
                    {
                        float aa = b.A + c.A * (1f - b.A);
                        c = aa > 0f ? new Color((b.R * b.A + c.R * c.A * (1f - b.A)) / aa, (b.G * b.A + c.G * c.A * (1f - b.A)) / aa, (b.B * b.A + c.B * c.A * (1f - b.A)) / aa, aa) : c;
                    }
                }
                final.SetPixel(x, y, c);
            }
        return final;
    }

    void ClothBedPlace(TextureRect cloth)
    {
        _clothBed.Visible = _clothOff;
        if (!_clothOff) return;
        ClothBedFixOrder();
        _clothBed.Scale = Vector2.One * (ClothBedScale / _clothBedDs);   // 人物畫布座標：不用另外換算螢幕
        _clothBed.Rotation = Mathf.DegToRad(_clothBedRotDeg);
        _clothBed.Position = cloth.Position + ClothBedAnchorPx + ClothBedOffsetPx - _clothBed.PivotOffset;   // 錨點是衣服圖層的座標；圖層本身在人物根節點裡有位移，要加上去
        var tint_ = TrSandbox.TrueEnding ? Colors.White : ClothBedTint;   // 真結局版沒有夜間效果，衣服不套夜晚融合色
        _clothBed.Modulate = new Color(cloth.Modulate.R * tint_.R, cloth.Modulate.G * tint_.G, cloth.Modulate.B * tint_.B, cloth.Modulate.A * ClothBedAlpha);   // 跟穿在身上時同一個透明度／色調（夜晚色由 CharacterRoot 的 Modulate 套）
    }
}
