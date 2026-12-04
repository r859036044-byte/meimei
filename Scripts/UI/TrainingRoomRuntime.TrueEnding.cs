using Godot;
using System;

/// <summary>TrainingRoomRuntime — 真結局版（TrSandbox.Ending==1）左邊多兩個圖標：
///  🧻 衛生紙（原本的角落按鈕併進來，隨時可以拿）、💬 和莉奈說話（點開後在男主氣泡裡選話題，莉奈回應）。
///  圖標排在左邊那條的最上面（滑鼠／衣服／手／舌頭的上方），做法和其他工具圖標一樣（MkFloatBtn）。</summary>
public partial class TrainingRoomRuntime
{
    [ExportGroup("真結局：和莉奈說話")]
    [Export] public string TalkPrompt = "要和她說什麼？";
    /// <summary>每條：「男主說的話::莉奈回應1||莉奈回應2」（回應會依序一句一句說）。暫時是佔位台詞，之後換成正式的。</summary>
    [Export] public string[] TalkTopics =
    {
        "今天過得好嗎？::嗯…還不錯啦。||因為你在這裡，所以…比平常好一點。",
        "還記得我們第一次見面嗎？::當然記得啊…那時候我還很不坦率呢。||現在想起來，有點害羞。",
        "謝謝你一直陪著我。::突然說這種話…笨蛋。||不過…我也是，謝謝你。",
        "喜歡我嗎？::…才、才不會說那種話啦。||…但是，如果你一直問的話，也不是不能告訴你。",
    };
    [Export] public float TalkHoldSec = 12f;

    Button _btnTissueLeft, _btnTalk;
    bool _talkMenuOpen;

    void BuildTrueEndingButtons(int slotTissue, int slotTalk, int count)
    {
        _btnTissueLeft = MkFloatBtn("BtnTissueLeft", I18n.T("衛生紙（擦掉精液；右鍵換新的一張）"), Colors.White, slotTissue, count);
        _btnTissueLeft.Text = "🧻";
        _btnTissueLeft.AddThemeFontSizeOverride("font_size", 30);
        _btnTissueLeft.Pressed += ToggleTissueFromToolbar;
        _btnTalk = MkFloatBtn("BtnTalk", I18n.T("和莉奈說話"), Colors.White, slotTalk, count);
        _btnTalk.Text = "💬";
        _btnTalk.AddThemeFontSizeOverride("font_size", 30);
        _btnTalk.Pressed += ToggleTalkMenu;
        RefreshTrueEndingButtons();
    }

    void ToggleTissueFromToolbar()
    {
        _tissueOn = !_tissueOn;
        if (_tissueOn)
        {
            _tissueUsed = 0f;
            if (_tongueTool) { _tongueTool = false; if (_tongueOn) StopTongue(); RefreshTongueButton(); }
            if (_handMode != HandMode.None) ExitHandMode();
            if (_dragTool) SetDragTool(false);
        }
        RefreshTrueEndingButtons();
    }

    void ToggleTalkMenu()
    {
        if (_talkMenuOpen) { _talkMenuOpen = false; HidePlayerChoices(); RefreshTrueEndingButtons(); return; }
        _talkMenuOpen = true;
        var labels = new string[TalkTopics.Length];
        var acts = new Action[TalkTopics.Length];
        for (int i = 0; i < TalkTopics.Length; i++)
        {
            string raw = TalkTopics[i];
            int sp = raw.IndexOf("::", StringComparison.Ordinal);
            string ask = sp >= 0 ? raw[..sp] : raw;
            string[] ans = sp >= 0 ? raw[(sp + 2)..].Split("||") : new[] { "…" };
            labels[i] = ask;
            acts[i] = () =>
            {
                _talkMenuOpen = false; RefreshTrueEndingButtons();
                HidePlayerChoices(false);
                SayMale(new[] { ask });
                BratSay(ans, false);
            };
        }
        ShowPlayerChoices(TalkPrompt, labels, acts, TalkHoldSec);
        RefreshTrueEndingButtons();
    }

    /// <summary>選中時加紅外圈（和舌頭、衣服按鈕一樣）；說話選單被別的東西收掉時一併還原。</summary>
    void RefreshTrueEndingButtons()
    {
        if (_talkMenuOpen && !_playerChoiceActive) _talkMenuOpen = false;
        void Apply(Button b, bool on, Color bg)
        {
            if (b == null || !IsInstanceValid(b)) return;
            Color fill = on ? bg : Colors.White;
            StyleBoxFlat Mk(Color c)
            {
                var sb = MkRoundBtnStyle(c);
                if (on) { sb.BorderColor = new Color(0.92f, 0.12f, 0.18f); sb.SetBorderWidthAll(5); }
                return sb;
            }
            b.AddThemeStyleboxOverride("normal", Mk(fill));
            b.AddThemeStyleboxOverride("hover", Mk(on ? fill.Lightened(0.15f) : fill.Darkened(0.06f)));
            b.AddThemeStyleboxOverride("pressed", Mk(fill.Darkened(0.12f)));
        }
        Apply(_btnTissueLeft, _tissueOn, new Color(0.80f, 0.92f, 1.00f));
        Apply(_btnTalk, _talkMenuOpen, new Color(1.00f, 0.88f, 0.70f));
    }

    /// <summary>每幀：把圖標的選中狀態跟實際狀態對齊（衛生紙被擦完／被其他工具取消時）。</summary>
    void UpdateTrueEndingButtons()
    {
        if (_btnTissueLeft == null) return;
        RefreshTrueEndingButtons();
    }
}
