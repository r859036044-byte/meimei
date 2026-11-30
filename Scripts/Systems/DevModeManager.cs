using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 開發者模式管理器（Autoload 單例，僅供內部除錯使用，非玩家正式功能）。
///
/// 全域常駐監聽鍵盤輸入（掛在 autoload，不隨場景切換被清掉，任何畫面都有效）：
///   - 密技：打字 jitaiyanjiubu，或輸入 上上下下左右左右baba（Konami Code 變體）。
///     第一次命中會把 Unlocked 設為 true（此次執行期間永久解鎖）並打開開發者工具視窗。
///   - 解鎖後可以直接按 F9 開關開發者工具視窗，不用再重打一次密技。
///
/// Unlocked 跟工具視窗本身都只存在記憶體中，不會寫進存檔——
/// 所以「切換場景」不會關掉開發者模式，但只要整個遊戲關掉重開，就會自動恢復成未解鎖狀態。
///
/// 開發者工具視窗（DevToolPanel）用獨立的 CanvasLayer 蓋在最上層顯示，
/// 是一個可以自由拖動的浮動視窗，不會擋住底下遊戲畫面的其他操作。
/// </summary>
public partial class DevModeManager : Node
{
    public static DevModeManager Instance { get; private set; }

    /// <summary>是否已解鎖開發者模式（此次遊戲執行期間有效，重開遊戲會重置為 false）</summary>
    public bool Unlocked { get; private set; } = false;

    /// <summary>由 DevToolPanel 的「進入房間」按鈕設為 true，代表切場景到 TrainingRoom 之後，
    /// 要自動把 F1 表情測試 DEV 面板打開（不用切過去後還要再手動按一次 F1）。
    /// TrainingRoomRuntime.BuildExpressionSystem() 建立好面板後會檢查這個旗標並自動清掉。</summary>
    public bool PendingAutoOpenExpressionTester = false;

    CanvasLayer _layer;
    DevToolPanel _panel;

    // 密技一：直接打字 jitaiyanjiubu
    static readonly string[] SeqTyping = "jitaiyanjiubu".Select(c => c.ToString()).ToArray();

    // 密技二：上上下下左右左右baba
    static readonly string[] SeqKonami =
    {
        "up", "up", "down", "down", "left", "right", "left", "right", "b", "a", "b", "a",
    };

    static int MaxLen => Math.Max(SeqTyping.Length, SeqKonami.Length);
    readonly List<string> _buffer = new();

    public override void _Ready()
    {
        Instance = this;

        _layer = new CanvasLayer { Name = "DevModeLayer", Layer = 4096 };
        AddChild(_layer);

        // 就算遊戲邏輯之後有做暫停(SceneTree.Paused)，開發者工具的輸入監聽也不受影響
        ProcessMode = ProcessModeEnum.Always;
    }

    // ── 全年齡第一次通關：回到標題畫面時跳出作者的話（只跳一次）──────────
    double _noticeTimer;
    public override void _Process(double delta)
    {
        _noticeTimer += delta;
        if (_noticeTimer < 0.5) return;
        _noticeTimer = 0;
        var g = GalleryDataManager.Instance;
        if (g == null || !g.AANoticePending || IsInstanceValid(_authorNote) || IsInstanceValid(_thanks)) return;
        var main = GetTree().CurrentScene?.GetNodeOrNull<Control>("MainPanel");   // 標題畫面的主面板顯示中才跳（結局、OP 播放中不會被蓋掉）
        if (GetTree().CurrentScene?.Name != "MainMenu" || main == null || !main.IsVisibleInTree()) return;
        g.MarkAANoticeDone();
        ShowAuthorNote();
    }

    public override void _Input(InputEvent @event)
    {
        if (DemoMode.Enabled) return;   // 試玩版：不能開啟開發者模式（密技、F9 都無效；關掉試玩版開關就恢復）
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        // 解鎖後可以直接按 F9 開關視窗
        if (Unlocked && key.Keycode == Key.F9)
        {
            TogglePanel();
            return;
        }

        string token = key.Keycode switch
        {
            Key.Up => "up",
            Key.Down => "down",
            Key.Left => "left",
            Key.Right => "right",
            >= Key.A and <= Key.Z => ((char)('a' + (key.Keycode - Key.A))).ToString(),
            _ => null,
        };
        if (token == null) return;

        _buffer.Add(token);
        while (_buffer.Count > MaxLen) _buffer.RemoveAt(0);

        if (EndsWith(SeqTyping) || EndsWith(SeqKonami))
        {
            _buffer.Clear();
            Unlocked = true;
            ShowThanks();   // 先跳「感謝使用作弊碼」視窗（X／DC），按「進入開發者工具」才打開工具視窗
        }
    }

    bool EndsWith(string[] seq)
    {
        if (_buffer.Count < seq.Length) return false;
        int offset = _buffer.Count - seq.Length;
        for (int i = 0; i < seq.Length; i++)
            if (_buffer[offset + i] != seq[i]) return false;
        return true;
    }

    // ── 輸入密技後先跳出的感謝視窗（畫面置中）──────────────────────
    Control _thanks;
    static readonly Color Ink = new Color("79475f");

    static StyleBoxFlat Round(Color bg, Color border, int radius, int bw)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetCornerRadiusAll(radius); s.SetBorderWidthAll(bw);
        return s;
    }

    static Button ThanksBtn(string text, Action onPress)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(170, 46), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeFontSizeOverride("font_size", 20);
        b.AddThemeColorOverride("font_color", Ink); b.AddThemeColorOverride("font_hover_color", Ink); b.AddThemeColorOverride("font_pressed_color", Ink);
        b.AddThemeStyleboxOverride("normal",  Round(new Color("fff0f6"), new Color("f0cede"), 16, 2));
        b.AddThemeStyleboxOverride("hover",   Round(new Color("ffe3ef"), new Color("edb8cf"), 16, 2));
        b.AddThemeStyleboxOverride("pressed", Round(new Color("f5cfe0"), new Color("edb8cf"), 16, 2));
        b.Pressed += onPress;
        return b;
    }

    void ShowThanks()
    {
        if (IsInstanceValid(_thanks)) return;
        ClosePanel();

        var overlay = new ColorRect { Name = "CheatThanks", Color = new Color(0.07f, 0.04f, 0.11f, 0.7f), MouseFilter = Control.MouseFilterEnum.Stop };
        _layer.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _thanks = overlay;

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", Round(new Color("fffafd"), new Color("edb8cf"), 28, 2));
        center.AddChild(box);
        var margin = new MarginContainer();
        foreach (var m in new[] { "margin_left", "margin_right" }) margin.AddThemeConstantOverride(m, 40);
        foreach (var m in new[] { "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(m, 30);
        box.AddChild(margin);
        var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", 16);
        margin.AddChild(v);

        var title = new Label { Text = "感謝你使用了作弊碼！", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 30); title.AddThemeColorOverride("font_color", Ink);
        v.AddChild(title);

        var body = new Label
        {
            Text = "如果你是從正版渠道購買的，真的非常感謝你的支持❤\n"
                 + "如果你是從非正版渠道取得的，也希望你可以補票支持我們，\n"
                 + "讓我們能繼續做出更多作品！",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        body.AddThemeFontSizeOverride("font_size", 20); body.AddThemeColorOverride("font_color", new Color("8a5a70"));
        v.AddChild(body);

        var follow = new Label { Text = "追蹤我們的 X（推特）／加入 Discord：", HorizontalAlignment = HorizontalAlignment.Center };
        follow.AddThemeFontSizeOverride("font_size", 18); follow.AddThemeColorOverride("font_color", new Color("a7778e"));
        v.AddChild(follow);

        DevContact.AttachInline(v, overlay, 64f);   // X／Discord 圖示，點開是置中的連結＋QR Code 視窗

        var btns = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btns.AddThemeConstantOverride("separation", 16);
        v.AddChild(btns);
        btns.AddChild(ThanksBtn("進入開發者工具", () => { CloseThanks(); OpenPanel(); }));
        btns.AddChild(ThanksBtn("關閉", CloseThanks));
    }

    Control _authorNote;

    /// <summary>全年齡第一次通關的作者對話（樣式跟「感謝使用作弊碼」視窗一致）。</summary>
    public void ShowAuthorNote()
    {
        if (IsInstanceValid(_authorNote)) return;
        var overlay = new ColorRect { Name = "AuthorNote", Color = new Color(0.07f, 0.04f, 0.11f, 0.7f), MouseFilter = Control.MouseFilterEnum.Stop };
        _layer.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _authorNote = overlay;

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", Round(new Color("fffafd"), new Color("edb8cf"), 28, 2));
        center.AddChild(box);
        var margin = new MarginContainer();
        foreach (var m in new[] { "margin_left", "margin_right" }) margin.AddThemeConstantOverride(m, 44);
        foreach (var m in new[] { "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(m, 30);
        box.AddChild(margin);
        var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(760, 0) };
        v.AddThemeConstantOverride("separation", 14);
        margin.AddChild(v);

        Label L(string text, int size, Color col, bool centered = true)
        {
            var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = centered ? HorizontalAlignment.Center : HorizontalAlignment.Left };
            l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", col);
            return l;
        }
        var soft = new Color("8a5a70");
        v.AddChild(L("感謝你玩了這個遊戲！", 32, Ink));
        v.AddChild(L("你已經第一次通關全年齡版了，我是作者 Heat，想跟你說幾句話。\n"
                   + "如果你是正版購買的，非常歡迎、真的非常感謝你！\n"
                   + "如果是盜版的話……emmm，還是希望你可以補個票，製作遊戲真的不容易啊。", 20, soft));
        v.AddChild(L("記得關注「吉太研究部」，在那裡可以和我們互動！", 20, soft));
        v.AddChild(L("追蹤我們的 X（推特）／加入 Discord：", 18, new Color("a7778e")));
        DevContact.AttachInline(v, overlay, 64f);

        var cheat = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, CustomMinimumSize = new Vector2(760, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        cheat.AddThemeFontSizeOverride("normal_font_size", 19); cheat.AddThemeFontSizeOverride("bold_font_size", 22);
        cheat.AddThemeColorOverride("default_color", soft);
        cheat.Text = "作弊碼和「一鍵解鎖劇情」現在都已經開啟了，可以自己使用：\n"
                   + "．作弊碼：在任何畫面輸入 [b][color=#d6457f][bgcolor=#ffe3ef] jitaiyanjiubu [/bgcolor][/color][/b]\n"
                   + "　　　　　或輸入 [b][color=#d6457f][bgcolor=#ffe3ef] ↑ ↑ ↓ ↓ ← → ← → B A B A [/bgcolor][/color][/b]\n"
                   + "．一鍵解鎖：圖鑑「結局」頁籤右下角的按鈕";
        v.AddChild(cheat);
        v.AddChild(L("提醒：Steam 版有一些成就，使用作弊碼或一鍵解鎖劇情之後，部分成就會無法觸發哦！", 18, new Color("b5658a")));

        v.AddChild(new HSeparator());
        v.AddChild(L("工作人員", 20, Ink));
        v.AddChild(L("CG、背景：Heat（部分 CG 由 清茶 協助）\n"
                   + "程式：Heat　　劇情：Heat\n"
                   + "彩色幽默：協助部分劇情修改與程式", 17, soft));

        var btns = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        v.AddChild(btns);
        btns.AddChild(ThanksBtn("我知道了", () => { if (IsInstanceValid(_authorNote)) _authorNote.QueueFree(); _authorNote = null; }));
    }

    void CloseThanks()
    {
        if (IsInstanceValid(_thanks)) _thanks.QueueFree();
        _thanks = null;
    }

    public void OpenPanel()
    {
        if (IsInstanceValid(_panel)) return; // 已經開著，不重複建立
        _panel = new DevToolPanel { Name = "DevToolPanel" };
        _layer.AddChild(_panel);
    }

    public void ClosePanel()
    {
        if (IsInstanceValid(_panel)) _panel.QueueFree();
        _panel = null;
    }

    public void TogglePanel()
    {
        if (IsInstanceValid(_panel)) ClosePanel();
        else OpenPanel();
    }
}
