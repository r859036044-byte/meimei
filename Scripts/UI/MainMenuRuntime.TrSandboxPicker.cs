using Godot;
using System.Threading.Tasks;

/// <summary>主選單「小遊戲」：一個頁面，用拉條選要重現的情境（哪一晚／莉奈狀態／姿勢服裝／男主狀態），
/// 按「進入調教室」就進去；也可以改玩第三晚小遊戲。每次的選擇都會存起來，下次打開還是上次的設定。</summary>
public partial class MainMenuRuntime : Control
{
    Control _sbOverlay;

    /// <summary>拉條的圓形把手（白底粉框）。</summary>
    static ImageTexture SliderKnob(Color fill)
    {
        const int S = 30; var im = Image.CreateEmpty(S, S, false, Image.Format.Rgba8);
        var edge = new Color(0.82f, 0.38f, 0.58f);
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float d = new Vector2(x + 0.5f - S / 2f, y + 0.5f - S / 2f).Length();
            if (d <= S / 2f - 4f) im.SetPixel(x, y, fill);
            else if (d <= S / 2f - 0.5f) im.SetPixel(x, y, edge);
        }
        return ImageTexture.CreateFromImage(im);
    }

    /// <summary>回傳 true＝已經處理（進了 TR 或取消）；false＝選了第三晚小遊戲，呼叫端繼續跑原本流程。</summary>
    async Task<bool> RunTrSandboxPicker()
    {
        TrSandbox.LoadSaved();
        var tcs = new TaskCompletionSource<int>();   // 0 取消 1 小遊戲 2 進 TR
        _sbOverlay = new Control { Name = "TrSandboxPicker", MouseFilter = MouseFilterEnum.Stop };
        _sbOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0.12f, 0.06f, 0.14f, 0.82f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        _sbOverlay.AddChild(dim);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        _sbOverlay.AddChild(center);
        var panel = new PanelContainer();
        var sb = new StyleBoxFlat { BgColor = new Color(1f, 0.97f, 0.99f), BorderColor = new Color(0.82f, 0.38f, 0.58f) };
        sb.SetBorderWidthAll(4); sb.SetCornerRadiusAll(24); sb.SetContentMarginAll(36);
        panel.AddThemeStyleboxOverride("panel", sb);
        center.AddChild(panel);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(640f, 0f) };
        box.AddThemeConstantOverride("separation", 16);
        panel.AddChild(box);
        AddChild(_sbOverlay);

        var ink = new Color(0.22f, 0.10f, 0.18f);
        var title = new Label { Text = I18n.T("重現情境"), HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 34);
        title.AddThemeColorOverride("font_color", ink);
        box.AddChild(title);

        // 一列：名稱 ＋ 目前選項 ＋ 拉條
        void Row(string label, string[] names, int min, System.Func<int> get, System.Action<int> set)
        {
            var head = new HBoxContainer();
            var l = new Label { Text = I18n.T(label), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            l.AddThemeFontSizeOverride("font_size", 24); l.AddThemeColorOverride("font_color", ink);
            var v = new Label { HorizontalAlignment = HorizontalAlignment.Right };
            v.AddThemeFontSizeOverride("font_size", 24); v.AddThemeColorOverride("font_color", new Color(0.82f, 0.30f, 0.52f));
            head.AddChild(l); head.AddChild(v);
            var sl = new HSlider { MinValue = 0, MaxValue = names.Length - 1, Step = 1, Value = get() - min, CustomMinimumSize = new Vector2(0f, 30f), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            sl.TickCount = names.Length; sl.TicksOnBorders = true;
            var track = new StyleBoxFlat { BgColor = new Color(0.93f, 0.78f, 0.86f) }; track.SetCornerRadiusAll(5); track.ContentMarginTop = 5; track.ContentMarginBottom = 5;
            var fill = new StyleBoxFlat { BgColor = new Color(0.82f, 0.38f, 0.58f) }; fill.SetCornerRadiusAll(5); fill.ContentMarginTop = 5; fill.ContentMarginBottom = 5;
            sl.AddThemeStyleboxOverride("slider", track);
            sl.AddThemeStyleboxOverride("grabber_area", fill); sl.AddThemeStyleboxOverride("grabber_area_highlight", fill);
            var knob = SliderKnob(new Color(1f, 1f, 1f)); var knobH = SliderKnob(new Color(1f, 0.88f, 0.94f));
            sl.AddThemeIconOverride("grabber", knob); sl.AddThemeIconOverride("grabber_highlight", knobH); sl.AddThemeIconOverride("grabber_disabled", knob);
            void Refresh() => v.Text = I18n.T(names[Mathf.Clamp((int)sl.Value, 0, names.Length - 1)]);
            sl.ValueChanged += val => { set((int)val + min); Refresh(); };
            Refresh();
            box.AddChild(head); box.AddChild(sl);
        }
        Row("哪一晚", TrSandbox.NightNames, 1, () => TrSandbox.Night, v => TrSandbox.Night = v);
        Row("莉奈的狀態", TrSandbox.StateNames, 0, () => TrSandbox.State, v => TrSandbox.State = v);
        Row("姿勢與服裝", TrSandbox.PoseNames, 0, () => TrSandbox.Pose, v => TrSandbox.Pose = v);
        Row("男主的狀態", TrSandbox.MaleNames, 0, () => TrSandbox.Male, v => TrSandbox.Male = v);
        Row("場景", TrSandbox.EndingNames, 0, () => TrSandbox.Ending, v => TrSandbox.Ending = v);

        var note = new Label { Text = I18n.T("這裡玩的內容不會影響主線劇情的數值。"), HorizontalAlignment = HorizontalAlignment.Center };
        note.AddThemeFontSizeOverride("font_size", 20); note.AddThemeColorOverride("font_color", new Color(0.5f, 0.35f, 0.45f));
        box.AddChild(note);

        void Btn(string text, int result, int size = 26)
        {
            var b = UIStyle.CreateStyledButton(I18n.T(text), size);
            b.CustomMinimumSize = new Vector2(0f, 56f);
            b.Pressed += () => tcs.TrySetResult(result);
            box.AddChild(b);
        }
        Btn("進入調教室", 2);
        Btn("第三晚小遊戲", 1, 22);
        Btn("取消", 0, 22);

        int r = await tcs.Task;
        _sbOverlay.QueueFree(); _sbOverlay = null;
        if (r != 0) TrSandbox.SaveCurrent();
        if (r == 1) return false;
        if (r == 2)
        {
            TrSandbox.Begin();
            TrainingRoomRuntime.PendingNight3 = false; TrainingRoomRuntime.PendingMiniGameOnly = false;
            GetTree().ChangeSceneToFile("res://Scenes/TrainingRoom.tscn");
        }
        return true;
    }
}
