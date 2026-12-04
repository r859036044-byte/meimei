using Godot;

/// <summary>TrainingRoomRuntime — 從主選單「小遊戲 → 調教室（重現情境）」進來的沙盒模式（TrSandbox.cs）。
///  進場時依選的情境套用晚數、莉奈數值、姿勢服裝、男主狀態；不播待播對話；離開時 PlayerDataManager 整個還原，不影響主線。</summary>
public partial class TrainingRoomRuntime
{
    /// <summary>ConsumePendingFlags 裡呼叫（Build 之前）：設晚數、心情／雌小鬼值、濕度、被子。</summary>
    void SandboxPrepare(PlayerDataManager pdm)
    {
        pdm.CurrentNight = TrSandbox.Night;
        pdm.ResetTodayTracking();
        var (mood, brat, wet) = TrSandbox.StateValues();
        BratSetVar(BratVarEnd, 0);
        BratSetVar(BratVarInit, 1);
        BratSetVar(BratVarBrat, brat);
        BratSetVar(BratVarMood, mood);
        pdm.SetVaginaWetness(wet);
        if (TrSandbox.Pose >= 1) DuvetState = 1;   // 脫衣服／內褲、M 腿都要被子踢開
        _pendingDialogueDone = true;
        if (TrSandbox.Ending == 1)
        {   // 真結局版：所有夜間效果都關掉（夜晚濾鏡、人物頭頂／右側的光影加深），莉奈睜著眼（表情見 Expression.cs）
            NightFilterEnabled = false;
            CharTopShadeEnabled = false;
            CharRightShadeEnabled = false;
        }
    }

    [Export] public string TrueEndingExpression = "做愛3";   // 真結局版一進來莉奈的表情（要是睜眼的表情）

    /// <summary>_Ready 最後呼叫：套用姿勢服裝、男主狀態，並放一顆「返回主選單」按鈕。</summary>
    void SandboxApply()
    {
        if (!TrSandbox.Active) return;
        if (TrSandbox.Male == 1) { _erectBase = 60f; SetSemenLevel(0.6f); _erectOn = true; _prevErectOn = true; }   // 勃起度直接設在「硬」以上，不會馬上又軟掉
        switch (TrSandbox.Pose)
        {
            case 1: ClothTakeOff(); break;
            case 2: ClothTakeOff(); _pantyGone = true; _pantyFadeA = 1f; break;
            case 3: if (!_mLegOpen && !_mLegTransitioning) TaskLogger.Run(ToggleMLegModeAsync(), "TrainingRoom.SandboxMLeg"); break;
        }
        var b = new Button { Name = "BtnSandboxExit", Text = I18n.T("返回主選單"), FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 20);
        b.AnchorLeft = 0.5f; b.AnchorRight = 0.5f; b.AnchorTop = 0f; b.AnchorBottom = 0f;
        b.OffsetLeft = -90f; b.OffsetRight = 90f; b.OffsetTop = 20f; b.OffsetBottom = 64f;
        b.Pressed += SandboxLeave;
        UiRoot.AddChild(b);
    }

    void SandboxLeave()
    {
        if (_endingDay) return;
        if (!TissueAllowLeave()) return;   // 精液沒擦乾淨不能離開（Tissue.cs）
        _endingDay = true;
        GetTree().ChangeSceneToFile("res://Scenes/MainMenu.tscn");
    }
}
