using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// 雌小鬼互動小遊戲（全年齡版）：莉奈會不定時說話，玩家用「捏臉」回應。
///  • 說雌小鬼的話 → 玩家捏她：雌小鬼值下降（捏得越用力/越久降越多），她會扭臉；不理她：雌小鬼值上升。
///  • 說正常的話 → 玩家捏她：心情下降（雌小鬼值也小降一點）；不捏：心情小升。
///  • 心情 ≤ 0 → 隔天結局「莉奈搬走」（BratEnd = 1）；雌小鬼值 ≥ 100 → 隔天結局「莉奈讓男主當奴隸」（BratEnd = 2）。
///  • R18 版（插入時）：她說雌小鬼話時，氣泡下面會出現選項「教訓她」「不理她」。
///      教訓＝雞雞快速頂到底，她求饒、雌小鬼值大降，但心情也扣，扣多少看她舒不舒服（濕度＋穴高潮值）。
///      不理＝雌小鬼值上升。也可以摸頭安撫或捏臉安全過關；做的時候摸頭也會慢慢回心情。
///  • 數值存在 PlayerDataManager 的對話變數（Brat／Mood／BratEnd），會跟著存檔。
/// 所有數值與台詞都在 Inspector「雌小鬼互動」群組（台詞目前是占位字，請自行改）。
/// Godot 搜尋關鍵字：BratEnabled／BratOnPinchRelease／PendingBratEnding
/// </summary>
public partial class TrainingRoomRuntime
{
    [ExportGroup("雌小鬼互動")]
    [Export] public bool BratEnabled = true;
    [Export(PropertyHint.Range, "0,100,1")] public float BratInitial = 30f;           // 第一次進來的雌小鬼值
    public float BratValue = 30f;                                                      // 目前雌小鬼值（0~100）
    [Export] public Vector2 BratLineInterval = new Vector2(6f, 10f);                     // 隔多久說一句（秒，隨機）
    [Export] public float BratWindowSec = 5f;                                          // 說完話後多久內捏才算回應
    [Export(PropertyHint.Range, "0,1,0.01")] public float BratChanceBase = 0.45f;      // 雌小鬼值 0 時說雌小鬼話的機率
    [Export(PropertyHint.Range, "0,1,0.01")] public float BratChanceAt100 = 0.8f;      // 雌小鬼值 100 時說雌小鬼話的機率
    [Export] public float BratPinchDown = 14f;          // 雌小鬼話 + 捏：雌小鬼值下降（× 捏的幅度 0~1）
    [Export] public float BratIgnoredUp = 12f;          // 雌小鬼話沒人理：雌小鬼值上升
    [Export] public float NormalPinchMoodDown = 12f;    // 正常話 + 捏：心情下降（× (0.4 + 0.6×幅度)）
    [Export] public float NormalPinchBratDown = 4f;     // 正常話 + 捏：雌小鬼值下降（× 幅度）
    [Export] public float NormalIgnoredMoodUp = 3f;     // （舊版，已不使用）正常話沒被捏：心情上升。備份：git 分支 backup-20261114-before-idle-drift
    // 沒有任何互動、只是看著：心情會跌、雌小鬼值會長（被動變化不會單靠發呆就把心情扣到 0／雌小鬼值加到 100，結局 7／6 要玩家真的操作才會觸發）
    [Export] public float IdleMoodDown = 3f;            // 莉奈說完話沒人理：心情下降（雌小鬼話、正常話都一樣）
    [Export] public float NormalIgnoredBratUp = 5f;     // 正常話沒人理：雌小鬼值上升（雌小鬼話沒人理用 BratIgnoredUp）
    [Export] public float IdleBratUp = 0f;              // 雌小鬼話沒人理：額外再加的雌小鬼值（BratIgnoredUp 之外）
    [Export] public float LessonBratDown = 35f;          // R18「教訓」：雌小鬼值下降
    [Export] public float LessonMoodBase = 18f;          // R18「教訓」：心情扣的基準（舒服度高會少扣：× (1.6 − 1.2×舒服度)）
    [Export] public float LessonDuration = 2.5f;         // 「教訓」快速頂到底持續秒數
    [Export] public float HeadSootheNeedSec = 1.2f;      // 雌小鬼話期間摸頭多久算安撫成功
    [Export] public float HeadSootheBratDown = 5f;       // 安撫成功：雌小鬼值下降
    [Export] public float HeadSootheMoodUp = 4f;         // 安撫成功：心情上升
    [Export] public float HeadSootheMoodPerSec = 1.5f;   // R18 做的時候摸頭：每秒心情上升
    [Export] public float BratTwistImpulse = 130f;       // 扭臉：被捏放手時臉往反方向甩的力道
    [Export] public string[] BratBegLines = { "對、對不起～！", "我錯了啦～！", "慢、慢一點…求你了…！" };   // 被教訓時求饒（占位）
    [Export] public string[] BratSootheLines = { "……嗯。", "哼…這次就放過你。", "…呼。" };                       // 被摸頭安撫（占位）
    // 莉奈定時說話的台詞（雌小鬼話／正常話）依狀態分成四個群組，見 TrainingRoomRuntime.GirlTalk.cs
    [Export] public string[] BratPinchReplyLines = { "痛痛痛～！", "嗚…", "放手啦～！" };                     // 被捏時的反應（占位）
    [Export] public string[] BratPinchNormalReplyLines = { "…你幹嘛？", "好痛…", "……" };                    // 正常話被捏時的反應（占位）

    [ExportGroup("雌小鬼互動（全年齡：縱容／捏臉）")]
    [Export] public float AAHeadPatBratUp = 8f;          // 雌小鬼話時摸頭：雌小鬼值上升
    [Export] public float AAHeadPatMoodUp = 4f;          // 雌小鬼話時摸頭：心情上升
    [Export] public float AAIgnoredBratUp = 6f;          // 雌小鬼話沒人理：雌小鬼值上升
    [Export] public float AAIgnoredMoodUp = 3f;          // 雌小鬼話沒人理：心情上升
    [Export] public float AANormalIgnoredMoodUp = 2f;    // 正常話沒人理：心情上升（雌小鬼值上升用 NormalIgnoredBratUp）
    [Export] public float AABratPinchMoodDown = 3f;      // 雌小鬼話被捏：心情下降（× 幅度；正常話被捏扣更多，見 NormalPinchMoodDown）
    const string BratVarBrat = "Brat", BratVarMood = "Mood", BratVarEnd = "BratEnd", BratVarInit = "BratInit";

    bool  _bratLoaded;
    float _bratTimer = -1f, _bratWindow;
    int   _bratLineType;                 // 0 沒有、1 雌小鬼話、2 正常話
    float _lessonT, _headSootheT;
    Label _bratLabel; ProgressBar _bratBar;

    // ── 外部可呼叫：隔天要不要觸發結局（0 沒有、1 搬走、2 奴隸）──
    public static int PendingBratEnding() => PlayerDataManager.Instance?.GetDialogueVar(BratVarEnd) ?? 0;

    static void BratSetVar(string name, int v)
    {
        var pdm = PlayerDataManager.Instance;
        if (pdm == null) return;
        pdm.AddDialogueVar(name, v - pdm.GetDialogueVar(name));
    }

    void BratLoad()
    {
        _bratLoaded = true;
        var pdm = PlayerDataManager.Instance;
        if (pdm == null) { BratValue = BratInitial; return; }
        if (pdm.GetDialogueVar(BratVarInit) == 0)
        {
            BratSetVar(BratVarInit, 1);
            BratSetVar(BratVarBrat, Mathf.RoundToInt(BratInitial));
            BratSetVar(BratVarMood, Mathf.RoundToInt(Mood));
        }
        BratValue = pdm.GetDialogueVar(BratVarBrat);
        Mood = pdm.GetDialogueVar(BratVarMood);
        ApplyAANight2Bias(pdm);
    }

    [Export] public float AANight2GoodMoodDelta = 20f;   // 全年齡第 2 晚進場：好劇情心情 +這個數（第 1 晚心情 >60 → 至少 81，不互動也是結局 5）
    [Export] public float AANight2GoodBratDelta = 10f;   // 好劇情雌小鬼值 −這個數
    [Export] public float AANight2BadMoodDelta  = 25f;   // 壞劇情心情 −這個數（起點 50 → 25，不互動就是結局 1）
    [Export] public float AANight2BadBratDelta  = 10f;   // 壞劇情雌小鬼值 +這個數

    /// <summary>全年齡第 2 晚進調教室時（只加減一次）：第 2 天早上走的是「好劇情」（day1_blanket，第 1 晚心情高、雌小鬼值低）→ 心情 +20、雌小鬼值 −10；
    /// 走的是「壞劇情」（day1_noBlanket）→ 雌小鬼值 +10、心情 −25。R18 版不套用。</summary>
    void ApplyAANight2Bias(PlayerDataManager pdm)
    {
        if (pdm == null || pdm.ModeBEnabled || pdm.CurrentNight != 2) return;
        if (pdm.GetDialogueVar("aa_n2_bias") != 0) return;   // 這一輪已經加減過了
        bool good = pdm.GetDialogueVar("day1_blanket") > 0, bad = pdm.GetDialogueVar("day1_noBlanket") > 0;
        if (!good && !bad) return;
        float md = good ? AANight2GoodMoodDelta : -AANight2BadMoodDelta;
        float bd = good ? -AANight2GoodBratDelta : AANight2BadBratDelta;
        Mood       = Mathf.Clamp(Mood      + md, 0f, 100f);
        BratValue  = Mathf.Clamp(BratValue + bd, 0f, 100f);
        BratSetVar("aa_n2_bias", 1);
        BratSave();
        GD.Print($"[Brat] 全年齡第 2 晚進場：第 2 天早上是{(good ? "好" : "壞")}劇情 → 心情 {md:+0;-0}、雌小鬼值 {bd:+0;-0}（現在：心情 {Mood:F0}、雌小鬼值 {BratValue:F0}）");
    }

    /// <summary>存檔前呼叫（SaveLoadHost）：把房間內目前的心情／雌小鬼值立刻寫進劇情變數，存檔才不會漏掉當晚進度。</summary>
    public void BratFlush()
    {
        if (!_bratLoaded) return;
        BratSave();
        _bratDirty = false;
    }

    void BratSave()
    {
        BratValue = Mathf.Clamp(BratValue, 0f, 100f);
        Mood = Mathf.Clamp(Mood, 0f, 100f);
        BratSetVar(BratVarBrat, Mathf.RoundToInt(BratValue));
        BratSetVar(BratVarMood, Mathf.RoundToInt(Mood));
        var pdm = PlayerDataManager.Instance;
        if (pdm == null || pdm.GetDialogueVar(BratVarEnd) != 0) return;
        if (Mood <= 0f)           { BratSetVar(BratVarEnd, 1); GD.Print("[Brat] 心情歸 0 → 隔天結局：莉奈搬走"); }
        else if (BratValue >= 100f) { BratSetVar(BratVarEnd, 2); BratSetVar("mesugaki100", 1); GD.Print("[Brat] 雌小鬼值 100（心情 > 0）→ mesugaki100＝1：第3天清晨播雌小鬼大小姐結局"); }
    }

    /// <summary>莉奈說話（台詞可用「|」分段、「=>」男主回應，舒服加愛心、不舒服加「不要…」，見 GirlTalk.cs）。回傳這句有沒有帶男主回應。</summary>
    bool BratSay(string[] lines, bool allowReply = true)
    {
        lines = DemoMode.Trim(lines);   // 試玩版：每區只留 2 句
        if (lines == null || lines.Length == 0) return false;
        string t = Pick(lines);
        return !string.IsNullOrEmpty(t) && GirlSayRich(t, allowReply);
    }

    /// <summary>測試用：依目前心情、雌小鬼值和蓋被狀態，預覽「如果現在結束，全年齡會走哪個結局」。</summary>
    public string EndingPreview()
    {
        var pdm = PlayerDataManager.Instance;
        if (pdm == null) return "";
        if (Mood <= 0f) return $"心情 {Mood:F0}／雌小鬼 {BratValue:F0} → 結局5 斷線的風箏";
        if (BratValue >= 100f) return $"心情 {Mood:F0}／雌小鬼 {BratValue:F0} → 結局4 雌小鬼大小姐";
        int e = StoryTreeData.PickAAEndingByStats(Mood, BratValue);
        return $"心情 {Mood:F0}／雌小鬼 {BratValue:F0} → " + (e == 2 ? "結局2 雜魚敗犬" : e == 1 ? "結局1 我喜歡我的妹妹是雌小鬼（真結局）" : $"結局{e}");
    }

    /// <summary>測試用（F1 面板的按鈕）：心情值加減 delta，立刻存檔並檢查結局條件（心情歸 0 → BratEnd=1）。</summary>
    public void DebugAddMood(float delta)
    {
        if (!_bratLoaded) BratLoad();
        Mood = Mathf.Clamp(Mood + delta, 0f, 100f);
        BratSave();
        GD.Print($"[Brat] 測試：心情 {Mood}");
    }

    /// <summary>測試用（F1 面板的按鈕）：雌小鬼值加減 delta，立刻存檔並檢查結局條件（≥100 且心情 > 0 → mesugaki100）。</summary>
    public void DebugAddBrat(float delta)
    {
        if (!_bratLoaded) BratLoad();
        BratValue = Mathf.Clamp(BratValue + delta, 0f, 100f);
        BratSave();
        GD.Print($"[Brat] 測試：雌小鬼值 {BratValue}");
    }

    bool BratModeB => PlayerDataManager.Instance?.ModeBEnabled == true;
    bool BratInserted => _jijiPhase == 3 && _jijiStage >= 1;

    /// <summary>每幀（Pinch.cs 的 PinchProcess 開頭呼叫）。</summary>
    void BratProcess(float dt)
    {
        if (_bratBar != null) { _bratBar.Value = BratValue; if (_bratLabel != null) _bratLabel.Text = $"{Mathf.RoundToInt(BratValue)}"; }
        if (!BratEnabled) { BratHideChoices(); return; }
        if (!_bratLoaded) BratLoad();
        if (_tutWaiting && Time.GetTicksMsec() - (ulong)_tutT0 > 500 && !StoryPlaying && !_endingDay) TutorialStart();   // 用實際時間算：場景載入卡頓不會拖慢教學出現
        if (_tutActive) { TutorialProcess(dt); return; }   // 新手教學：不動任何真實數值
        bool r18 = BratModeB;

        // 摸頭一律會慢慢回心情（全年齡、R18 都一樣，不管莉奈有沒有在說話）
        PatAnnoyProcess(dt);   // 全年齡摸頭規則（PatAnnoy.cs）
        if (_reactFlags.head && !PatOverLimit) { Mood += HeadSootheMoodPerSec * dt; if (Mood > 100f) Mood = 100f; _bratDirty = true; }
        if (_bratDirty && _bratLineType == 0) { _bratDirty = false; BratSave(); }

        // 「教訓」：雞雞快速頂到底
        if (_lessonT > 0f)
        {
            _lessonT -= dt;
            if (BratInserted) { _s2Paused = false; _s2SpeedLv = S2SpeedLvMax; }
            if (_lessonT <= 0f) _s2SpeedLv = Mathf.Min(_s2SpeedLv, S2SpeedLvMax * 0.5f);
        }

        // 不定時說話
        if (_bratLineType == 0)
        {
            BratHideChoices();
            if (_bratTimer < 0f) _bratTimer = (float)GD.RandRange(BratLineInterval.X, BratLineInterval.Y);
            _bratTimer -= dt / TalkTouchedMul();   // 有觸碰時說話間隔拉長（沒觸碰＝正常）
            if (_bratTimer <= 0f && _lessonT <= 0f)
            {
                float p = Mathf.Lerp(BratChanceBase, BratChanceAt100, Mathf.Clamp(BratValue / 100f, 0f, 1f));
                _bratLineType = GD.Randf() < p ? 1 : 2;
                AATalkCounted();   // 全年齡：計入「莉奈主動說話次數」（AATalkLimit.cs）
                bool hasChoices = r18 && BratInserted;   // 插入中（在做的時候）：莉奈每說一句，男主都有選項（名稱每次不同）
                // 依狀態（什麼都沒做／衣服脫了／觸摸中／插入中…）挑台詞（GirlTalk.cs）；台詞自己帶「=>男主回應」的話，這裡就會播
                bool painNoChoice = !hasChoices && CurrentGirlTalkState() == GirlTalkState.Pain;   // 痛：男主沒有選擇，就不會自己答應「我慢一點」
                bool lineHasReply = BratSay(GirlTalkLines(_bratLineType == 1), allowReply: !hasChoices && !painNoChoice);
                if (!hasChoices && !lineHasReply && !painNoChoice) GirlTalkMaleReply(_bratLineType == 1);   // 台詞沒帶回應、也沒有選項：用區域的男主回應（痛／要高潮，GirlTalk.cs）
                _bratWindow = BratWindowSec; _headSootheT = 0f;
                if (_bubbleGirl != null && IsInstanceValid(_bubbleGirl)) _bubbleGirl.SetMeta("hide_t", BratWindowSec);   // 氣泡留到回應時間結束
                _bratTimer = -1f;
                if (hasChoices && _lastGirlLineSoundOnly) BratResolve();   // 只是「嗯…」「啊哈…」這種聲音：不用男主選擇，也不算被無視
                else if (hasChoices && !GirlTalkShowStateChoices()) { if (_bratLineType == 1) BratShowChoices(); else BratShowChoicesNormal(); }   // 痛／莉奈要高潮：專屬選項；雌小鬼話：教訓／不理；正常話：溫柔／繼續
            }
        }
        else
        {
            _bratWindow -= dt;
            // 摸頭安撫（只有雌小鬼話才算「過關」）
            if (_reactFlags.head) _headSootheT += dt; else _headSootheT = Mathf.Max(0f, _headSootheT - dt);
            if (_bratLineType == 1 && _headSootheT >= HeadSootheNeedSec && !PatOverLimit)
            {
                if (r18) { BratValue -= HeadSootheBratDown; Mood += HeadSootheMoodUp; }
                else { BratValue += AAHeadPatBratUp; Mood += AAHeadPatMoodUp; }   // 全年齡：摸頭＝縱容，雌小鬼值↑、心情↑
                BratSay(BratSootheLines); BratResolve();
            }
            else if (_bratWindow <= 0f)
            {   // 沒人理她
                // 舊版（備份在 backup-20261114-before-idle-drift）：雌小鬼話沒人理 BratValue += BratIgnoredUp；正常話沒人理 Mood += NormalIgnoredMoodUp、BratValue -= 1
                if (r18)
                {
                    BratValue += (_bratLineType == 1) ? BratIgnoredUp + IdleBratUp : NormalIgnoredBratUp;
                    Mood -= IdleMoodDown;
                }
                else
                {   // 全年齡：沒人理＝縱容，雌小鬼值↑、心情也跟著↑（不再有「完全不互動就扣心情」）
                    if (_bratLineType == 1) { BratValue += AAIgnoredBratUp; Mood += AAIgnoredMoodUp; }
                    else { BratValue += NormalIgnoredBratUp; Mood += AANormalIgnoredMoodUp; }
                }
                BratValue = Mathf.Min(BratValue, 99f);   // 發呆不會單靠被動變化進結局 6（雌小鬼值 100）
                Mood = Mathf.Max(Mood, 1f);              // 也不會進結局 7（心情 0）
                BratResolve();
            }
            else BratLayoutChoices();
        }
    }

    bool _bratDirty;

    void BratResolve()
    {
        _bratLineType = 0; _bratWindow = 0f; _bratTimer = -1f; _headSootheT = 0f;
        BratHideChoices();
        BratSave();
        AACheckTalkLimit();   // 全年齡：說滿 AAMaxTalks 次就收工
    }

    // ── R18 選項：做在男主的對話框裡（PlayerChoice.cs）──
    void BratShowChoices()
    {
        if (_playerChoiceActive) return;
        string a = PickName(ChoiceLessonNames, "教訓她"), b = PickName(ChoiceIgnoreNames, "不理她");   // 名稱每次不同
        ShowPlayerChoices(BratChoicePrompt, new[] { a, b },
            new Action[] { () => GirlChoose(a, BratChooseLesson), () => GirlChoose(b, BratChooseIgnore) }, BratWindowSec);
    }

    /// <summary>做的時候莉奈說的是正常話：選項是「溫柔一點（放慢）」或「繼續」。</summary>
    void BratShowChoicesNormal()
    {
        if (_playerChoiceActive) return;
        string a = PickName(ChoiceSoftNames, "溫柔一點"), b = PickName(ChoiceCarryOnNames, "繼續");
        ShowPlayerChoices(BratChoicePrompt, new[] { a, b },
            new Action[] { () => GirlChoose(a, ApplySlowDown), () => GirlChoose(b, ApplyIgnoreNormal) }, BratWindowSec);
    }

    static Button BratMakeBtn(string text, System.Action onPress)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(84f, 30f) };
        var sb = new StyleBoxFlat { BgColor = new Color(1f, 0.97f, 0.99f, 0.92f), BorderColor = new Color(0.82f, 0.38f, 0.58f) };
        sb.SetBorderWidthAll(2); sb.SetCornerRadiusAll(12);
        var sbH = (StyleBoxFlat)sb.Duplicate(); sbH.BgColor = new Color(1f, 0.85f, 0.92f, 0.96f);
        b.AddThemeStyleboxOverride("normal", sb); b.AddThemeStyleboxOverride("hover", sbH); b.AddThemeStyleboxOverride("pressed", sbH);
        b.AddThemeColorOverride("font_color", new Color(0.22f, 0.10f, 0.18f));
        b.AddThemeColorOverride("font_hover_color", new Color(0.22f, 0.10f, 0.18f));
        b.Pressed += onPress;
        return b;
    }

    void BratLayoutChoices() { }   // 選項在男主氣泡裡，位置由 LayoutBubbles 排，不用另外排

    void BratHideChoices() { if (_talkMenuOpen) return; HidePlayerChoices(); }   // 真結局的「和莉奈說話」選單開著時，雌小鬼系統不要每幀把它收掉

    void BratChooseLesson()
    {
        if (_bratLineType != 1) return;
        ApplyLesson();
    }

    /// <summary>「教訓」的效果（不檢查莉奈剛剛說的是不是雌小鬼話，給各種選項共用）。</summary>
    void ApplyLesson()
    {
        float comfort = Mathf.Clamp((Wetness / 100f) * 0.5f + (ClimaxLevel / 100f) * 0.5f, 0f, 1f);
        float moodLoss = Mathf.Max(5f, LessonMoodBase * (1.6f - 1.2f * comfort));
        BratValue -= LessonBratDown;
        Mood -= moodLoss;
        _lessonT = LessonDuration;
        BratSay(BratBegLines);
        GD.Print($"[Brat] 教訓：舒服度 {comfort:F2} → 心情 -{moodLoss:F1}、雌小鬼值 -{LessonBratDown:F0}");
        BratResolve();
    }

    void BratChooseIgnore()
    {
        if (_bratLineType != 1) return;
        BratValue += BratIgnoredUp;
        BratResolve();
    }

    /// <summary>捏臉放手時由 Pinch.cs 呼叫。strength：這次捏的幅度 0~1。</summary>
    void BratOnPinchRelease(float strength)
    {
        if (!BratEnabled || strength < 0.05f) return;
        strength = Mathf.Clamp(strength, 0f, 1f);
        // 扭臉：往捏的反方向轉開
        _pinchActive = true; _pinchVel += new Vector2(-_pinchSide * BratTwistImpulse * strength, 0f);
        if (_tutActive) { TutorialPinched(); return; }   // 教學中：只扭臉，不算數值
        if (_bratLineType == 1)
        {
            BratValue -= BratPinchDown * strength;
            if (!BratModeB) Mood -= AABratPinchMoodDown * strength;   // 全年齡：捏臉一律掉心情，雌小鬼話時掉少一點
            _inPinchBratReply = true;   // 這句的語音要用被捏（雌小鬼）專屬音檔，見 Voice.cs PinchBratVoiceMap
            BratSay(BratPinchReplyLines);
            _inPinchBratReply = false;
        }
        else if (_bratLineType == 2)
        {
            Mood -= NormalPinchMoodDown * (0.4f + 0.6f * strength);
            BratValue -= NormalPinchBratDown * strength;
            _inPinchNormalReply = true;   // 這句的語音判斷要知道「現在是被捏的正常反應」（第三句「……」不發聲，見 Voice.cs）
            BratSay(BratPinchNormalReplyLines);
            _inPinchNormalReply = false;
        }
        else
        {
            Mood -= 1.5f * strength;   // 沒在說話時被亂捏：心情小降
        }
        BratResolve();
    }
}
